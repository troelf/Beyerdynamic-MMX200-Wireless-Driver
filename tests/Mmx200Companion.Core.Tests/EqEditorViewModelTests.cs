using Mmx200Companion.Core.Equalizer;
using Mmx200Companion.Core.Settings;
using Mmx200Companion.Core.Tests.Fakes;
using Mmx200Companion.Core.ViewModels;

namespace Mmx200Companion.Core.Tests;

public sealed class EqEditorViewModelTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly ProfileStore _profiles;

    public EqEditorViewModelTests() => _profiles = new ProfileStore(_dir.Path);

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Tells_whether_the_selected_profile_is_a_built_in_one()
    {
        var side = Create(selected: "Mein").Side;
        var changes = new PropertyChanges(side);
        Assert.False(side.IsBuiltIn);

        side.ProfileName = "Bass";

        Assert.True(side.IsBuiltIn);
        Assert.Contains(nameof(EqSideViewModel.IsBuiltIn), changes);
    }

    [Fact]
    public void Save_stores_the_values_in_the_selected_profile()
    {
        var editor = Create(selected: "Mein");
        editor.Side.Bands[0].GainDb = 5;

        editor.SaveCommand.Execute(null);

        Assert.Equal(5, _profiles.Get(EqTarget.Mic, "Mein").GainsDb[0]);
        Assert.False(editor.IsNaming);
    }

    [Fact]
    public void Save_as_asks_for_a_name_and_stores_the_values_under_it()
    {
        var editor = Create(selected: "Mein");
        editor.Side.Bands[0].GainDb = 5;
        Assert.False(editor.IsNaming);

        editor.SaveAsCommand.Execute(null);
        Assert.True(editor.IsNaming);
        Assert.False(editor.IsRenaming);
        Assert.Equal("", editor.NameText);
        Assert.False(editor.CanConfirmName);

        editor.NameText = " Neu ";
        Assert.True(editor.CanConfirmName);
        editor.ConfirmNameCommand.Execute(null);

        Assert.False(editor.IsNaming);
        Assert.Equal("Neu", editor.Side.ProfileName);
        Assert.Equal(5, _profiles.Get(EqTarget.Mic, "Neu").GainsDb[0]);
        Assert.Equal(1, _profiles.Get(EqTarget.Mic, "Mein").GainsDb[0]);
    }

    [Fact]
    public void Rename_starts_with_the_present_name()
    {
        var editor = Create(selected: "Mein");

        editor.RenameCommand.Execute(null);
        Assert.True(editor.IsNaming);
        Assert.True(editor.IsRenaming);
        Assert.Equal("Mein", editor.NameText);

        editor.NameText = "Neu";
        editor.ConfirmNameCommand.Execute(null);

        Assert.False(editor.IsNaming);
        Assert.Equal("Neu", editor.Side.ProfileName);
        Assert.Equal(["Neutral", "Stimme klar", "Neu"], editor.Side.ProfileNames);
    }

    [Fact]
    public void Delete_and_reset_act_on_the_own_side()
    {
        var editor = Create(selected: "Mein");

        editor.Side.Bands[0].GainDb = 5;
        editor.ResetCommand.Execute(null);
        Assert.Equal(1, editor.Side.Bands[0].GainDb);

        editor.DeleteCommand.Execute(null);
        Assert.Equal("Neutral", editor.Side.ProfileName);
        Assert.Equal(["Neutral", "Stimme klar"], editor.Side.ProfileNames);
    }

    // A profile must not be overwritten just because somebody has forgotten that it exists.
    [Theory]
    [InlineData("Mein")]
    [InlineData(" mein ")]
    [InlineData("neutral")]
    [InlineData("Bass")] // built in for the output only, but taken everywhere
    public void Save_as_does_not_take_a_name_that_exists(string name)
    {
        var editor = Create(selected: "Mein");
        editor.Side.Bands[0].GainDb = 5;
        editor.SaveAsCommand.Execute(null);

        editor.NameText = name;
        editor.ConfirmNameCommand.Execute(null);

        Assert.True(editor.IsNameTaken);
        Assert.False(editor.CanConfirmName);
        Assert.True(editor.IsNaming);
        Assert.Equal(1, _profiles.Get(EqTarget.Mic, "Mein").GainsDb[0]);
    }

    [Theory]
    [InlineData("MEIN", false)] // only another way to write the own name
    [InlineData("Mein", false)]
    [InlineData("anderes", true)]
    [InlineData("Shooter", true)]
    public void Rename_takes_every_name_but_those_of_other_profiles(string name, bool isTaken)
    {
        _profiles.Save(EqTarget.Mic, new("Anderes", 0, []));
        var editor = Create(selected: "Mein");
        editor.RenameCommand.Execute(null);

        editor.NameText = name;
        editor.ConfirmNameCommand.Execute(null);

        Assert.Equal(isTaken, editor.IsNaming);
        Assert.Equal(isTaken ? "Mein" : name, editor.Side.ProfileName);
    }

    [Theory]
    [InlineData("")]
    [InlineData("  ")]
    public void Blank_name_cannot_be_confirmed_but_is_not_called_taken(string name)
    {
        var editor = Create(selected: "Mein");
        editor.SaveAsCommand.Execute(null);

        editor.NameText = name;
        editor.ConfirmNameCommand.Execute(null);

        Assert.False(editor.CanConfirmName);
        Assert.False(editor.IsNameTaken);
        Assert.True(editor.IsNaming);
    }

    [Fact]
    public void Cancel_changes_nothing()
    {
        var editor = Create(selected: "Mein");
        editor.RenameCommand.Execute(null);
        editor.NameText = "Neu";

        editor.CancelNameCommand.Execute(null);

        Assert.False(editor.IsNaming);
        Assert.Equal("Mein", editor.Side.ProfileName);
    }

    // The name was meant for the profile that was selected before.
    [Fact]
    public void Selecting_another_profile_cancels()
    {
        var editor = Create(selected: "Mein");
        editor.RenameCommand.Execute(null);

        editor.Side.ProfileName = "Stimme klar";

        Assert.False(editor.IsNaming);
    }

    [Fact]
    public void Name_can_be_entered_again_after_an_error()
    {
        var editor = Create(selected: "Mein");
        editor.SaveAsCommand.Execute(null);
        editor.NameText = "Neu";

        using (File.Open(_dir.File("profiles.json"), FileMode.Open, FileAccess.Read, FileShare.Read))
            editor.ConfirmNameCommand.Execute(null);

        Assert.True(editor.IsNaming);
        Assert.Equal("Neu", editor.NameText);
    }

    [Fact]
    public void Changes_are_reported()
    {
        var editor = Create(selected: "Mein");
        var changes = new PropertyChanges(editor);

        editor.SaveAsCommand.Execute(null);
        Assert.Contains(nameof(EqEditorViewModel.IsNaming), changes);

        changes.Clear();
        editor.NameText = "Mein";
        Assert.Contains(nameof(EqEditorViewModel.NameText), changes);
        Assert.Contains(nameof(EqEditorViewModel.IsNameTaken), changes);

        changes.Clear();
        editor.NameText = "Neu";
        Assert.Contains(nameof(EqEditorViewModel.IsNameTaken), changes);
        Assert.Contains(nameof(EqEditorViewModel.CanConfirmName), changes);

        changes.Clear();
        editor.CancelNameCommand.Execute(null);
        editor.RenameCommand.Execute(null);
        Assert.Contains(nameof(EqEditorViewModel.IsNaming), changes);
        Assert.Contains(nameof(EqEditorViewModel.IsRenaming), changes);
    }

    /// <summary>The editor of the microphone, which has a profile "Mein" with 1 dB in the first band.</summary>
    private EqEditorViewModel Create(string selected)
    {
        _profiles.Save(EqTarget.Mic, new("Mein", 0, [1]));
        new SettingsStore(_dir.Path).Save(new AppSettings { MicEq = new(true, selected) });

        var ui = new FakeQueue();
        var time = new FakeTime();
        var settings = new SettingsViewModel(new SettingsStore(_dir.Path), new FakeAutostart(), ui, time);
        var service = new EqualizerService(new FakeLocator());
        return new EqualizerViewModel(service, _profiles, settings, ui, new FakeQueue(), time).MicEditor;
    }
}
