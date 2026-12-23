using System.ComponentModel;
using System.Globalization;
using System.Windows;
using System.Windows.Markup;
using System.Windows.Threading;
using Mmx200Companion.Core.Equalizer;
using Mmx200Companion.Core.Settings;
using Mmx200Companion.Core.ViewModels;
using Mmx200Companion.Windows;
using Mmx200Companion.Windows.Audio;
using Mmx200Companion.Windows.Device;
using Mmx200Companion.Windows.Equalizer;
using Mmx200Companion.Windows.Settings;

namespace Mmx200Companion.App;

/// <summary>Puts the app together when it starts and takes it apart when it exits.</summary>
public partial class App : Application
{
    private const string InstanceName = "Mmx200Companion";

    // For automated checks: exits after that many seconds, in the same way as the tray menu does.
    // Such a run also leaves the autostart of Windows alone.
    private const string ExitAfterSwitch = "--exit-after";

#if DEBUG
    private const bool IsDebugBuild = true;
#else
    private const bool IsDebugBuild = false;
#endif

    // For what the background still has to do on exit, such as writing the last equalizer change.
    private static readonly TimeSpan DrainTimeout = TimeSpan.FromSeconds(3);

    private readonly FileLogger _logger = new(AppPaths.Logs);

    // Null until created, and for good in a second instance.
    private Mutex? _instance;
    private HidDongleMonitor? _monitor;
    private DongleAudioEndpoints? _endpoints;
    private WasapiSidetone? _sidetone;
    private BackgroundRunner? _background;
    private MainViewModel? _viewModel;
    private TrayIcon? _trayIcon;

    protected override void OnStartup(StartupEventArgs e)
    {
        base.OnStartup(e);
        if (!IsFirstInstance())
        {
            Shutdown();
            return;
        }

        LogUnhandledExceptions();
        _logger.Write($"started, version {AppPaths.Version}");
        try
        {
            // Otherwise WPF would format numbers and times the American way.
            FrameworkElement.LanguageProperty.OverrideMetadata(
                typeof(FrameworkElement),
                new FrameworkPropertyMetadata(XmlLanguage.GetLanguage(CultureInfo.CurrentCulture.IetfLanguageTag)));

            // The switch alone counts, even if its value turns out to be wrong below.
            Compose(exitsByItself: e.Args.Contains(ExitAfterSwitch));
            ExitAfter(e.Args);
        }
        catch (Exception exception)
        {
            // Half an app could not even be closed. An icon that Windows refuses does not end up here:
            // it is tried again.
            _logger.Write($"cannot start: {exception}");
            Shutdown(1);
        }
    }

    protected override void OnExit(ExitEventArgs e)
    {
        if (_viewModel is not null)
            _logger.Write("exiting");

        // The order matters. The view model hands its last changes to the background, which in turn
        // uses the services.
        Try("removing the icon", () => _trayIcon?.Dispose());
        Try("closing the view model", () => _viewModel?.Dispose());
        Try("finishing the background work", () =>
        {
            if (_background?.Stop(DrainTimeout) == false)
                _logger.Write("the background work is not done yet, exiting anyway");
        });
        Try("closing the sidetone", () => _sidetone?.Dispose());
        Try("closing the audio endpoints", () => _endpoints?.Dispose());
        Try("closing the dongle", () => _monitor?.Dispose());

        if (_viewModel is not null)
            _logger.Write("exited");

        _logger.Dispose();
        _instance?.Dispose();
        base.OnExit(e);
    }

    private bool IsFirstInstance()
    {
        try
        {
            _instance = new Mutex(initiallyOwned: false, InstanceName, out var isFirst);
            return isFirst;
        }
        catch (UnauthorizedAccessException)
        {
            // It belongs to an instance that runs as administrator.
            return false;
        }
    }

    private void Compose(bool exitsByItself)
    {
        Action<string> log = _logger.Write;

        _monitor = new HidDongleMonitor(log);
        _endpoints = new DongleAudioEndpoints(log);
        _sidetone = new WasapiSidetone(_endpoints, log);
        _background = new BackgroundRunner(log);
        _viewModel = new MainViewModel(
            _monitor,
            _endpoints,
            _sidetone,
            new EqualizerService(new RegistryApoLocator(log), log),
            new ProfileStore(AppPaths.Settings, log),
            new SettingsStore(AppPaths.Settings, log),
            CreateAutostart(exitsByItself, log),
            new UiDispatcher(Dispatcher),
            _background);
        _viewModel.PropertyChanged += LogLink;

        _trayIcon = new TrayIcon(_viewModel, new AppWindows(_viewModel, log), log, onGivenUp: () => Shutdown(1));
        _viewModel.Start();
    }

    // Neither a build under development nor an automated check of the published app must end up in
    // the autostart of Windows.
    private static IAutostart CreateAutostart(bool exitsByItself, Action<string> log) =>
        AutostartPolicy.UsesWindows(IsDebugBuild, exitsByItself)
            ? new RunKeyAutostart(Environment.ProcessPath!, log)
            : new NoAutostart();

    private void ExitAfter(string[] args)
    {
        var index = Array.IndexOf(args, ExitAfterSwitch);
        if (index < 0)
            return;

        // Nobody is there to close the app if this is wrong.
        if (!int.TryParse(args.ElementAtOrDefault(index + 1), CultureInfo.InvariantCulture, out var seconds) || seconds < 0)
            throw new ArgumentException($"{ExitAfterSwitch} needs a number of seconds.");

        var timer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(seconds) };
        timer.Tick += (_, _) =>
        {
            timer.Stop();
            Shutdown();
        };
        timer.Start();
    }

    private void LogLink(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.Link))
            _logger.Write($"link state: {_viewModel?.Link}");
    }

    private void LogUnhandledExceptions()
    {
        DispatcherUnhandledException += (_, e) =>
        {
            _logger.Write($"unhandled exception on the UI thread: {e.Exception}");
            e.Handled = true;
        };
        AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            _logger.Write($"unhandled exception, the app ends: {e.ExceptionObject}");
        TaskScheduler.UnobservedTaskException += (_, e) =>
        {
            _logger.Write($"unhandled exception in a task: {e.Exception}");
            e.SetObserved();
        };
    }

    // What fails must not keep the rest from being closed.
    private void Try(string what, Action action)
    {
        try
        {
            action();
        }
        catch (Exception e)
        {
            _logger.Write($"{what} failed: {e}");
        }
    }
}
