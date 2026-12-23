using Mmx200Companion.Core.Equalizer;

namespace Mmx200Companion.Core.ViewModels;

/// <summary>
/// The equalizers of output and microphone. Hands every change to Equalizer APO, once a series of
/// changes has ended.
/// </summary>
public sealed class EqualizerViewModel : ObservableObject, IDisposable
{
    // Only used in the background, because it may only be used by one thread at a time and may wait
    // for files.
    private readonly EqualizerService _service;

    private readonly ProfileStore _profiles;
    private readonly IUiDispatcher _ui;
    private readonly IBackgroundRunner _background;
    private readonly Debouncer _apply;

    // The endpoints that are there now, unlike those the equalizers are applied to.
    private string? _outputGuid;
    private string? _micGuid;

    // Only used in the background: the config folder and the content that Equalizer APO has got.
    private (string? Dir, string Content)? _applied;

    private ApoStatus _status = ApoStatus.NotInstalled;
    private bool _hasOtherEntries;
    private string? _applyError;
    private string? _profileError;

    public EqualizerViewModel(
        EqualizerService service,
        ProfileStore profiles,
        SettingsViewModel settings,
        IUiDispatcher ui,
        IBackgroundRunner background,
        TimeProvider time)
    {
        _service = service;
        _profiles = profiles;
        _ui = ui;
        _background = background;
        _apply = new Debouncer(() => UseService(Apply), ui, time);

        Output = new EqSideViewModel(EqTarget.Output, profiles, settings);
        Mic = new EqSideViewModel(EqTarget.Mic, profiles, settings);
        Output.Edited += OnEdited;
        Mic.Edited += OnEdited;
        OutputEditor = new EqEditorViewModel(this, profiles, EqTarget.Output, Output);
        MicEditor = new EqEditorViewModel(this, profiles, EqTarget.Mic, Mic);
    }

    public EqSideViewModel Output { get; }

    public EqSideViewModel Mic { get; }

    /// <summary>For managing the profiles of the output.</summary>
    public EqEditorViewModel OutputEditor { get; }

    /// <summary>The same for the microphone.</summary>
    public EqEditorViewModel MicEditor { get; }

    /// <summary>What is known about Equalizer APO since the last time it was looked for.</summary>
    public ApoStatus Status
    {
        get => _status;
        private set => SetProperty(ref _status, value);
    }

    /// <summary>
    /// Whether to tell the user that Equalizer APO has entries that are not from this app and can
    /// change the sound as well.
    /// </summary>
    public bool HasOtherEntries
    {
        get => _hasOtherEntries;
        private set => SetProperty(ref _hasOtherEntries, value);
    }

    /// <summary>Why the equalizers could not be handed to Equalizer APO; null if they were.</summary>
    public string? ApplyError
    {
        get => _applyError;
        private set => SetProperty(ref _applyError, value);
    }

    /// <summary>
    /// Why the last attempt to save, rename or delete a profile failed; null if it did not. Goes
    /// away with the next change.
    /// </summary>
    public string? ProfileError
    {
        get => _profileError;
        private set => SetProperty(ref _profileError, value);
    }

    /// <summary>Saves the current values as a profile of that name and selects it.</summary>
    /// <returns>False if that failed; see <see cref="ProfileError"/>.</returns>
    public bool Save(EqTarget target, string name)
    {
        var side = Side(target);
        var profile = side.ToProfile(name).Normalized();
        if (!TryChange(() => _profiles.Save(target, profile), () => IsStored(target, profile)))
            return false;

        side.RefreshNames();
        side.Select(profile);
        return true;
    }

    /// <summary>Renames the selected profile. Values that have not been saved are kept.</summary>
    /// <returns>False if that failed; see <see cref="ProfileError"/>.</returns>
    public bool Rename(EqTarget target, string newName)
    {
        var side = Side(target);
        var name = newName.Trim();
        if (!TryChange(() => _profiles.Rename(target, side.ProfileName, name), () => Exists(target, name)))
            return false;

        side.RefreshNames();
        side.Select(side.ToProfile(name));
        return true;
    }

    /// <summary>Deletes the selected profile and selects "Neutral".</summary>
    /// <returns>False if that failed; see <see cref="ProfileError"/>.</returns>
    public bool Delete(EqTarget target)
    {
        var side = Side(target);
        var name = side.ProfileName;
        if (!TryChange(() => _profiles.Delete(target, name), () => !Exists(target, name)))
            return false;

        side.RefreshNames();
        side.Select(_profiles.Get(target, name));
        return true;
    }

    /// <summary>Discards the values that have not been saved.</summary>
    public void Reset(EqTarget target)
    {
        ProfileError = null;
        var side = Side(target);
        side.Select(_profiles.Get(target, side.ProfileName));
    }

    /// <summary>
    /// Looks for Equalizer APO again, which may have been installed or set up in the meantime.
    /// </summary>
    public void Refresh()
    {
        var (outputGuid, micGuid) = (_outputGuid, _micGuid);
        UseService((output, mic) =>
        {
            var previous = _service.Status;
            _service.Refresh(outputGuid, micGuid);

            // Not without need: Equalizer APO loads its files again whenever one is written.
            if (_service.Status != previous || _service.LastError is not null)
                Apply(output, mic);
        });
    }

    /// <summary>
    /// Applies the equalizers to these endpoints from now on. One that is gone keeps its equalizer:
    /// it may come back when the app is not running, and Equalizer APO works without the app.
    /// </summary>
    /// <param name="outputGuid">The output endpoint in braces; null if there is none.</param>
    /// <param name="micGuid">The microphone endpoint in braces; null if there is none.</param>
    internal void UseEndpoints(string? outputGuid, string? micGuid)
    {
        _outputGuid = outputGuid;
        _micGuid = micGuid;
        Output.RememberEndpoint(outputGuid);
        Mic.RememberEndpoint(micGuid);
        UseService((output, mic) =>
        {
            _service.Refresh(outputGuid, micGuid);
            if (_applied != Wanted(output, mic))
                Apply(output, mic);
        });
    }

    /// <summary>Applies what has not been applied yet.</summary>
    public void Dispose() => _apply.Dispose();

    private EqSideViewModel Side(EqTarget target) => target == EqTarget.Output ? Output : Mic;

    private void OnEdited()
    {
        ProfileError = null;
        _apply.Restart();
    }

    // In the background.
    private void Apply(EqSide output, EqSide mic)
    {
        _service.Apply(output, mic);
        _applied = _service.LastError is null ? Wanted(output, mic) : null;
    }

    private (string? Dir, string Content) Wanted(EqSide output, EqSide mic) =>
        (_service.Status.ConfigDir, EqConfigWriter.Build(output, mic));

    /// <summary>Has the action run in the background with the current values, then shows the result.</summary>
    private void UseService(Action<EqSide, EqSide> action)
    {
        var output = Output.ToEqSide();
        var mic = Mic.ToEqSide();
        _background.Run(() =>
        {
            action(output, mic);
            var (status, hasOtherEntries, error) = (_service.Status, _service.HasOtherEntries, _service.LastError);
            _ui.Post(() =>
            {
                Status = status;
                HasOtherEntries = hasOtherEntries;
                ApplyError = error;
            });
        });
    }

    /// <summary>Changes the stored profiles and keeps the error if that fails.</summary>
    /// <param name="change">The change.</param>
    /// <param name="hasSucceeded">Asked afterwards, because the store only logs IO errors.</param>
    private bool TryChange(Action change, Func<bool> hasSucceeded)
    {
        try
        {
            change();
            ProfileError = hasSucceeded() ? null : "The profiles could not be saved. See the log for details.";
        }
        catch (Exception e) when (e is ArgumentException or InvalidOperationException)
        {
            ProfileError = e.Message;
        }

        return ProfileError is null;
    }

    private bool Exists(EqTarget target, string name) => _profiles.Get(target, name).Name == name;

    private bool IsStored(EqTarget target, EqProfile profile)
    {
        var stored = _profiles.Get(target, profile.Name);
        return stored.Name == profile.Name
            && stored.PreampDb == profile.PreampDb
            && stored.GainsDb.SequenceEqual(profile.GainsDb);
    }
}

/// <summary>The equalizer of one audio path: whether it is on, its profile and its values.</summary>
public sealed class EqSideViewModel : ObservableObject
{
    private readonly EqTarget _target;
    private readonly ProfileStore _profiles;
    private readonly SettingsViewModel _settings;

    private string _profileName = "";
    private IReadOnlyList<string> _profileNames;
    private double _preampDb;

    internal EqSideViewModel(EqTarget target, ProfileStore profiles, SettingsViewModel settings)
    {
        _target = target;
        _profiles = profiles;
        _settings = settings;
        _profileNames = ReadNames();
        Bands = [.. EqProfile.BandsHz.Select(hz => new EqBandViewModel(hz, () => Edited?.Invoke()))];
        Show(profiles.Get(target, Selection.ProfileName));
    }

    /// <summary>Raised after every change that can be heard.</summary>
    internal event Action? Edited;

    public bool Enabled
    {
        get => Selection.Enabled;
        set
        {
            if (value == Enabled)
                return;

            Selection = Selection with { Enabled = value };
            OnPropertyChanged();
            Edited?.Invoke();
        }
    }

    /// <summary>
    /// The selected profile. Selecting another one discards the values that have not been saved.
    /// </summary>
    public string ProfileName
    {
        get => _profileName;
        set
        {
            // A combo box sets null while its list of names is being replaced.
            if (value is not null && value != _profileName)
                Select(_profiles.Get(_target, value));
        }
    }

    /// <summary>
    /// Whether the selected profile is a built-in one, which cannot be overwritten, renamed or deleted.
    /// </summary>
    public bool IsBuiltIn => _profiles.IsBuiltIn(ProfileName);

    public IReadOnlyList<string> ProfileNames
    {
        get => _profileNames;
        private set => SetProperty(ref _profileNames, value);
    }

    /// <summary>Values outside the range of <see cref="EqProfile"/> are limited to it.</summary>
    public double PreampDb
    {
        get => _preampDb;
        set
        {
            if (!double.IsNaN(value)
                && SetProperty(ref _preampDb, Math.Clamp(value, EqProfile.MinPreampDb, EqProfile.MaxPreampDb)))
                Edited?.Invoke();
        }
    }

    /// <summary>One entry per band of <see cref="EqProfile.BandsHz"/>.</summary>
    public IReadOnlyList<EqBandViewModel> Bands { get; }

    private EqSelection Selection
    {
        get => _target == EqTarget.Output ? _settings.Current.OutputEq : _settings.Current.MicEq;
        set => _settings.Update(_target == EqTarget.Output
            ? _settings.Current with { OutputEq = value }
            : _settings.Current with { MicEq = value });
    }

    /// <summary>The endpoint that is there now or, if there is none, was there last.</summary>
    private string? LastEndpointGuid =>
        _target == EqTarget.Output ? _settings.Current.LastOutputEndpointGuid : _settings.Current.LastMicEndpointGuid;

    /// <param name="guid">The endpoint in braces; null if there is none, which changes nothing.</param>
    internal void RememberEndpoint(string? guid)
    {
        if (guid is not null)
            _settings.Remember(_target == EqTarget.Output
                ? _settings.Current with { LastOutputEndpointGuid = guid }
                : _settings.Current with { LastMicEndpointGuid = guid });
    }

    /// <summary>The current values, whether saved or not, as a profile.</summary>
    internal EqProfile ToProfile(string name) => new(name, PreampDb, [.. Bands.Select(band => band.GainDb)]);

    internal EqSide ToEqSide() => new(LastEndpointGuid, Enabled, ToProfile(ProfileName));

    /// <summary>Makes this the selected profile and shows its values.</summary>
    internal void Select(EqProfile profile)
    {
        Selection = Selection with { ProfileName = profile.Name };
        Show(profile);
    }

    /// <summary>To be called after the stored profiles have changed.</summary>
    internal void RefreshNames() => ProfileNames = ReadNames();

    private IReadOnlyList<string> ReadNames() => [.. _profiles.For(_target).Select(profile => profile.Name)];

    private void Show(EqProfile profile)
    {
        PreampDb = profile.PreampDb;
        foreach (var (band, gain) in Bands.Zip(profile.GainsDb))
            band.GainDb = gain;

        // Reported even if it is the same: a combo box has lost it when the names were replaced.
        _profileName = profile.Name;
        OnPropertyChanged(nameof(ProfileName));
        OnPropertyChanged(nameof(IsBuiltIn));
    }
}

/// <summary>One band of an equalizer.</summary>
public sealed class EqBandViewModel : ObservableObject
{
    private readonly Action _onChanged;
    private double _gainDb;

    internal EqBandViewModel(int hz, Action onChanged)
    {
        Hz = hz;
        _onChanged = onChanged;
    }

    public int Hz { get; }

    /// <summary>Values beyond ±<see cref="EqProfile.MaxGainDb"/> are limited to it.</summary>
    public double GainDb
    {
        get => _gainDb;
        set
        {
            if (!double.IsNaN(value)
                && SetProperty(ref _gainDb, Math.Clamp(value, -EqProfile.MaxGainDb, EqProfile.MaxGainDb)))
                _onChanged();
        }
    }
}
