using System.ComponentModel;
using System.Windows;
using H.NotifyIcon;
using Microsoft.Win32;
using Mmx200Companion.App.Resources;
using Mmx200Companion.Core.Device;
using Mmx200Companion.Core.ViewModels;

namespace Mmx200Companion.App;

/// <summary>The icon in the notification area: shows the state of the headset and opens everything else.</summary>
internal sealed class TrayIcon : IDisposable
{
    private readonly MainViewModel _viewModel;
    private readonly Action<string> _log;
    private readonly TaskbarIcon _icon;

    private (LinkState State, bool IsLight, int Size)? _shown;

    public TrayIcon(MainViewModel viewModel, AppWindows windows, Action<string> log)
    {
        _viewModel = viewModel;
        _log = log;
        _icon = new TaskbarIcon
        {
            NoLeftClickDelay = true,
            LeftClickCommand = new RelayCommand(() => windows.Flyout.Toggle()),
            ContextMenu = new TrayMenu(windows) { DataContext = viewModel },
        };

        // Windows sends this twice for the Enter key, so it must not close the flyout again.
        _icon.TrayKeyboardKeySelect += (_, _) => windows.Flyout.Open();

        Update();

        // The efficiency mode would make the sidetone stutter.
        _icon.ForceCreate(enablesEfficiencyMode: false);

        viewModel.PropertyChanged += OnViewModelChanged;
        SystemEvents.UserPreferenceChanged += OnPreferenceChanged;
        SystemEvents.DisplaySettingsChanged += OnDisplayChanged;
    }

    public void Dispose()
    {
        // These events are static and would keep this object alive.
        SystemEvents.UserPreferenceChanged -= OnPreferenceChanged;
        SystemEvents.DisplaySettingsChanged -= OnDisplayChanged;
        _viewModel.PropertyChanged -= OnViewModelChanged;

        var image = _icon.Icon;
        _icon.Dispose();
        image?.Dispose();
    }

    private void OnViewModelChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(MainViewModel.Link))
            Update();
    }

    // Windows raises these on any thread. The theme and the accent colour come as "General".
    private void OnPreferenceChanged(object? sender, UserPreferenceChangedEventArgs e)
    {
        if (e.Category is UserPreferenceCategory.General or UserPreferenceCategory.Color)
            Application.Current?.Dispatcher.BeginInvoke(Redraw);
    }

    private void OnDisplayChanged(object? sender, EventArgs e) =>
        Application.Current?.Dispatcher.BeginInvoke(Redraw);

    private void Redraw()
    {
        _shown = null;
        Update();
    }

    private void Update()
    {
        if (_icon.IsDisposed)
            return;

        var state = _viewModel.Link;
        _icon.ToolTipText = string.Format(Strings.TrayTip, Strings.AppName, LinkText.For(state));

        var (isLight, size) = (IsTaskbarLight(), Native.GetTrayIconSize());
        if (_shown == (state, isLight, size))
            return;

        // The icon in the notification area is a copy, but the old one must live until it is replaced.
        var previous = _icon.Icon;
        _icon.Icon = HeadphoneIcon.ForTray(state, isLight, size);
        _shown = (state, isLight, size);
        previous?.Dispose();
    }

    // Windows has a setting of its own for the taskbar, apart from that for the apps.
    private bool IsTaskbarLight()
    {
        try
        {
            using var key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Themes\Personalize");
            return key?.GetValue("SystemUsesLightTheme") is 1;
        }
        catch (Exception e)
        {
            _log($"cannot read the theme of the taskbar: {e.Message}");
            return false;
        }
    }
}
