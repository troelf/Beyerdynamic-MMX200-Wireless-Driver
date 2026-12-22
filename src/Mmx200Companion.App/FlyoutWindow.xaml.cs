using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;
using System.Windows.Media;
using Mmx200Companion.Core.Shell;
using Mmx200Companion.Core.ViewModels;

namespace Mmx200Companion.App;

/// <summary>
/// The small window above the notification area. Goes away as soon as the user turns to something else.
/// </summary>
public partial class FlyoutWindow : Window
{
    private const double DistanceToTaskbar = 12;

    // How long a click on the tray icon may take. Its first half closes the flyout, because it takes
    // the focus away, so that the second half must not open it again.
    private static readonly TimeSpan ClickDuration = TimeSpan.FromMilliseconds(300);

    private readonly MainViewModel _viewModel;
    private readonly AppWindows _windows;
    private readonly nint _handle;

    // In milliseconds since Windows was started.
    private long _closedAt;

    internal FlyoutWindow(MainViewModel viewModel, AppWindows windows)
    {
        _viewModel = viewModel;
        _windows = windows;
        InitializeComponent();
        DataContext = viewModel;

        _handle = new WindowInteropHelper(this).EnsureHandle();
        Native.RoundCorners(_handle);
    }

    /// <summary>For a click on the tray icon.</summary>
    public void Toggle()
    {
        if (IsVisible)
            Hide();
        else if (Environment.TickCount64 - _closedAt > ClickDuration.TotalMilliseconds)
            Open();
    }

    public void Open()
    {
        _viewModel.RefreshEqualizer();

        // Not to be seen until it is where it belongs: its size is only known once it is shown.
        Native.Cloak(_handle, true);
        Show();
        MoveToTaskbar();
        Native.Cloak(_handle, false);
        Activate();
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        if (!IsVisible)
            return;

        _closedAt = Environment.TickCount64;
        Hide();
    }

    protected override void OnKeyDown(KeyEventArgs e)
    {
        base.OnKeyDown(e);
        if (!e.Handled && e.Key == Key.Escape)
            Hide();
    }

    // Alt+F4 as well only hides it. WPF ignores this when the app exits.
    protected override void OnClosing(CancelEventArgs e)
    {
        base.OnClosing(e);
        e.Cancel = true;
        Hide();
    }

    protected override void OnRenderSizeChanged(SizeChangedInfo sizeInfo)
    {
        base.OnRenderSizeChanged(sizeInfo);
        if (IsVisible)
            MoveToTaskbar();
    }

    private void MoveToTaskbar()
    {
        var scale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        MoveToTaskbar(scale);

        // Its size in pixels has changed if that was a move to a monitor with another scaling.
        var newScale = VisualTreeHelper.GetDpi(this).DpiScaleX;
        if (newScale != scale)
            MoveToTaskbar(newScale);
    }

    private void MoveToTaskbar(double scale)
    {
        var (taskbar, edge, workArea) = Native.FindTaskbar();
        var (x, y) = FlyoutPlacement.Place(
            workArea, taskbar, edge, ToPixels(ActualWidth), ToPixels(ActualHeight), ToPixels(DistanceToTaskbar));
        Native.Move(_handle, x, y);

        int ToPixels(double size) => (int)Math.Ceiling(size * scale);
    }

    private void OnEqualizerClick(object sender, RoutedEventArgs e)
    {
        Hide();
        _windows.OpenEqualizer();
    }

    private void OnMicEqualizerClick(object sender, RoutedEventArgs e)
    {
        Hide();
        _windows.OpenEqualizer(showMic: true);
    }

    private void OnDiagnosticsClick(object sender, RoutedEventArgs e)
    {
        Hide();
        _windows.OpenDiagnostics();
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e)
    {
        Hide();
        _windows.OpenSettings();
    }
}
