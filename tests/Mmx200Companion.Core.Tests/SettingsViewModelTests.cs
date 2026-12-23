using Mmx200Companion.Core.Settings;
using Mmx200Companion.Core.Tests.Fakes;
using Mmx200Companion.Core.ViewModels;

namespace Mmx200Companion.Core.Tests;

public sealed class SettingsViewModelTests : IDisposable
{
    private readonly TempDir _dir = new();
    private readonly FakeAutostart _autostart = new();
    private readonly FakeQueue _ui = new();
    private readonly FakeTime _time = new();

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Shows_the_stored_settings()
    {
        Store(new AppSettings
        {
            StartWithWindows = false,
            VolumeGuardEnabled = true,
            VolumeGuardPercent = 35,
            TrustLinkReport = true,
        });

        var viewModel = Create();

        Assert.False(viewModel.StartWithWindows);
        Assert.True(viewModel.VolumeGuardEnabled);
        Assert.Equal(35, viewModel.VolumeGuardPercent);
        Assert.True(viewModel.TrustLinkReport);
    }

    [Fact]
    public void Autostart_setting_writes_IAutostart()
    {
        Store(new AppSettings { StartWithWindows = false });
        var viewModel = Create();

        viewModel.StartWithWindows = true;
        Assert.True(_autostart.Enabled);

        viewModel.StartWithWindows = false;
        Assert.False(_autostart.Enabled);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Apply_autostart_brings_Windows_in_line_with_the_setting(bool enabled)
    {
        Store(new AppSettings { StartWithWindows = enabled });
        _autostart.Enabled = !enabled;

        Create().ApplyAutostart();

        Assert.Equal(enabled, _autostart.Enabled);
    }

    [Fact]
    public void Apply_autostart_writes_nothing_when_it_is_right_already()
    {
        _autostart.Enabled = true;

        Create().ApplyAutostart();

        Assert.Equal(1, _autostart.WriteCount); // only the one of this test
    }

    // An automated check that finds a damaged file must not make the next normal start switch the
    // autostart of the user off.
    [Fact]
    public void Unmanaged_autostart_says_nothing_about_corrupt_settings()
    {
        _dir.Write("settings.json", "{ \"Start");
        var viewModel = Create(new FakeAutostart { IsManaged = false });
        Assert.True(viewModel.StartWithWindows);

        viewModel.VolumeGuardPercent = 40;
        viewModel.Dispose();

        Assert.Equal(new AppSettings { VolumeGuardPercent = 40 }, new SettingsStore(_dir.Path).Load());
    }

    [Fact]
    public void Unmanaged_autostart_says_nothing_about_unreadable_settings()
    {
        Store(new AppSettings { StartWithWindows = false });
        SettingsViewModel viewModel;
        using (File.Open(SettingsFile, FileMode.Open, FileAccess.Read, FileShare.None))
            viewModel = Create(new FakeAutostart { IsManaged = false });

        Assert.True(viewModel.StartWithWindows);
        viewModel.Dispose();
        Assert.False(new SettingsStore(_dir.Path).Load().StartWithWindows);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Unmanaged_autostart_is_never_written_and_the_stored_setting_stays(bool enabled)
    {
        Store(new AppSettings { StartWithWindows = enabled });
        var autostart = new FakeAutostart { IsManaged = false };
        var viewModel = Create(autostart);

        viewModel.ApplyAutostart();
        viewModel.Dispose();
        Assert.Equal(enabled, new SettingsStore(_dir.Path).Load().StartWithWindows);

        viewModel.StartWithWindows = !enabled;
        Assert.Equal(0, autostart.WriteCount);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Corrupt_settings_take_over_what_windows_does(bool enabled)
    {
        _autostart.Enabled = enabled;
        _dir.Write("settings.json", "{ \"Start");

        Assert.Equal(enabled, Create().StartWithWindows);
    }

    [Fact]
    public void Every_change_is_reported_and_saved()
    {
        var viewModel = Create();
        var changes = new PropertyChanges(viewModel);

        viewModel.StartWithWindows = false;
        viewModel.VolumeGuardEnabled = true;
        viewModel.VolumeGuardPercent = 35;
        viewModel.TrustLinkReport = true;
        _time.Advance(150);

        Assert.Equal(
            [
                nameof(SettingsViewModel.StartWithWindows),
                nameof(SettingsViewModel.VolumeGuardEnabled),
                nameof(SettingsViewModel.VolumeGuardPercent),
                nameof(SettingsViewModel.TrustLinkReport),
            ],
            changes);
        var expected = new AppSettings
        {
            StartWithWindows = false,
            VolumeGuardEnabled = true,
            VolumeGuardPercent = 35,
            TrustLinkReport = true,
        };
        Assert.Equal(expected, new SettingsStore(_dir.Path).Load());
    }

    [Fact]
    public void Setting_the_same_value_changes_and_saves_nothing()
    {
        var viewModel = Create();
        var changes = new PropertyChanges(viewModel);

        viewModel.StartWithWindows = true;
        viewModel.VolumeGuardPercent = 50;
        _time.Advance(150);

        Assert.Empty(changes);
        Assert.False(Directory.Exists(_dir.Path));
    }

    [Theory]
    [InlineData(1, 5)]
    [InlineData(400, 100)]
    public void Guard_percent_stays_in_its_range(int percent, int expected)
    {
        var viewModel = Create();

        viewModel.VolumeGuardPercent = percent;

        Assert.Equal(expected, viewModel.VolumeGuardPercent);
    }

    // A slider changes its value many times per second.
    [Fact]
    public void Changes_are_saved_once_they_have_ended_and_on_the_ui_thread()
    {
        var viewModel = Create();
        _ui.IsHolding = true;

        viewModel.VolumeGuardPercent = 40;
        _time.Advance(149);
        viewModel.VolumeGuardPercent = 41;
        _time.Advance(149);
        Assert.Equal(0, _ui.HeldCount);

        _time.Advance(1);
        Assert.False(File.Exists(SettingsFile));

        _ui.RunHeld();
        Assert.Equal(41, new SettingsStore(_dir.Path).Load().VolumeGuardPercent);
    }

    [Fact]
    public void Dispose_saves_what_has_not_been_saved_yet()
    {
        var viewModel = Create();
        viewModel.VolumeGuardPercent = 40;

        viewModel.Dispose();

        Assert.Equal(40, new SettingsStore(_dir.Path).Load().VolumeGuardPercent);

        File.Delete(SettingsFile);
        _time.Advance(1000);
        viewModel.Dispose();
        Assert.False(File.Exists(SettingsFile));
    }

    private string SettingsFile => _dir.File("settings.json");

    private void Store(AppSettings settings) => new SettingsStore(_dir.Path).Save(settings);

    private SettingsViewModel Create(IAutostart? autostart = null) =>
        new(new SettingsStore(_dir.Path), autostart ?? _autostart, _ui, _time);
}
