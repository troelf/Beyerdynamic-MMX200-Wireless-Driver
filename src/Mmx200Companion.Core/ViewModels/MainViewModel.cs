using System.ComponentModel;
using Mmx200Companion.Core.Audio;
using Mmx200Companion.Core.Device;
using Mmx200Companion.Core.Equalizer;
using Mmx200Companion.Core.Settings;

namespace Mmx200Companion.Core.ViewModels;

/// <summary>Ties the services together and shows their state to the UI.</summary>
/// <remarks>
/// The services raise their events on background threads. Every handler here only posts to the UI
/// thread, and what is still waiting there when the view model is disposed is ignored.
/// </remarks>
public sealed class MainViewModel : ObservableObject, IDisposable
{
    private readonly IDongleMonitor _monitor;
    private readonly IAudioEndpoints _endpoints;
    private readonly ISidetone _sidetone;
    private readonly IBackgroundRunner _background;
    private readonly ClosableDispatcher _ui;
    private readonly DiagnosticLog _log = new();

    // Its methods are only called in the background, because they wait while the sidetone is starting.
    private readonly SidetoneController _sidetoneSwitch;

    private readonly VolumeChannel _output;
    private readonly VolumeChannel _mic;

    private LinkStateTracker _tracker;
    private LinkState _link = LinkState.DongleMissing;
    private bool _audioAvailable;
    private bool _sidetoneEnabled;
    private bool _showSidetoneNotice;
    private int _pendingSidetoneCalls;
    private bool _isStarted;

    /// <summary>Does not take over the services: the caller disposes them, after this.</summary>
    /// <param name="monitor">Watches the dongle; started by <see cref="Start"/>.</param>
    /// <param name="endpoints">The audio endpoints of the dongle.</param>
    /// <param name="sidetone">The sidetone.</param>
    /// <param name="equalizer">Not to be used by anyone else.</param>
    /// <param name="profiles">The equalizer profiles.</param>
    /// <param name="settings">Read once, now.</param>
    /// <param name="autostart">Whether Windows starts the app.</param>
    /// <param name="ui">The UI thread.</param>
    /// <param name="background">For everything that would block the UI thread.</param>
    /// <param name="time">The clock; null for that of the system.</param>
    public MainViewModel(
        IDongleMonitor monitor,
        IAudioEndpoints endpoints,
        ISidetone sidetone,
        EqualizerService equalizer,
        ProfileStore profiles,
        SettingsStore settings,
        IAutostart autostart,
        IUiDispatcher ui,
        IBackgroundRunner background,
        TimeProvider? time = null)
    {
        time ??= TimeProvider.System;
        _monitor = monitor;
        _endpoints = endpoints;
        _sidetone = sidetone;
        _background = background;
        _ui = new ClosableDispatcher(ui);
        _sidetoneSwitch = new SidetoneController(sidetone);
        _output = new VolumeChannel(this, nameof(OutputVolume), nameof(OutputMuted));
        _mic = new VolumeChannel(this, nameof(MicVolume), nameof(MicMuted));

        Settings = new SettingsViewModel(settings, autostart, _ui, time);
        Settings.PropertyChanged += OnSettingChanged;

        Diagnostics = new DiagnosticViewModel(_log, _ui, time);

        Equalizer = new EqualizerViewModel(equalizer, profiles, Settings, _ui, background, time);
        Equalizer.PropertyChanged += OnEqualizerChanged;
        Equalizer.Output.PropertyChanged +=
            (_, e) => OnEqSideChanged(e, nameof(OutputEqEnabled), nameof(OutputProfile));
        Equalizer.Mic.PropertyChanged +=
            (_, e) => OnEqSideChanged(e, nameof(MicEqEnabled), nameof(MicProfile));

        _tracker = CreateTracker();
    }

    public EqualizerViewModel Equalizer { get; }

    public DiagnosticViewModel Diagnostics { get; }

    public SettingsViewModel Settings { get; }

    public LinkState Link
    {
        get => _link;
        private set => SetProperty(ref _link, value);
    }

    /// <summary>Whether both endpoints are there.</summary>
    public bool AudioAvailable
    {
        get => _audioAvailable;
        private set => SetProperty(ref _audioAvailable, value);
    }

    /// <summary>
    /// 0…100, in whole percent. Setting it has no effect while there is no output endpoint; the same
    /// goes for the other volume and mute properties and their endpoints.
    /// </summary>
    public double OutputVolume
    {
        get => _output.Percent;
        set => _output.Percent = value;
    }

    public bool OutputMuted
    {
        get => _output.Muted;
        set => _output.Muted = value;
    }

    /// <summary>0…100, in whole percent.</summary>
    public double MicVolume
    {
        get => _mic.Percent;
        set => _mic.Percent = value;
    }

    public bool MicMuted
    {
        get => _mic.Muted;
        set => _mic.Muted = value;
    }

    /// <summary>
    /// Whether the sidetone is on or being switched on. Cannot be switched on while the headset is
    /// out of reach, and goes off by itself when it gets out of reach or the sidetone fails.
    /// </summary>
    public bool SidetoneEnabled
    {
        get => _sidetoneEnabled;
        set
        {
            if (value == _sidetoneEnabled)
                return;

            if (!value)
            {
                ShowSidetone(false);
                CallSidetone(sidetone => sidetone.Disable());
            }
            else if (AudioAvailable && Link is not (LinkState.Disconnected or LinkState.DongleMissing))
            {
                ShowSidetone(true);
                EnableSidetone();
            }
        }
    }

    /// <summary>0…1. Values outside are limited to this range.</summary>
    public double SidetoneLevel
    {
        get => Settings.Current.SidetoneLevel;
        set
        {
            if (!Settings.Update(Settings.Current with { SidetoneLevel = value }))
                return;

            _sidetone.Level = (float)SidetoneLevel;
            OnPropertyChanged();
        }
    }

    /// <summary>
    /// Whether to tell the user that the sidetone is delayed: from the first time it is switched on
    /// until it is switched off again.
    /// </summary>
    public bool ShowSidetoneNotice
    {
        get => _showSidetoneNotice;
        private set => SetProperty(ref _showSidetoneNotice, value);
    }

    /// <summary>Whether Equalizer APO is installed, no matter for which devices it is enabled.</summary>
    public bool ApoInstalled => Equalizer.Status.Installed;

    /// <summary>Whether at least one of the equalizers has an effect when switched on.</summary>
    public bool EqAvailable => OutputEqAvailable || MicEqAvailable;

    public bool OutputEqAvailable => Equalizer.Status is { Installed: true, OutputEnabled: true };

    public bool MicEqAvailable => Equalizer.Status is { Installed: true, MicEnabled: true };

    /// <summary>Why the equalizers could not be handed to Equalizer APO; null if they were.</summary>
    public string? EqError => Equalizer.ApplyError;

    public bool OutputEqEnabled
    {
        get => Equalizer.Output.Enabled;
        set => Equalizer.Output.Enabled = value;
    }

    public string OutputProfile
    {
        get => Equalizer.Output.ProfileName;
        set => Equalizer.Output.ProfileName = value;
    }

    public bool MicEqEnabled
    {
        get => Equalizer.Mic.Enabled;
        set => Equalizer.Mic.Enabled = value;
    }

    public string MicProfile
    {
        get => Equalizer.Mic.ProfileName;
        set => Equalizer.Mic.ProfileName = value;
    }

    /// <summary>The state in which the headset counts as connected.</summary>
    private LinkState ConnectedState => Settings.TrustLinkReport ? LinkState.Connected : LinkState.Unknown;

    /// <summary>Connects to the services. Does nothing the second time or once disposed.</summary>
    public void Start()
    {
        if (_isStarted || _ui.IsClosed)
            return;

        _isStarted = true;
        Settings.ApplyAutostart();

        _sidetone.Level = (float)SidetoneLevel;
        _sidetoneSwitch.EnabledChanged += OnSidetoneChanged;

        _endpoints.EndpointsChanged += OnEndpointsChanged;
        UpdateEndpoints();

        _monitor.PresenceChanged += OnPresenceChanged;
        _monitor.ReportReceived += OnReportReceived;
        _tracker.OnPresenceChanged(_monitor.IsPresent);
        _monitor.Start();
    }

    /// <summary>
    /// Looks for Equalizer APO again, which may have been installed or set up in the meantime. To be
    /// called when a window with equalizer settings opens.
    /// </summary>
    public void RefreshEqualizer() => Equalizer.Refresh();

    /// <summary>Saves and applies the last changes and disconnects from the services.</summary>
    public void Dispose()
    {
        if (_ui.IsClosed)
            return;

        _ui.Close();
        _monitor.PresenceChanged -= OnPresenceChanged;
        _monitor.ReportReceived -= OnReportReceived;
        _endpoints.EndpointsChanged -= OnEndpointsChanged;
        _sidetoneSwitch.EnabledChanged -= OnSidetoneChanged;
        _output.Attach(null);
        _mic.Attach(null);
        Equalizer.Dispose();
        Settings.Dispose();
    }

    // The handlers of the services, on background threads.

    private void OnPresenceChanged(bool present) => _ui.Post(() => _tracker.OnPresenceChanged(present));

    private void OnReportReceived(HidReport report)
    {
        // The log is thread-safe. Adding right here keeps the order of reports and notes.
        _log.Add(report);
        _ui.Post(() => _tracker.OnReport(report));
    }

    private void OnEndpointsChanged() => _ui.Post(UpdateEndpoints);

    private void OnSidetoneChanged() => _ui.Post(SyncSidetone);

    // Everything below runs on the UI thread.

    private LinkStateTracker CreateTracker()
    {
        var tracker = new LinkStateTracker(Settings.TrustLinkReport);

        // Before subscribing, because the dongle has not just been plugged in.
        if (_isStarted)
            tracker.OnPresenceChanged(_monitor.IsPresent);

        tracker.Changed += OnLinkChanged;
        return tracker;
    }

    private void OnSettingChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName != nameof(SettingsViewModel.TrustLinkReport))
            return;

        _tracker = CreateTracker();
        ShowLink(_tracker.State);
    }

    private void OnLinkChanged(LinkState state)
    {
        ShowLink(state);
        if (state == ConnectedState)
            GuardVolume();
    }

    private void ShowLink(LinkState state)
    {
        Link = state;
        CallSidetone(sidetone => sidetone.OnLinkState(state));
    }

    private void UpdateEndpoints()
    {
        // Windows takes a while to set up the output of a dongle that has just been plugged in, so
        // it may appear only after the headset counts as connected.
        if (_output.Attach(_endpoints.OutputVolume) && Link == ConnectedState)
            GuardVolume();

        _mic.Attach(_endpoints.MicVolume);

        var bothPresent = _output.IsAttached && _mic.IsAttached;
        AudioAvailable = bothPresent;
        CallSidetone(sidetone => sidetone.OnEndpointsChanged(bothPresent));

        Equalizer.UseEndpoints(_endpoints.Output?.Guid, _endpoints.Mic?.Guid);
    }

    private void GuardVolume() => VolumeGuard.Apply(_endpoints.OutputVolume, Settings.Current);

    private void EnableSidetone()
    {
        var noticeShown = Settings.Current.SidetoneNoticeShown;
        var showNotice = false;
        CallSidetone(sidetone => showNotice = sidetone.Enable(noticeShown), whenDone: () =>
        {
            if (!showNotice || !SidetoneEnabled)
                return;

            ShowSidetoneNotice = true;
            Settings.Update(Settings.Current with { SidetoneNoticeShown = true });
        });
    }

    /// <summary>Has the call made in the background, then shows the result.</summary>
    private void CallSidetone(Action<SidetoneController> call, Action? whenDone = null)
    {
        _pendingSidetoneCalls++;
        _background.Run(() =>
        {
            call(_sidetoneSwitch);
            _ui.Post(() =>
            {
                _pendingSidetoneCalls--;
                SyncSidetone();
                whenDone?.Invoke();
            });
        });
    }

    private void SyncSidetone()
    {
        // With calls still to come, the switch shows what the user wants, not what is.
        if (_pendingSidetoneCalls == 0)
            ShowSidetone(_sidetoneSwitch.Enabled);
    }

    private void ShowSidetone(bool enabled)
    {
        SetProperty(ref _sidetoneEnabled, enabled, nameof(SidetoneEnabled));
        if (!enabled)
            ShowSidetoneNotice = false;
    }

    private void OnEqualizerChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EqualizerViewModel.ApplyError))
        {
            OnPropertyChanged(nameof(EqError));
        }
        else if (e.PropertyName == nameof(EqualizerViewModel.Status))
        {
            OnPropertyChanged(nameof(ApoInstalled));
            OnPropertyChanged(nameof(OutputEqAvailable));
            OnPropertyChanged(nameof(MicEqAvailable));
            OnPropertyChanged(nameof(EqAvailable));
        }
    }

    private void OnEqSideChanged(PropertyChangedEventArgs e, string enabledProperty, string profileProperty)
    {
        if (e.PropertyName == nameof(EqSideViewModel.Enabled))
            OnPropertyChanged(enabledProperty);
        else if (e.PropertyName == nameof(EqSideViewModel.ProfileName))
            OnPropertyChanged(profileProperty);
    }

    /// <summary>The volume and mute properties of one endpoint, which may come and go.</summary>
    /// <remarks>
    /// They only ever show what the endpoint reports, because Windows can refuse a change: a
    /// microphone must not be shown as muted while others can hear it. Whoever has set a value that
    /// was not accepted is told so by a change to the value that is shown.
    /// </remarks>
    private sealed class VolumeChannel(MainViewModel owner, string volumeProperty, string mutedProperty)
    {
        private IVolumeControl? _control;
        private double _percent;
        private bool _muted;

        public bool IsAttached => _control is not null;

        public double Percent
        {
            get => _percent;
            set
            {
                if (_control is null || double.IsNaN(value))
                    return;

                var percent = Math.Round(Math.Clamp(value, 0, 100));
                if (percent == _percent)
                    return;

                _control.Level = (float)(percent / 100);
                Read();
                if (percent != _percent)
                    owner.OnPropertyChanged(volumeProperty);
            }
        }

        public bool Muted
        {
            get => _muted;
            set
            {
                if (_control is null || value == _muted)
                    return;

                _control.Muted = value;
                Read();
                if (value != _muted)
                    owner.OnPropertyChanged(mutedProperty);
            }
        }

        /// <summary>
        /// Follows this volume from now on; null for none. Returns whether there is a new one.
        /// </summary>
        public bool Attach(IVolumeControl? control)
        {
            if (control == _control)
                return false;

            if (_control is not null)
                _control.Changed -= OnChanged;

            _control = control;
            if (control is null)
                return false;

            control.Changed += OnChanged;
            Read();
            return true;
        }

        // On a background thread.
        private void OnChanged() => owner._ui.Post(Read);

        // Whole percents, as Windows shows them. Otherwise a slider would be moved while it is being
        // dragged, because devices round the volume that is set.
        private void Read()
        {
            if (_control is null)
                return;

            owner.SetProperty(ref _percent, Math.Round(_control.Level * 100.0), volumeProperty);
            owner.SetProperty(ref _muted, _control.Muted, mutedProperty);
        }
    }

    /// <summary>Drops everything that has not been run when it is closed.</summary>
    private sealed class ClosableDispatcher(IUiDispatcher ui) : IUiDispatcher
    {
        // Only used on the UI thread.
        public bool IsClosed { get; private set; }

        public void Close() => IsClosed = true;

        public void Post(Action action) => ui.Post(() =>
        {
            if (!IsClosed)
                action();
        });
    }
}
