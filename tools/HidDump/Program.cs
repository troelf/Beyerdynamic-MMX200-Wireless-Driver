// Prints what the dongle reports and the volume of its audio endpoints, for checks by hand.
// It only reads. With "sidetone", it instead plays the microphone of the headset back on the
// headset, at a level of 0…1 (default 0.2).
// Usage: dotnet run --project tools/HidDump [-- seconds]     (without seconds: until Ctrl+C)
//        dotnet run --project tools/HidDump -- sidetone [seconds [level]]

using System.Globalization;
using Mmx200Companion.Core.Audio;
using Mmx200Companion.Windows.Audio;
using Mmx200Companion.Windows.Device;

var isSidetone = args is ["sidetone", ..];
var numbers = isSidetone ? args[1..] : args;
var seconds = 0;
var level = 0.2f;
if (numbers.Length > (isSidetone ? 2 : 1)
    || (numbers.Length > 0 && (!int.TryParse(numbers[0], out seconds) || seconds <= 0))
    || (numbers.Length > 1 && !float.TryParse(numbers[1], CultureInfo.InvariantCulture, out level)))
{
    Console.Error.WriteLine("Usage: HidDump [seconds] | HidDump sidetone [seconds [level]]");
    return 1;
}

var duration = seconds > 0 ? TimeSpan.FromSeconds(seconds) : Timeout.InfiniteTimeSpan;

using var endpoints = new DongleAudioEndpoints(message => Print($"[{message}]"));
endpoints.EndpointsChanged += ShowEndpoints;
ShowEndpoints();

if (isSidetone)
{
    using var sidetone = new WasapiSidetone(endpoints, message => Print($"[{message}]")) { Level = level };
    sidetone.Stopped += () => Print($"sidetone failed, running: {sidetone.Running}");
    sidetone.Start();
    Print($"sidetone running: {sidetone.Running}, level {sidetone.Level:P0}");
    Thread.Sleep(duration);

    sidetone.Stop();
    Print($"sidetone running: {sidetone.Running}");
    Thread.Sleep(500); // For the message that the devices are closed.
    return 0;
}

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
