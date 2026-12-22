using System.Runtime.CompilerServices;
using Mmx200Companion.Core.Settings;

namespace Mmx200Companion.Core.ViewModels;

/// <summary>
/// The settings of the app. Holds all of them, also those that belong to other view models, and
/// saves them after every change.
/// </summary>
public sealed class SettingsViewModel : ObservableObject, IDisposable
{
    private readonly IAutostart _autostart;
    private readonly Debouncer _save;

    public SettingsViewModel(SettingsStore store, IAutostart autostart, IUiDispatcher ui, TimeProvider time)
    {
        Current = store.Load();
        _autostart = autostart;
        _save = new Debouncer(() => store.Save(Current), ui, time);
    }

    public bool StartWithWindows
    {
        get => Current.StartWithWindows;
        set
        {
            if (Change(Current with { StartWithWindows = value }))
                ApplyAutostart();
        }
    }

    public bool VolumeGuardEnabled
    {
        get => Current.VolumeGuardEnabled;
        set => Change(Current with { VolumeGuardEnabled = value });
    }

    /// <summary>5…100. Values outside are limited to this range.</summary>
    public int VolumeGuardPercent
    {
        get => Current.VolumeGuardPercent;
        set => Change(Current with { VolumeGuardPercent = value });
    }

    public bool TrustLinkReport
    {
        get => Current.TrustLinkReport;
        set => Change(Current with { TrustLinkReport = value });
    }

    internal AppSettings Current { get; private set; }

    /// <summary>Changes the settings and has them saved. Returns false if they are the same.</summary>
    internal bool Update(AppSettings settings)
    {
        settings = SettingsStore.Corrected(settings);
        if (settings == Current)
            return false;

        Current = settings;
        _save.Restart();
        return true;
    }

    /// <summary>
    /// Makes Windows follow the setting, which it does not do yet when the app runs for the first
    /// time.
    /// </summary>
    internal void ApplyAutostart()
    {
        if (_autostart.Enabled != StartWithWindows)
            _autostart.Enabled = StartWithWindows;
    }

    /// <summary>Saves what has not been saved yet.</summary>
    public void Dispose() => _save.Dispose();

    private bool Change(AppSettings settings, [CallerMemberName] string? property = null)
    {
        if (!Update(settings))
            return false;

        OnPropertyChanged(property);
        return true;
    }
}
