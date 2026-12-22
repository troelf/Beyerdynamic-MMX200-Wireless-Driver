using System.Diagnostics;
using System.IO;
using System.Windows;
using Mmx200Companion.Core.ViewModels;

namespace Mmx200Companion.App;

/// <summary>Opens the windows of the app, each of them only once.</summary>
internal sealed class AppWindows(MainViewModel viewModel, Action<string> log)
{
    private FlyoutWindow? _flyout;
    private EqualizerWindow? _equalizer;
    private DiagnosticWindow? _diagnostics;
    private SettingsWindow? _settings;

    /// <summary>Hidden when not used, not closed, so that it opens quickly.</summary>
    public FlyoutWindow Flyout => _flyout ??= new FlyoutWindow(viewModel, this);

    public void OpenEqualizer(bool showMic = false)
    {
        Open(ref _equalizer, () => new EqualizerWindow(viewModel), () => _equalizer = null);
        if (showMic)
            _equalizer?.ShowMic();
    }

    public void OpenDiagnostics() =>
        Open(ref _diagnostics, () => new DiagnosticWindow(viewModel.Diagnostics, log), () => _diagnostics = null);

    public void OpenSettings() =>
        Open(ref _settings, () => new SettingsWindow(viewModel.Settings, this), () => _settings = null);

    /// <summary>Shows a folder of the app in the Explorer.</summary>
    public void OpenFolder(string path)
    {
        try
        {
            // The app creates its folders only when it needs them.
            Directory.CreateDirectory(path);
            Process.Start(new ProcessStartInfo(path) { UseShellExecute = true })?.Dispose();
        }
        catch (Exception e)
        {
            log($"cannot open {path}: {e.Message}");
        }
    }

    private static void Open<T>(ref T? window, Func<T> create, Action onClosed)
        where T : Window
    {
        if (window is null)
        {
            window = create();
            window.Closed += (_, _) => onClosed();
            window.Show();
        }
        else if (window.WindowState == WindowState.Minimized)
        {
            window.WindowState = WindowState.Normal;
        }

        window.Activate();
    }
}
