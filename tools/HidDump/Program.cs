// Prints what the dongle reports and the volume of its audio endpoints, for checks by hand.
// It only reads.
// Usage: dotnet run --project tools/HidDump [-- seconds]     (without seconds: until Ctrl+C)

using Mmx200Companion.Core.Audio;
using Mmx200Companion.Windows.Audio;
using Mmx200Companion.Windows.Device;

var duration = Timeout.InfiniteTimeSpan;
if (args.Length > 0)
{
    if (!int.TryParse(args[0], out var seconds) || seconds <= 0)
    {
        Console.Error.WriteLine("Usage: HidDump [seconds]");
        return 1;
    }

    duration = TimeSpan.FromSeconds(seconds);
}

using var endpoints = new DongleAudioEndpoints(message => Print($"[{message}]"));
endpoints.EndpointsChanged += ShowEndpoints;
ShowEndpoints();

using var monitor = new HidDongleMonitor(message => Print($"[{message}]"));
monitor.PresenceChanged += present => Print(present ? "dongle present" : "dongle missing");
monitor.ReportReceived += report =>
    Console.WriteLine($"{report.Time:HH:mm:ss.fff} {report.Channel} {Convert.ToHexString(report.Data)}");

monitor.Start();
Thread.Sleep(duration);
return 0;

void ShowEndpoints()
{
    ShowEndpoint("output", endpoints.Output, endpoints.OutputVolume, ShowOutputChange);
    ShowEndpoint("mic", endpoints.Mic, endpoints.MicVolume, ShowMicChange);
}

void ShowOutputChange() => ShowChange("output", endpoints.OutputVolume);

void ShowMicChange() => ShowChange("mic", endpoints.MicVolume);

static void ShowEndpoint(string direction, EndpointInfo? endpoint, IVolumeControl? volume, Action onChange)
{
    Print($"{direction}: {endpoint?.Name ?? "none"} {endpoint?.Guid} {Describe(volume)}");
    if (volume is null)
        return;

    // Not twice, if only the endpoint of the other direction has changed.
    volume.Changed -= onChange;
    volume.Changed += onChange;
}

static void ShowChange(string direction, IVolumeControl? volume) =>
    Print($"{direction} changed: {Describe(volume)}");

static string Describe(IVolumeControl? volume) =>
    volume is null ? "" : $"volume {volume.Level:P1}, {(volume.Muted ? "muted" : "not muted")}";

static void Print(string message) => Console.WriteLine($"{DateTimeOffset.Now:HH:mm:ss.fff} {message}");
