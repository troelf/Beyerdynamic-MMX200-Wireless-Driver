using System.ComponentModel;
using System.Runtime.InteropServices;
using Microsoft.Win32.SafeHandles;
using Mmx200Companion.Core.Device;

namespace Mmx200Companion.Windows.Device;

/// <summary>
/// Finds the dongle by its USB ids and reads the input reports of its HID collections.
/// </summary>
/// <remarks>
/// A single background thread does everything: it looks for the dongle every two seconds, waits
/// for reports in between and raises the events, which keeps them in order. A failed read counts
/// as removal, so replugging between two scans is noticed too, as long as at least one
/// collection could be opened.
/// </remarks>
public sealed class HidDongleMonitor : IDongleMonitor
{
    private const ushort VendorId = 0x2E50;
    private const ushort ProductId = 0x002F;

    private static readonly TimeSpan ScanInterval = TimeSpan.FromSeconds(2);

    private readonly Action<string>? _log;

    // Never disposed, because Dispose() may be called at any time and more than once.
    private readonly ManualResetEvent _stop = new(false);

    // Used by the background thread only.
    private readonly List<OpenChannel> _channels = [];
    private readonly Dictionary<string, string> _skippedPaths = [];
    private readonly HashSet<string> _loggedErrors = [];

    private bool _started;
    private volatile bool _isPresent;

    /// <param name="log">
    /// Receives a message for everything noteworthy, on the background thread. It must not throw.
    /// </param>
    public HidDongleMonitor(Action<string>? log = null) => _log = log;

    public bool IsPresent => _isPresent;

    public event Action<bool>? PresenceChanged;

    public event Action<HidReport>? ReportReceived;

    public void Start()
    {
        ObjectDisposedException.ThrowIf(IsStopping, this);
        if (Interlocked.Exchange(ref _started, true))
            return;

        new Thread(Run) { IsBackground = true, Name = "HID monitor" }.Start();
    }

    // Does not wait for the thread: that would deadlock if a handler is running on it that in turn
    // waits for the caller, as a handler that switches to the UI thread does.
    public void Dispose() => _stop.Set();

    private bool IsStopping => _stop.WaitOne(0);

    private void Run()
    {
        try
        {
            var nextScan = Environment.TickCount64;
            while (true)
            {
                try
                {
                    var untilScan = nextScan - Environment.TickCount64;
                    if (untilScan <= 0)
                    {
                        Scan();
                        untilScan = (long)ScanInterval.TotalMilliseconds;
                        nextScan = Environment.TickCount64 + untilScan;
                    }

                    WaitHandle[] signals = [_stop, .. _channels.Select(channel => channel.ReadCompleted)];
                    var signaled = WaitHandle.WaitAny(signals, (int)untilScan);
                    if (signaled == 0)
                        return;

                    // After a removal the next look waits a full interval, so that Windows has
                    // finished removing the device.
                    if (signaled != WaitHandle.WaitTimeout && !TryReceive(_channels[signaled - 1]))
                        nextScan = Environment.TickCount64 + (long)ScanInterval.TotalMilliseconds;
                }
                catch (Exception e)
                {
                    // Unhandled, it would end the whole process. The channels may be in any state now,
                    // so the next scan opens them again.
                    if (_loggedErrors.Add(e.ToString()))
                        Log($"unexpected error: {e}");
                    CloseChannels();
                    nextScan = Environment.TickCount64 + (long)ScanInterval.TotalMilliseconds;
                }
            }
        }
        finally
        {
            CloseChannels();
        }
    }

    private void Scan()
    {
        List<string> paths;
        try
        {
            paths = HidNative.GetHidDevicePaths().FindAll(IsDongle);
        }
        catch (Win32Exception e)
        {
            Log($"looking for the dongle failed: {Describe(e)}");
            return;
        }

        if (paths.Count == 0)
        {
            if (_isPresent)
                OnRemoved("no longer listed");
            return;
        }

        if (!_isPresent)
            SetPresent(true);

        // Not only after plugging in: the collections need not appear all at once, and one that
        // another program had locked may have become free.
        foreach (var path in paths)
        {
            if (!_channels.Exists(channel => channel.Path == path))
                TryOpen(path);
        }
    }

    private static bool IsDongle(string path) =>
        HidPath.TryParseIds(path, out var vid, out var pid) && vid == VendorId && pid == ProductId;

    private void TryOpen(string path)
    {
        try
        {
            var channel = OpenChannel.Open(path);
            _channels.Add(channel);
            _skippedPaths.Remove(path);
            Log($"channel opened: {channel.Kind}, {channel.ReportLength}-byte reports");
        }
        catch (Exception e) when (e is Win32Exception or NotSupportedException)
        {
            // Tried again with every scan, but logged only once per reason.
            var reason = Describe(e);
            if (_skippedPaths.GetValueOrDefault(path) == reason)
                return;

            _skippedPaths[path] = reason;
            Log($"channel skipped: {reason}, {path}");
        }
    }

    /// <summary>Passes on a completed read and starts the next one. Returns false on removal.</summary>
    private bool TryReceive(OpenChannel channel)
    {
        try
        {
            var data = channel.EndRead();
            Raise(ReportReceived, new HidReport(DateTimeOffset.Now, channel.Kind, data));
            channel.BeginRead();
            return true;
        }
        catch (Win32Exception e)
        {
            OnRemoved($"reading {channel.Kind} failed: {Describe(e)}");
            return false;
        }
    }

    private void OnRemoved(string reason)
    {
        Log($"dongle removed: {reason}");
        CloseChannels();
        _skippedPaths.Clear();
        SetPresent(false);
    }

    private void SetPresent(bool present)
    {
        _isPresent = present;
        Raise(PresenceChanged, present);
    }

    private void CloseChannels()
    {
        // Off the list first: closing one of them twice would free its memory twice.
        OpenChannel[] channels = [.. _channels];
        _channels.Clear();
        Array.ForEach(channels, channel => channel.Dispose());
    }

    private void Raise<T>(Action<T>? handlers, T value)
    {
        if (IsStopping)
            return;

        try
        {
            handlers?.Invoke(value);
        }
        catch (Exception e)
        {
            // Unhandled, it would end the whole process.
            Log($"event handler failed: {e}");
        }
    }

    // Silent after Dispose(), when the owner may already have closed the log.
    private void Log(string message)
    {
        if (!IsStopping)
            _log?.Invoke(message);
    }

    private static string Describe(Exception e) =>
        e is Win32Exception { NativeErrorCode: var code } ? $"{e.Message} (error {code})" : e.Message;

    /// <summary>An open HID collection with one read always pending.</summary>
    private sealed class OpenChannel : IDisposable
    {
        private readonly SafeFileHandle _device;
        private readonly ManualResetEvent _readCompleted = new(false);

        // Unmanaged, so that both stay in place while Windows writes to them.
        private readonly nint _buffer;
        private readonly nint _overlapped;

        private bool _readPending;

        private OpenChannel(string path, SafeFileHandle device, HidChannel kind, int reportLength)
        {
            Path = path;
            Kind = kind;
            ReportLength = reportLength;
            _device = device;
            _buffer = Marshal.AllocHGlobal(reportLength);
            _overlapped = Marshal.AllocHGlobal(Marshal.SizeOf<NativeOverlapped>());
        }

        public string Path { get; }

        public HidChannel Kind { get; }

        public int ReportLength { get; }

        public WaitHandle ReadCompleted => _readCompleted;

        /// <summary>Opens the collection and starts the first read.</summary>
        /// <exception cref="Win32Exception">Windows does not allow opening or reading it.</exception>
        /// <exception cref="NotSupportedException">It is not one of the known channels.</exception>
        public static OpenChannel Open(string path)
        {
            var device = HidNative.OpenForReading(path);
            OpenChannel? channel = null;
            try
            {
                var caps = HidNative.GetCaps(device);
                var kind = UsagePageMap.FromUsagePage(caps.UsagePage)
                    ?? throw new NotSupportedException($"unknown usage page 0x{caps.UsagePage:X4}");
                if (caps.InputReportByteLength == 0)
                    throw new NotSupportedException($"{kind} has no input reports");

                channel = new OpenChannel(path, device, kind, caps.InputReportByteLength);
                channel.BeginRead();
                return channel;
            }
            catch
            {
                channel?.Dispose();
                device.Dispose();
                throw;
            }
        }

        public void BeginRead()
        {
            var overlapped = new NativeOverlapped
            {
                EventHandle = _readCompleted.SafeWaitHandle.DangerousGetHandle(),
            };
            Marshal.StructureToPtr(overlapped, _overlapped, fDeleteOld: false);
            HidNative.BeginRead(_device, _buffer, ReportLength, _overlapped);
            _readPending = true;
        }

        /// <summary>Returns a copy of the report that has been read.</summary>
        public byte[] EndRead()
        {
            _readPending = false;
            var data = new byte[HidNative.EndRead(_device, _overlapped)];
            Marshal.Copy(_buffer, data, 0, data.Length);
            return data;
        }

        public void Dispose()
        {
            if (_readPending)
                HidNative.CancelRead(_device, _overlapped);

            _device.Dispose();
            _readCompleted.Dispose();
            Marshal.FreeHGlobal(_overlapped);
            Marshal.FreeHGlobal(_buffer);
        }
    }
}
