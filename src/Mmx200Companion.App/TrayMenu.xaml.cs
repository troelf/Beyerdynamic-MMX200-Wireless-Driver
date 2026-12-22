using System.Windows;
using System.Windows.Controls;

namespace Mmx200Companion.App;

/// <summary>The menu of the tray icon. Its data context is the main view model.</summary>
public partial class TrayMenu : ContextMenu
{
    private readonly AppWindows _windows;

    internal TrayMenu(AppWindows windows)
    {
        _windows = windows;
        InitializeComponent();
    }

    private void OnSettingsClick(object sender, RoutedEventArgs e) => _windows.OpenSettings();

    private void OnExitClick(object sender, RoutedEventArgs e) => Application.Current.Shutdown();
}
