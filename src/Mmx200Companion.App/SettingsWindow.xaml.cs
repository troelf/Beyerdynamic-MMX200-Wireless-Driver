using System.Windows;
using Mmx200Companion.App.Resources;
using Mmx200Companion.Core.ViewModels;

namespace Mmx200Companion.App;

/// <summary>The settings, and what there is to know about the app.</summary>
public partial class SettingsWindow : Window
{
    private readonly AppWindows _windows;

    internal SettingsWindow(SettingsViewModel viewModel, AppWindows windows)
    {
        _windows = windows;
        InitializeComponent();
        DataContext = viewModel;
        VersionText.Text = string.Format(Strings.Version, AppPaths.Version);
        SettingsPath.Text = AppPaths.Settings;
        LogPath.Text = AppPaths.Logs;
    }

    private void OnOpenSettingsFolderClick(object sender, RoutedEventArgs e) =>
        _windows.OpenFolder(AppPaths.Settings);

    private void OnOpenLogFolderClick(object sender, RoutedEventArgs e) =>
        _windows.OpenFolder(AppPaths.Logs);
}
