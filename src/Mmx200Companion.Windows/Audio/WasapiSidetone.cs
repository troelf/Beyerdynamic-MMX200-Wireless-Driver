using Mmx200Companion.Core.Audio;
using NAudio.CoreAudioApi;
using NAudio.Wave;
using NAudio.Wave.SampleProviders;

namespace Mmx200Companion.Windows.Audio;

/// <summary>
/// Plays the microphone of the dongle back on the output of the dongle, with as little delay as
/// Windows allows for programs that share the devices with others.
/// </summary>
/// <remarks>
/// Each run has a thread of its own, which opens the devices, waits for the end and closes them
/// again. Stopping only signals to it, so it can be done from everywhere, even from an event.
/// </remarks>
public sealed class WasapiSidetone : ISidetone
{
    // Windows rounds this up to the smallest buffer it can keep filled, which is 22 ms.
    private const int DeviceBufferMilliseconds = 20;

    private const int BufferMilliseconds = 100;

    // After a hiccup of one of the devices, more may be waiting between the microphone and the
    // output than before, and that would stay so. Above the maximum it is cut down to the reserve.
    private const int MaxDelayMilliseconds = 60;
    private const int ReserveMilliseconds = 20;

    private static readonly TimeSpan StartTimeout = TimeSpan.FromSeconds(5);

    private readonly IAudioEndpoints _endpoints;
    private readonly Action<string>? _log;

    // Guards the writing of the fields below. Never held while waiting or calling others.
    private readonly Lock _lock = new();
    private volatile Session? _session;
    private volatile bool _disposed;

    private volatile float _level = 1f;

    /// <param name="endpoints">Is asked for the endpoints with every start; not disposed.</param>
    /// <param name="log">
    /// Receives a message for everything noteworthy, on any thread. It must not throw.
    /// </param>
    public WasapiSidetone(IAudioEndpoints endpoints, Action<string>? log = null)
    {
        _endpoints = endpoints;
        _log = log;
    }

    public event Action? Stopped;

    public bool Running => _session is { IsRunning: true };

    public float Level
    {
        get => _level;
        set => _level = Math.Clamp(value, 0f, 1f);
    }

    public void Start()
    {
        Session? session;
        lock (_lock)
        {
            session = _session;
            if (session is null || session.HasEnded)
            {
                if (_disposed || _endpoints.Output is not { } output || _endpoints.Mic is not { } mic)
                    return;

                session = new Session();
                _session = session;
                StartThread(session, output.Id, mic.Id);
            }
        }

        if (session.WaitUntilOpened(StartTimeout))
            return;

        // The thread closes everything as soon as Windows lets it.
        Detach(session);
        session.End();
        Log("sidetone not started: Windows does not respond");
    }

    public void Stop()
    {
        Session? session;
        lock (_lock)
        {
            session = _session;
            _session = null;
        }

        session?.End();
    }

    public void Dispose()
    {
        lock (_lock)
            _disposed = true;
        Stop();
    }

    private void StartThread(Session session, string outputId, string micId)
    {
        var thread = new Thread(() => Run(session, outputId, micId)) { IsBackground = true, Name = "Sidetone" };
        thread.SetApartmentState(ApartmentState.MTA);
        thread.Start();
    }

    private void Run(Session session, string outputId, string micId)
    {
        try
        {
            Play(session, outputId, micId);
        }
        catch (Exception e)
        {
            // Not only COMException: .NET turns some of the error codes into other types.
            session.End(e);
        }

        var wasRequested = !Detach(session);

        // Only now, so that Start() finds the result. Nothing may be logged before, because the
        // log could be waiting for the thread that is in Start().
        var wasRunning = session.SetOpened();
        var reason = session.Failure is { } failure ? $": {failure.Message}" : "";
        Log($"sidetone {(wasRunning ? "stopped" : "not started")}{reason}");

        if (wasRunning && !wasRequested)
            RaiseStopped();
    }

    /// <summary>Returns when the session has ended and the devices are closed.</summary>
    private void Play(Session session, string outputId, string micId)
    {
        using var enumerator = new MMDeviceEnumerator();
        using var output = enumerator.GetDevice(outputId);
        using var mic = enumerator.GetDevice(micId);
        using var player = new WasapiOut(output, AudioClientShareMode.Shared, true, DeviceBufferMilliseconds);
        using var recorder = new WasapiCapture(mic, true, DeviceBufferMilliseconds);
        var outputFormat = player.OutputWaveFormat;
        var micFormat = recorder.WaveFormat;

        // Windows converts to the sample rate asked for.
        recorder.WaveFormat = WaveFormat.CreateIeeeFloatWaveFormat(
            outputFormat.SampleRate, Math.Min(micFormat.Channels, 2));
        var buffer = new BufferedWaveProvider(recorder.WaveFormat)
        {
            BufferLength = recorder.WaveFormat.ConvertLatencyToByteSize(BufferMilliseconds),
            DiscardOnBufferOverflow = true,
        };
        var volume = new VolumeSampleProvider(buffer.ToSampleProvider().ToStereo()) { Volume = _level };

        recorder.DataAvailable += (_, e) =>
        {
            volume.Volume = _level;
            buffer.AddSamples(e.Buffer, 0, e.BytesRecorded);
            LimitDelay(buffer);
        };
        recorder.RecordingStopped += (_, e) => session.End(e.Exception);
        player.PlaybackStopped += (_, e) => session.End(e.Exception);

        player.Init(volume);
        recorder.StartRecording();
        player.Play();

        // Closing the recorder while it is still starting could, with bad timing, never return.
        SpinWait.SpinUntil(() => recorder.CaptureState != CaptureState.Starting, StartTimeout);
        if (session.HasEnded)
            return;

        session.SetOpened();
        Log($"sidetone started: microphone {micFormat}, output {outputFormat}");
        session.WaitForEnd();
    }

    /// <summary>Returns false if the session was not the current one any more.</summary>
    private bool Detach(Session session)
    {
        lock (_lock)
        {
            if (_session != session)
                return false;

            _session = null;
            return true;
        }
    }

    private static void LimitDelay(BufferedWaveProvider buffer)
    {
        var buffered = buffer.BufferedBytes;
        if (buffered <= buffer.WaveFormat.ConvertLatencyToByteSize(MaxDelayMilliseconds))
            return;

        var excess = new byte[buffered - buffer.WaveFormat.ConvertLatencyToByteSize(ReserveMilliseconds)];
        buffer.Read(excess, 0, excess.Length);
    }

    private void RaiseStopped()
    {
        if (_disposed)
            return;

        try
        {
            Stopped?.Invoke();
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
        if (!_disposed)
            _log?.Invoke(message);
    }

    /// <summary>The state of one run.</summary>
    private sealed class Session
    {
        // Need no disposal, because nobody uses their wait handles.
        private readonly ManualResetEventSlim _opened = new();
        private readonly ManualResetEventSlim _ended = new();
        private Exception? _failure;

        public bool IsRunning => _opened.IsSet && !_ended.IsSet;

        public bool HasEnded => _ended.IsSet;

        /// <summary>The first failure, null if there was none.</summary>
        public Exception? Failure => _failure;

        /// <summary>Lets <see cref="WaitUntilOpened"/> return. Returns whether it already did.</summary>
        public bool SetOpened()
        {
            var wasOpened = _opened.IsSet;
            _opened.Set();
            return wasOpened;
        }

        public void End(Exception? failure = null)
        {
            if (failure is not null)
                Interlocked.CompareExchange(ref _failure, failure, null);
            _ended.Set();
        }

        /// <summary>Returns false if it takes longer than the timeout.</summary>
        public bool WaitUntilOpened(TimeSpan timeout) => _opened.Wait(timeout);

        public void WaitForEnd() => _ended.Wait();
    }
}
