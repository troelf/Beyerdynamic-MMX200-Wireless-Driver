using System.ComponentModel;
using System.Windows.Input;
using Mmx200Companion.Core.Equalizer;

namespace Mmx200Companion.Core.ViewModels;

/// <summary>
/// Manages the profiles of one equalizer on behalf of the user, who is asked for a name where one is
/// needed. Whether that worked is told by <see cref="EqualizerViewModel.ProfileError"/>.
/// </summary>
public sealed class EqEditorViewModel : ObservableObject
{
    private readonly EqualizerViewModel _equalizer;
    private readonly ProfileStore _profiles;
    private readonly EqTarget _target;

    private bool _isNaming;
    private bool _isRenaming;
    private string _nameText = "";

    internal EqEditorViewModel(
        EqualizerViewModel equalizer, ProfileStore profiles, EqTarget target, EqSideViewModel side)
    {
        _equalizer = equalizer;
        _profiles = profiles;
        _target = target;
        Side = side;

        SaveCommand = new RelayCommand(() => equalizer.Save(target, side.ProfileName));
        SaveAsCommand = new RelayCommand(() => AskForName(isRenaming: false, ""));
        RenameCommand = new RelayCommand(() => AskForName(isRenaming: true, side.ProfileName));
        DeleteCommand = new RelayCommand(() => equalizer.Delete(target));
        ResetCommand = new RelayCommand(() => equalizer.Reset(target));
        ConfirmNameCommand = new RelayCommand(ConfirmName);
        CancelNameCommand = new RelayCommand(() => IsNaming = false);
        side.PropertyChanged += OnSideChanged;
    }

    public EqSideViewModel Side { get; }

    /// <summary>Saves the values in the selected profile, which must not be a built-in one.</summary>
    public ICommand SaveCommand { get; }

    /// <summary>Asks for a name to save the values as a new profile.</summary>
    public ICommand SaveAsCommand { get; }

    /// <summary>Asks for a new name for the selected profile, which must not be a built-in one.</summary>
    public ICommand RenameCommand { get; }

    /// <summary>Deletes the selected profile, which must not be a built-in one.</summary>
    public ICommand DeleteCommand { get; }

    /// <summary>Discards the values that have not been saved.</summary>
    public ICommand ResetCommand { get; }

    /// <summary>
    /// Whether the user is being asked for a name. Ends when it has been used, with
    /// <see cref="CancelNameCommand"/> and when another profile is selected.
    /// </summary>
    public bool IsNaming
    {
        get => _isNaming;
        private set => SetProperty(ref _isNaming, value);
    }

    /// <summary>Whether the name is for the selected profile, and not for a new one.</summary>
    public bool IsRenaming
    {
        get => _isRenaming;
        private set => SetProperty(ref _isRenaming, value);
    }

    public string NameText
    {
        get => _nameText;
        set
        {
            if (!SetProperty(ref _nameText, value))
                return;

            OnPropertyChanged(nameof(IsNameTaken));
            OnPropertyChanged(nameof(CanConfirmName));
        }
    }

    /// <summary>
    /// Whether another profile has this name. A new profile never replaces one that is there already.
    /// </summary>
    public bool IsNameTaken
    {
        get
        {
            var name = NameText.Trim();
            if (IsRenaming && IsSame(name, Side.ProfileName))
                return false;

            return _profiles.IsBuiltIn(name) || Side.ProfileNames.Any(other => IsSame(name, other));
        }
    }

    public bool CanConfirmName => !string.IsNullOrWhiteSpace(NameText) && !IsNameTaken;

    /// <summary>Saves or renames the profile, if the name can be used.</summary>
    public ICommand ConfirmNameCommand { get; }

    public ICommand CancelNameCommand { get; }

    private static bool IsSame(string name, string other) =>
        string.Equals(name, other, StringComparison.OrdinalIgnoreCase);

    private void AskForName(bool isRenaming, string name)
    {
        IsRenaming = isRenaming;
        NameText = name;
        IsNaming = true;

        // They depend on the purpose as well, and the text may be the same as the last time.
        OnPropertyChanged(nameof(IsNameTaken));
        OnPropertyChanged(nameof(CanConfirmName));
    }

    private void ConfirmName()
    {
        if (!IsNaming || !CanConfirmName)
            return;

        var hasSucceeded = IsRenaming
            ? _equalizer.Rename(_target, NameText)
            : _equalizer.Save(_target, NameText);
        if (hasSucceeded)
            IsNaming = false;
    }

    // The name was meant for the profile that was selected before.
    private void OnSideChanged(object? sender, PropertyChangedEventArgs e)
    {
        if (e.PropertyName == nameof(EqSideViewModel.ProfileName))
            IsNaming = false;
    }
}
