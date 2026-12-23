using Mmx200Companion.Core.Equalizer;
using Mmx200Companion.Core.Settings;
using Mmx200Companion.Core.Tests.Fakes;
using Mmx200Companion.Core.ViewModels;

namespace Mmx200Companion.Core.Tests;

public sealed class EqualizerViewModelTests : IDisposable
{
    private const string OutputGuid = "{03974355-2716-4cb8-9290-1a61678792d3}";
    private const string MicGuid = "{82b1f11e-6a46-44bf-b0a9-4649a0b67b07}";
    private const string OtherGuid = "{5c1a3f0e-7b2d-4e6f-8a90-b1c2d3e4f506}";

    private readonly TempDir _dir = new();
    private readonly TempDir _apoDir = new();
    private readonly FakeLocator _locator;
    private readonly EqualizerService _service;
    private readonly ProfileStore _profiles;
    private readonly FakeQueue _ui = new();
    private readonly FakeQueue _background = new();
    private readonly FakeTime _time = new();
    private int _applyCount;

    public EqualizerViewModelTests()
    {
        Directory.CreateDirectory(_apoDir.Path);
        _locator = new() { Status = new(true, _apoDir.Path, true, true) };
        _service = new EqualizerService(_locator);
        _service.BeforeMove = path =>
        {
            if (path == EqFile)
                _applyCount++;
        };
        _profiles = new ProfileStore(_dir.Path);
    }

    public void Dispose()
    {
        _dir.Dispose();
        _apoDir.Dispose();
    }

    [Fact]
    public void Shows_the_stored_profile_as_bands()
    {
        Store(new AppSettings { OutputEq = new(true, "Bass"), MicEq = new(false, "Stimme klar") });

        var viewModel = Create();

        Assert.True(viewModel.Output.Enabled);
        Assert.Equal("Bass", viewModel.Output.ProfileName);
        Assert.Equal(["Neutral", "Bass", "Shooter"], viewModel.Output.ProfileNames);
        Assert.Equal(-5.5, viewModel.Output.PreampDb);
        Assert.Equal(EqProfile.BandsHz, viewModel.Output.Bands.Select(band => band.Hz));
        Assert.Equal([4, 4, 2.5, 0.5, 0, 0, 0, 0, 0, 0], Gains(viewModel.Output));

        Assert.False(viewModel.Mic.Enabled);
        Assert.Equal("Stimme klar", viewModel.Mic.ProfileName);
        Assert.Equal(["Neutral", "Stimme klar"], viewModel.Mic.ProfileNames);
        Assert.Equal(-12, viewModel.Mic.Bands[0].GainDb);
    }

    [Fact]
    public void Creating_applies_nothing()
    {
        Create();
        _time.Advance(1000);

        Assert.Equal(0, _applyCount);
    }

    [Fact]
    public void Band_change_applies_after_debounce()
    {
        var viewModel = CreateWithEndpoints(new AppSettings { OutputEq = new(true, "Neutral") });

        viewModel.Output.Bands[0].GainDb = 3;
        _time.Advance(149);
        Assert.Equal(0, _applyCount);

        viewModel.Output.Bands[0].GainDb = 6;
        _time.Advance(149);
        Assert.Equal(0, _applyCount);

        _time.Advance(1);
        Assert.Equal(1, _applyCount);
        AssertApplied(output: new("", 0, [6]));
    }

    [Fact]
    public void Preamp_change_applies()
    {
        var viewModel = CreateWithEndpoints(new AppSettings { MicEq = new(true, "Neutral") });

        viewModel.Mic.PreampDb = -2.5;
        _time.Advance(150);

        AssertApplied(mic: new("", -2.5, []));
    }

    [Fact]
    public void Values_stay_in_their_ranges()
    {
        var output = Create().Output;

        output.PreampDb = -100;
        output.Bands[0].GainDb = 100;
        output.Bands[1].GainDb = -100;
        output.Bands[2].GainDb = 1;
        output.Bands[2].GainDb = double.NaN;

        Assert.Equal(-24, output.PreampDb);
        Assert.Equal([12, -12, 1], Gains(output)[..3]);

        output.PreampDb = 100;
        output.PreampDb = double.NaN;
        Assert.Equal(12, output.PreampDb);
    }

    [Fact]
    public void Changes_are_reported()
    {
        var output = Create().Output;
        var changes = new PropertyChanges(output);
        var bandChanges = new PropertyChanges(output.Bands[3]);

        output.Enabled = true;
        output.PreampDb = -1;
        output.Bands[3].GainDb = 1;
        output.Bands[3].GainDb = 1;

        Assert.Equal([nameof(EqSideViewModel.Enabled), nameof(EqSideViewModel.PreampDb)], changes);
        Assert.Equal([nameof(EqBandViewModel.GainDb)], bandChanges);
    }

    [Fact]
    public void Selecting_a_profile_shows_applies_and_persists_it()
    {
        var viewModel = CreateWithEndpoints(new AppSettings { OutputEq = new(true, "Neutral") });
        viewModel.Output.Bands[9].GainDb = 7; // is discarded

        viewModel.Output.ProfileName = "Bass";
        _time.Advance(150);

        Assert.Equal([4, 4, 2.5, 0.5, 0, 0, 0, 0, 0, 0], Gains(viewModel.Output));
        AssertApplied(output: _profiles.Get(EqTarget.Output, "Bass"));
        Assert.Equal(new EqSelection(true, "Bass"), Stored().OutputEq);
        Assert.Equal(new EqSelection(false, "Neutral"), Stored().MicEq);
    }

    [Fact]
    public void Switching_off_applies_an_empty_side_and_persists()
    {
        var viewModel = CreateWithEndpoints(
            new AppSettings { OutputEq = new(true, "Bass"), MicEq = new(true, "Stimme klar") });

        viewModel.Output.Enabled = false;
        _time.Advance(150);

        AssertApplied(mic: _profiles.Get(EqTarget.Mic, "Stimme klar"));
        Assert.Equal(new EqSelection(false, "Bass"), Stored().OutputEq);
    }

    [Fact]
    public void Switching_keeps_unsaved_changes()
    {
        var output = Create().Output;
        output.Bands[0].GainDb = 3;

        output.Enabled = true;

        Assert.Equal(3, output.Bands[0].GainDb);
    }

    // As a combo box does while its list of names is being replaced.
    [Fact]
    public void Missing_name_is_ignored()
    {
        Store(new AppSettings { OutputEq = new(true, "Bass") });
        var output = Create().Output;

        output.ProfileName = null!;

        Assert.Equal("Bass", output.ProfileName);
    }

    [Fact]
    public void Unknown_stored_profile_is_shown_as_Neutral_and_stays_stored()
    {
        Store(new AppSettings { OutputEq = new(false, "Fehlt") });
        var output = Create().Output;

        Assert.Equal("Neutral", output.ProfileName);

        output.Enabled = true;
        _time.Advance(150);

        Assert.Equal(new EqSelection(true, "Fehlt"), Stored().OutputEq);
    }

    [Fact]
    public void Reset_restores_stored_profile()
    {
        var viewModel = CreateWithEndpoints(new AppSettings { OutputEq = new(true, "Bass") });
        viewModel.Output.PreampDb = 0;
        viewModel.Output.Bands[9].GainDb = 7;
        _time.Advance(150);

        viewModel.Reset(EqTarget.Output);
        _time.Advance(150);

        Assert.Equal(-5.5, viewModel.Output.PreampDb);
        Assert.Equal([4, 4, 2.5, 0.5, 0, 0, 0, 0, 0, 0], Gains(viewModel.Output));
        AssertApplied(output: _profiles.Get(EqTarget.Output, "Bass"));
    }

    [Fact]
    public void Save_adds_and_selects_the_profile()
    {
        var viewModel = Create();
        viewModel.Mic.PreampDb = -2;
        viewModel.Mic.Bands[0].GainDb = 3;

        Assert.True(viewModel.Save(EqTarget.Mic, " Mein "));
        _time.Advance(150);

        Assert.Equal("Mein", viewModel.Mic.ProfileName);
        Assert.Equal(["Neutral", "Stimme klar", "Mein"], viewModel.Mic.ProfileNames);
        Assert.Equal(3, viewModel.Mic.Bands[0].GainDb);
        Assert.Equal("Mein", Stored().MicEq.ProfileName);
        Assert.Null(viewModel.ProfileError);

        var saved = _profiles.Get(EqTarget.Mic, "Mein");
        Assert.Equal(-2, saved.PreampDb);
        Assert.Equal([3, 0, 0, 0, 0, 0, 0, 0, 0, 0], saved.GainsDb);
        Assert.DoesNotContain("Mein", viewModel.Output.ProfileNames);
    }

    [Fact]
    public void Save_overwrites_the_profile_of_that_name()
    {
        _profiles.Save(EqTarget.Output, new("Mein", 0, [1]));
        Store(new AppSettings { OutputEq = new(false, "Mein") });
        var viewModel = Create();
        viewModel.Output.Bands[0].GainDb = 2;

        Assert.True(viewModel.Save(EqTarget.Output, "Mein"));

        Assert.Equal(2, _profiles.Get(EqTarget.Output, "Mein").GainsDb[0]);
        Assert.Equal("Mein", viewModel.Output.ProfileName);
    }

    [Theory]
    [InlineData("bass", "\"bass\" is a built-in profile and cannot be changed.")]
    [InlineData("MEIN", "There already is a profile \"Mein\".")]
    [InlineData(" ", "A profile name needs 1 to 40 characters.")]
    public void Name_that_cannot_be_saved_is_an_error(string name, string error)
    {
        _profiles.Save(EqTarget.Output, new("Mein", 0, [1]));
        var viewModel = Create();
        var changes = new PropertyChanges(viewModel);
        viewModel.Output.Bands[0].GainDb = 2;

        Assert.False(viewModel.Save(EqTarget.Output, name));

        Assert.Equal(error, viewModel.ProfileError);
        Assert.Equal([nameof(EqualizerViewModel.ProfileError)], changes);
        Assert.Equal("Neutral", viewModel.Output.ProfileName);
        Assert.Equal(2, viewModel.Output.Bands[0].GainDb);
    }

    [Fact]
    public void Rename_keeps_selection_and_unsaved_changes()
    {
        _profiles.Save(EqTarget.Output, new("Alt", 0, [1]));
        Store(new AppSettings { OutputEq = new(true, "Alt") });
        var viewModel = Create();
        viewModel.Output.Bands[0].GainDb = 2;

        Assert.True(viewModel.Rename(EqTarget.Output, " Neu "));
        _time.Advance(150);

        Assert.Equal("Neu", viewModel.Output.ProfileName);
        Assert.Equal(["Neutral", "Bass", "Shooter", "Neu"], viewModel.Output.ProfileNames);
        Assert.Equal(2, viewModel.Output.Bands[0].GainDb);
        Assert.Equal(1, _profiles.Get(EqTarget.Output, "Neu").GainsDb[0]);
        Assert.Equal(new EqSelection(true, "Neu"), Stored().OutputEq);
    }

    [Theory]
    [InlineData("Bass", "Neu", "\"Bass\" is a built-in profile and cannot be changed.")]
    [InlineData("Alt", "bass", "There already is a profile \"bass\".")]
    [InlineData("Alt", "", "A profile name needs 1 to 40 characters.")]
    public void Rename_that_is_not_possible_is_an_error(string selected, string newName, string error)
    {
        _profiles.Save(EqTarget.Output, new("Alt", 0, [1]));
        Store(new AppSettings { OutputEq = new(true, selected) });
        var viewModel = Create();

        Assert.False(viewModel.Rename(EqTarget.Output, newName));

        Assert.Equal(error, viewModel.ProfileError);
        Assert.Equal(selected, viewModel.Output.ProfileName);
    }

    [Fact]
    public void Delete_selects_Neutral()
    {
        _profiles.Save(EqTarget.Output, new("Mein", 0, [1]));
        var viewModel = CreateWithEndpoints(new AppSettings { OutputEq = new(true, "Mein") });

        Assert.True(viewModel.Delete(EqTarget.Output));
        _time.Advance(150);

        Assert.Equal("Neutral", viewModel.Output.ProfileName);
        Assert.Equal(["Neutral", "Bass", "Shooter"], viewModel.Output.ProfileNames);
        Assert.Equal(0, viewModel.Output.Bands[0].GainDb);
        Assert.Equal(new EqSelection(true, "Neutral"), Stored().OutputEq);
        AssertApplied();
    }

    [Fact]
    public void Deleting_a_built_in_profile_is_an_error()
    {
        var viewModel = Create();

        Assert.False(viewModel.Delete(EqTarget.Output));

        Assert.Equal("\"Neutral\" is a built-in profile and cannot be changed.", viewModel.ProfileError);
    }

    [Fact]
    public void Profile_error_goes_away_with_the_next_change()
    {
        var viewModel = Create();

        viewModel.Delete(EqTarget.Output);
        viewModel.Output.Bands[0].GainDb = 1;
        Assert.Null(viewModel.ProfileError);

        viewModel.Delete(EqTarget.Output);
        viewModel.Reset(EqTarget.Output);
        Assert.Null(viewModel.ProfileError);

        viewModel.Delete(EqTarget.Output);
        viewModel.Save(EqTarget.Output, "Mein");
        Assert.Null(viewModel.ProfileError);
    }

    // The profile store only logs IO errors. The changes of the user must not get lost unnoticed.
    [Fact]
    public void Profile_that_could_not_be_written_is_an_error_and_keeps_the_changes()
    {
        Directory.CreateDirectory(_dir.File("profiles.json")); // cannot be read nor replaced
        var viewModel = Create();
        viewModel.Output.Bands[0].GainDb = 1;

        Assert.False(viewModel.Save(EqTarget.Output, "Mein"));

        Assert.NotNull(viewModel.ProfileError);
        Assert.Equal("Neutral", viewModel.Output.ProfileName);
        Assert.Equal(1, viewModel.Output.Bands[0].GainDb);
    }

    [Fact]
    public void Overwriting_or_renaming_that_could_not_be_written_is_an_error()
    {
        _profiles.Save(EqTarget.Output, new("Mein", 0, [1]));
        Store(new AppSettings { OutputEq = new(true, "Mein") });
        var viewModel = Create();
        viewModel.Output.Bands[0].GainDb = 2;

        // Can still be read, but not replaced.
        using var reader = File.Open(_dir.File("profiles.json"), FileMode.Open, FileAccess.Read, FileShare.Read);

        Assert.False(viewModel.Save(EqTarget.Output, "Mein"));
        Assert.NotNull(viewModel.ProfileError);
        Assert.Equal(2, viewModel.Output.Bands[0].GainDb);

        Assert.False(viewModel.Rename(EqTarget.Output, "Neu"));
        Assert.Equal("Mein", viewModel.Output.ProfileName);

        Assert.False(viewModel.Delete(EqTarget.Output));
        Assert.Equal("Mein", viewModel.Output.ProfileName);
        Assert.Equal(2, viewModel.Output.Bands[0].GainDb);
    }

    [Fact]
    public void Endpoints_are_looked_up_and_applied()
    {
        Store(new AppSettings { OutputEq = new(true, "Bass"), MicEq = new(true, "Stimme klar") });
        var viewModel = Create();
        Assert.Equal(ApoStatus.NotInstalled, viewModel.Status);

        viewModel.UseEndpoints(OutputGuid, MicGuid);

        Assert.Equal((OutputGuid, MicGuid), _locator.Asked);
        Assert.Equal(_locator.Status, viewModel.Status);
        AssertApplied(_profiles.Get(EqTarget.Output, "Bass"), _profiles.Get(EqTarget.Mic, "Stimme klar"));
        _time.Advance(150);
        Assert.Equal(OutputGuid, Stored().LastOutputEndpointGuid);
        Assert.Equal(MicGuid, Stored().LastMicEndpointGuid);
    }

    // Equalizer APO works without the app, so it still has to when the dongle is plugged in again.
    [Fact]
    public void Unplugging_and_replugging_leaves_the_file_alone()
    {
        var viewModel = CreateWithEndpoints(
            new AppSettings { OutputEq = new(true, "Bass"), MicEq = new(true, "Stimme klar") });

        viewModel.UseEndpoints(null, null);
        Assert.Equal((null, null), _locator.Asked);
        viewModel.UseEndpoints(OutputGuid, null);
        viewModel.UseEndpoints(OutputGuid, MicGuid);
        Assert.Equal((OutputGuid, MicGuid), _locator.Asked);

        Assert.Equal(0, _applyCount);
        AssertApplied(_profiles.Get(EqTarget.Output, "Bass"), _profiles.Get(EqTarget.Mic, "Stimme klar"));
    }

    [Fact]
    public void Without_endpoints_those_of_the_last_session_are_used()
    {
        Store(new AppSettings
        {
            OutputEq = new(true, "Bass"),
            MicEq = new(true, "Stimme klar"),
            LastOutputEndpointGuid = OutputGuid,
            LastMicEndpointGuid = MicGuid,
        });

        Create().UseEndpoints(null, null);

        Assert.Equal((null, null), _locator.Asked);
        AssertApplied(_profiles.Get(EqTarget.Output, "Bass"), _profiles.Get(EqTarget.Mic, "Stimme klar"));
    }

    [Fact]
    public void Change_while_unplugged_is_applied_to_the_last_endpoints()
    {
        var viewModel = CreateWithEndpoints(
            new AppSettings { OutputEq = new(true, "Neutral"), MicEq = new(true, "Stimme klar") });
        viewModel.UseEndpoints(null, null);

        viewModel.Output.Bands[0].GainDb = 6;
        _time.Advance(150);

        AssertApplied(new("", 0, [6]), _profiles.Get(EqTarget.Mic, "Stimme klar"));
    }

    // Windows gives the dongle new endpoints when it is plugged into another port.
    [Fact]
    public void New_endpoint_replaces_the_last_one_and_is_persisted()
    {
        var viewModel = CreateWithEndpoints(
            new AppSettings { OutputEq = new(true, "Bass"), MicEq = new(true, "Stimme klar") });
        viewModel.UseEndpoints(null, null);

        viewModel.UseEndpoints(OtherGuid, MicGuid);
        _time.Advance(150);

        Assert.Equal(1, _applyCount);
        AssertApplied(
            _profiles.Get(EqTarget.Output, "Bass"), _profiles.Get(EqTarget.Mic, "Stimme klar"), OtherGuid);
        Assert.Equal(OtherGuid, Stored().LastOutputEndpointGuid);
        Assert.Equal(MicGuid, Stored().LastMicEndpointGuid);
    }

    [Fact]
    public void Side_whose_endpoint_has_never_been_there_is_left_out()
    {
        Store(new AppSettings { OutputEq = new(true, "Bass"), MicEq = new(true, "Stimme klar") });

        Create().UseEndpoints(OutputGuid, null);

        AssertApplied(output: _profiles.Get(EqTarget.Output, "Bass"));
    }

    [Fact]
    public void Endpoint_change_makes_up_for_what_could_not_be_applied_before()
    {
        Store(new AppSettings { OutputEq = new(true, "Bass") });
        var status = _locator.Status;
        _locator.Status = ApoStatus.NotInstalled;
        var viewModel = Create();
        viewModel.UseEndpoints(OutputGuid, MicGuid);

        _locator.Status = status; // installed in the meantime
        viewModel.UseEndpoints(null, null);
        AssertApplied(output: _profiles.Get(EqTarget.Output, "Bass"));

        Directory.Delete(_apoDir.Path, recursive: true);
        viewModel.Output.ProfileName = "Shooter";
        _time.Advance(150);
        Assert.NotNull(viewModel.ApplyError);

        Directory.CreateDirectory(_apoDir.Path);
        viewModel.UseEndpoints(OutputGuid, MicGuid);
        AssertApplied(output: _profiles.Get(EqTarget.Output, "Shooter"));
    }

    // Equalizer APO loads its files again whenever one is written, which may be audible.
    [Fact]
    public void Refresh_applies_only_when_something_is_different()
    {
        var viewModel = CreateWithEndpoints(new AppSettings { OutputEq = new(true, "Bass") });

        viewModel.Refresh();
        Assert.Equal((OutputGuid, MicGuid), _locator.Asked);
        Assert.Equal(0, _applyCount);

        _locator.Status = _locator.Status with { MicEnabled = false };
        viewModel.Refresh();
        Assert.Equal(_locator.Status, viewModel.Status);
        Assert.Equal(1, _applyCount);
    }

    [Fact]
    public void Refresh_tries_again_after_an_error()
    {
        var viewModel = CreateWithEndpoints(new AppSettings { OutputEq = new(true, "Bass") });
        Directory.Delete(_apoDir.Path, recursive: true);

        viewModel.Output.Bands[0].GainDb = 1;
        _time.Advance(150);
        Assert.Equal(_service.LastError, viewModel.ApplyError);
        Assert.NotNull(viewModel.ApplyError);

        Directory.CreateDirectory(_apoDir.Path);
        viewModel.Refresh();

        Assert.Null(viewModel.ApplyError);
        Assert.True(File.Exists(EqFile));
    }

    // The user may edit "config.txt" while the app is running.
    [Fact]
    public void Other_entries_are_shown_after_applying_and_refreshing()
    {
        var config = _apoDir.File("config.txt");
        File.WriteAllText(config, "Preamp: -1 dB\r\n");
        var viewModel = Create();
        var changes = new PropertyChanges(viewModel);
        Assert.False(viewModel.HasOtherEntries);

        viewModel.UseEndpoints(OutputGuid, MicGuid);
        Assert.True(viewModel.HasOtherEntries);
        Assert.Contains(nameof(EqualizerViewModel.HasOtherEntries), changes);

        File.WriteAllText(config, ConfigTxtEditor.IncludeLine);
        viewModel.Refresh();
        Assert.False(viewModel.HasOtherEntries);

        File.WriteAllText(config, ConfigTxtEditor.IncludeLine + "\r\nPreamp: -1 dB\r\n");
        viewModel.Output.Bands[0].GainDb = 1;
        _time.Advance(150);
        Assert.True(viewModel.HasOtherEntries);
    }

    [Fact]
    public void Service_is_used_in_the_background_and_its_result_shown_on_the_ui_thread()
    {
        var viewModel = Create();
        var changes = new PropertyChanges(viewModel);
        _background.IsHolding = true;
        _ui.IsHolding = true;

        viewModel.UseEndpoints(OutputGuid, MicGuid);
        Assert.Equal((null, null), _locator.Asked);

        _background.RunHeld();
        Assert.Equal((OutputGuid, MicGuid), _locator.Asked);
        Assert.Equal(1, _applyCount);
        Assert.Empty(changes);

        _ui.RunHeld();
        Assert.Equal([nameof(EqualizerViewModel.Status)], changes);
    }

    [Fact]
    public void Dispose_applies_what_has_not_been_applied_yet()
    {
        var viewModel = CreateWithEndpoints(new AppSettings { OutputEq = new(true, "Bass") });
        viewModel.Output.Enabled = false;

        viewModel.Dispose();

        AssertApplied();
    }

    private string EqFile => _apoDir.File(EqualizerService.FileName);

    private void Store(AppSettings settings) => new SettingsStore(_dir.Path).Save(settings);

    private AppSettings Stored() => new SettingsStore(_dir.Path).Load();

    private EqualizerViewModel Create()
    {
        var settings = new SettingsViewModel(new SettingsStore(_dir.Path), new FakeAutostart(), _ui, _time);
        return new EqualizerViewModel(_service, _profiles, settings, _ui, _background, _time);
    }

    /// <summary>Counts from 0 again, although the endpoints have been applied once.</summary>
    private EqualizerViewModel CreateWithEndpoints(AppSettings stored)
    {
        Store(stored);
        var viewModel = Create();
        viewModel.UseEndpoints(OutputGuid, MicGuid);
        _applyCount = 0;
        return viewModel;
    }

    private static double[] Gains(EqSideViewModel side) => [.. side.Bands.Select(band => band.GainDb)];

    /// <summary>Checks the file for Equalizer APO. Null stands for a side without effect.</summary>
    private void AssertApplied(EqProfile? output = null, EqProfile? mic = null, string outputGuid = OutputGuid)
    {
        var none = new EqProfile("", 0, []);
        var expected = EqConfigWriter.Build(
            new EqSide(outputGuid, true, output ?? none),
            new EqSide(MicGuid, true, mic ?? none));
        Assert.Equal(expected, File.ReadAllText(EqFile));
    }
}
