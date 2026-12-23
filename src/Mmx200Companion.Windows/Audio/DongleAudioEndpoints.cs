using System.Collections.Concurrent;
using System.Runtime.InteropServices;
using Mmx200Companion.Core.Audio;
using NAudio.CoreAudioApi;
using NAudio.CoreAudioApi.Interfaces;

namespace Mmx200Companion.Windows.Audio;

/// <summary>
/// Finds the audio endpoints of the dongle by its USB ids and follows them when it is unplugged
/// and plugged in again.
/// </summary>
/// <remarks>
/// A single background thread owns the enumerator and the devices, which Windows does not allow
/// to be used from other threads, and raises all events. The notifications of Windows only wake
/// it up, because calling back into the audio system from within them can block forever.
/// </remarks>
public sealed class DongleAudioEndpoints : IAudioEndpoints
{
    // Contains the hardware id of the device that the endpoint belongs to.
    private static readonly PropertyKey HardwareIdKey = new(new Guid("b3f8fa53-0004-438e-9003-51a46e139bfc"), 2);

    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(5);
    private static readonly TimeSpan RetryInterval = TimeSpan.FromSeconds(2);

    private readonly Action<string>? _log;
    private readonly NotificationClient _notifications;
    private readonly Slot _output = new(DataFlow.Render);
    private readonly Slot _mic = new(DataFlow.Capture);

    // None of these is ever disposed, because Dispose() may be called at any time and more than
    // once, and a last notification may still arrive after it.
    private readonly ManualResetEvent _stop = new(false);
    private readonly ManualResetEvent _started = new(false);
    private readonly AutoResetEvent _refresh = new(false);

    // Used by any thread, under a lock on it.
    private readonly HashSet<string> _logged = [];

    // Used by the background thread only.
    private MMDeviceEnumerator? _enumerator;
    private bool _hasChanged;

    /// <summary>
    /// Returns when the endpoints have been looked up, so the properties can be used at once. If
    /// Windows takes unusually long, they follow later with <see cref="EndpointsChanged"/>.
    /// </summary>
    /// <param name="log">
    /// Receives a message for everything noteworthy, on any thread. It must not throw, and it must
    /// not wait for the thread that calls this constructor.
    /// </param>
    public DongleAudioEndpoints(Action<string>? log = null)
    {
        _log = log;
        _notifications = new NotificationClient(_refresh);

        var thread = new Thread(Run) { IsBackground = true, Name = "Audio endpoints" };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
        _started.WaitOne(StartTimeout);
    }

    public EndpointInfo? Output => _output.Current?.Info;

    public EndpointInfo? Mic => _mic.Current?.Info;

    public IVolumeControl? OutputVolume => _output.Current?.Volume;

    public IVolumeControl? MicVolume => _mic.Current?.Volume;

    public event Action? EndpointsChanged;

    // Does not wait for the thread: that would deadlock if a handler is running on it that in turn
    // waits for the caller, as a handler that switches to the UI thread does.
    public void Dispose() => _stop.Set();

    private bool IsStopping => _stop.WaitOne(0);

    private Slot[] Slots => [_output, _mic];

    private void Run()
    {
        try
        {
            // Begins with a refresh.
            _refresh.Set();
            var isComplete = false;
            while (true)
            {
                try
                {
                    var volumes = Slots.Select(slot => slot.Current?.Volume).OfType<EndpointVolumeControl>().ToArray();
                    WaitHandle[] signals = [_stop, _refresh, .. volumes.Select(volume => volume.ChangeSignal)];

                    // One that has failed is not replaced at once: it could be the same with the next one.
                    var isDone = isComplete && !volumes.Any(volume => volume.HasFailed);
                    var signaled = WaitHandle.WaitAny(signals, isDone ? Timeout.InfiniteTimeSpan : RetryInterval);
                    if (signaled == 0)
                        return;

                    if (signaled is 1 or WaitHandle.WaitTimeout)
                        isComplete = Refresh();
                    else
                        volumes[signaled - 2].RaiseChanged();
                }
                catch (Exception e)
                {
                    // Unhandled, it would end the whole process. Waits, because it may happen again.
                    LogOnce($"unexpected error: {e}");
                    _stop.WaitOne(RetryInterval);
                    _refresh.Set();
                }

                _started.Set();
            }
        }
        finally
        {
            Close();
        }
    }

    /// <summary>
    /// Brings the properties up to date. Returns false if that failed and is worth another try, as
    /// it can be while Windows is still starting its audio services, or if a volume control has been
    /// replaced and may fail again.
    /// </summary>
    private bool Refresh()
    {
        // First, so that an endpoint that is already back gets a new volume control: the old one
        // stays without function.
        while (_notifications.LostIds.TryDequeue(out var id))
        {
            foreach (var slot in Slots.Where(slot => slot.Current?.Info.Id == id))
                Replace(slot, null, "removed");
        }

        var isComplete = true;
        foreach (var slot in Slots.Where(slot => slot.Current is { Volume.HasFailed: true }))
        {
            Replace(slot, null, "failed, connecting again");
            isComplete = false;
        }

        // The audio service may have been restarted, and then the enumerator is of no more use either.
        if (!isComplete)
            Disconnect();

        foreach (var slot in Slots)
        {
            try
            {
                Update(slot);
            }
            catch (Exception e)
            {
                // Not only COMException: .NET turns some of the error codes into other types.
                isComplete = false;
                LogOnce($"looking for the {slot.Flow} endpoint failed: {e.Message}");
                Disconnect();
            }
        }

        if (isComplete)
            ForgetLogged();
        if (_hasChanged)
            RaiseEndpointsChanged();
        return isComplete;
    }

    /// <summary>Looks for the endpoint of one direction.</summary>
    private void Update(Slot slot)
    {
        _enumerator ??= Connect();

        var found = new List<(MMDevice Device, EndpointInfo Info)>();
        foreach (var device in _enumerator.EnumerateAudioEndPoints(slot.Flow, DeviceState.Active))
        {
            if (TryDescribe(device) is { } info)
                found.Add((device, info));
        }

        if (found.Count == 0)
        {
            if (slot.Current is not null)
                Replace(slot, null, "removed");
            return;
        }

        var (first, firstInfo) = found[0];
        if (slot.Current?.Info == firstInfo)
            return;

        if (found.Count > 1)
            LogOnce($"{found.Count} {slot.Flow} endpoints belong to the dongle, using the first one");

        var volume = new EndpointVolumeControl(first, message => LogOnce($"{slot.Flow} endpoint: {message}"));
        Replace(slot, new Endpoint(firstInfo, volume), "found");
    }

    /// <summary>Returns null if the device does not belong to the dongle.</summary>
    private EndpointInfo? TryDescribe(MMDevice device)
    {
        try
        {
            if (!device.Properties.TryGetValue<string>(HardwareIdKey, out var hardwareId)
                || !DongleHardwareId.IsIn(hardwareId))
                return null;

            var id = device.ID;
            if (EndpointId.TryGetGuid(id, out var guid))
                return new EndpointInfo(id, guid, device.FriendlyName);

            LogOnce($"endpoint skipped, its id has no GUID: {id}");
        }
        catch (Exception e)
        {
            // Must not keep the others from being found. If it was just being removed, a
            // notification follows.
            LogOnce($"endpoint skipped: {e.Message}");
        }

        return null;
    }

    private MMDeviceEnumerator Connect()
    {
        var enumerator = new MMDeviceEnumerator();
        try
        {
            Marshal.ThrowExceptionForHR(enumerator.RegisterEndpointNotificationCallback(_notifications));
            return enumerator;
        }
        catch
        {
            enumerator.Dispose();
            throw;
        }
    }

    private void Disconnect()
    {
        try
        {
            _enumerator?.UnregisterEndpointNotificationCallback(_notifications);
        }
        catch (Exception)
        {
            // Does no harm: at worst, a notification causes a refresh that would not be needed.
        }

        _enumerator?.Dispose();
        _enumerator = null;
    }

    /// <param name="slot">The place.</param>
    /// <param name="endpoint">What it gets; null for nothing.</param>
    /// <param name="change">What has happened, for the log.</param>
    private void Replace(Slot slot, Endpoint? endpoint, string change)
    {
        var previous = slot.Current;
        slot.Current = endpoint;
        _hasChanged = true;
        previous?.Volume.Dispose();

        var info = (endpoint ?? previous)?.Info;
        LogOnce($"{slot.Flow} endpoint {change}: {info?.Name} {info?.Guid}");
    }

    private void Close()
    {
        foreach (var slot in Slots)
            slot.Current?.Volume.Dispose();

        Disconnect();
    }

    private void RaiseEndpointsChanged()
    {
        _hasChanged = false;
        if (IsStopping)
            return;

        try
        {
            EndpointsChanged?.Invoke();
        }
        catch (Exception e)
        {
            // Unhandled, it would end the whole process.
            Log($"event handler failed: {e}");
        }
    }

    // Not again with every try, until everything is fine.
    private void LogOnce(string message)
    {
        lock (_logged)
        {
            if (!_logged.Add(message))
                return;
        }

        Log(message);
    }

    private void ForgetLogged()
    {
        lock (_logged)
            _logged.Clear();
    }

    // Silent after Dispose(), when the owner may already have closed the log.
    private void Log(string message)
    {
        if (!IsStopping)
            _log?.Invoke(message);
    }

    private sealed record Endpoint(EndpointInfo Info, EndpointVolumeControl Volume);

    /// <summary>The place for the endpoint of one direction.</summary>
    private sealed class Slot(DataFlow flow)
    {
        // Written by the background thread, read by all.
        private volatile Endpoint? _current;

        public DataFlow Flow { get; } = flow;

        public Endpoint? Current
        {
            get => _current;
            set => _current = value;
        }
    }

    /// <summary>Receives the notifications of Windows, on threads of the audio system.</summary>
    private sealed class NotificationClient(AutoResetEvent refresh) : IMMNotificationClient
    {
        /// <summary>
        /// The endpoints that were no longer active at some point, even if they are again by now.
        /// </summary>
        public ConcurrentQueue<string> LostIds { get; } = new();

        public void OnDeviceStateChanged(string deviceId, DeviceState newState)
        {
            if (newState != DeviceState.Active)
                LostIds.Enqueue(deviceId);
            refresh.Set();
        }

        public void OnDeviceAdded(string pwstrDeviceId) => refresh.Set();

        public void OnDeviceRemoved(string deviceId)
        {
            LostIds.Enqueue(deviceId);
            refresh.Set();
        }

        public void OnDefaultDeviceChanged(DataFlow flow, Role role, string defaultDeviceId)
        {
        }

        // A new endpoint may be announced before its properties are complete.
        public void OnPropertyValueChanged(string pwstrDeviceId, PropertyKey key)
        {
            if (IsSame(key, HardwareIdKey) || IsSame(key, PropertyKeys.PKEY_Device_FriendlyName))
                refresh.Set();
        }

        private static bool IsSame(PropertyKey a, PropertyKey b) =>
            a.formatId == b.formatId && a.propertyId == b.propertyId;
    }
}
