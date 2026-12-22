// Prints what the dongle reports, for checks by hand. It only reads.
// Usage: dotnet run --project tools/HidDump [-- seconds]     (without seconds: until Ctrl+C)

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

using var monitor = new HidDongleMonitor(message => Print($"[{message}]"));
monitor.PresenceChanged += present => Print(present ? "dongle present" : "dongle missing");
monitor.ReportReceived += report =>
    Console.WriteLine($"{report.Time:HH:mm:ss.fff} {report.Channel} {Convert.ToHexString(report.Data)}");

monitor.Start();
Thread.Sleep(duration);
return 0;

static void Print(string message) => Console.WriteLine($"{DateTimeOffset.Now:HH:mm:ss.fff} {message}");
