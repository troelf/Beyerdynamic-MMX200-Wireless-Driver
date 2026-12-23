using Mmx200Companion.Core.Device;
using Mmx200Companion.Core.Equalizer;
using Mmx200Companion.Core.Settings;
using Mmx200Companion.Core.Tests.Fakes;
using Mmx200Companion.Core.ViewModels;

namespace Mmx200Companion.Core.Tests;

public sealed class MainViewModelTests : IDisposable
{
    private static readonly AppSettings Trusting = new() { TrustLinkReport = true };
    private static readonly AppSettings Guarding = new() { VolumeGuardEnabled = true, VolumeGuardPercent = 50 };

    private readonly TempDir _dir = new();
    private readonly TempDir _apoDir = new();
    private readonly FakeDongleMonitor _monitor = new();
    private readonly FakeAudioEndpoints _endpoints = new();
    private readonly FakeSidetone _sidetone = new();
    private readonly FakeLocator _locator = new();
    private readonly FakeAutostart _autostart = new();
    private readonly FakeQueue _ui = new();
    private readonly FakeQueue _background = new();
    private readonly FakeTime _time = new();
    private readonly FakeVolume _output = new(0.4f);
    private readonly FakeVolume _mic = new(0.8f);

    public MainViewModelTests() => Directory.CreateDirectory(_apoDir.Path);

    public void Dispose()
    {
        _dir.Dispose();
        _apoDir.Dispose();
    }

    // --- Link ---

    [Fact]
    public void Link_follows_tracker()
    {
        var viewModel = Start();
        var changes = new PropertyChanges(viewModel);
        Assert.Equal(LinkState.DongleMissing, viewModel.Link);

        _monitor.Plug();
        Assert.Equal(LinkState.Unknown, viewModel.Link);

        _monitor.Unplug();
        Assert.Equal(LinkState.DongleMissing, viewModel.Link);
        Assert.Equal([nameof(MainViewModel.Link), nameof(MainViewModel.Link)], changes);
    }

    [Fact]
    public void Start_starts_the_monitor_and_notices_a_dongle_that_is_plugged_in_already()
    {
        _monitor.IsPresent = true;

        var viewModel = Create();
        Assert.False(_monitor.IsStarted);
        viewModel.Start();

        Assert.True(_monitor.IsStarted);
        Assert.Equal(LinkState.Unknown, viewModel.Link);
    }

    [Fact]
    public void Trusted_status_report_gives_Connected()
    {
        var viewModel = StartConnectable(Trusting);

        _monitor.ReportLink(connected: true);
        Assert.Equal(LinkState.Connected, viewModel.Link);

        _monitor.ReportLink(connected: false);
        Assert.Equal(LinkState.Disconnected, viewModel.Link);
    }

    [Fact]
    public void Untrusted_status_report_is_only_logged()
    {
        var viewModel = StartConnectable();

        _monitor.ReportLink(connected: true);

        Assert.Equal(LinkState.Unknown, viewModel.Link);
        Assert.Equal([0x55, 0, 0], Assert.Single(viewModel.Diagnostics.Entries).Data);
    }

    [Fact]
    public void Trust_can_be_changed_while_running()
    {
        var viewModel = StartConnectable();

        viewModel.Settings.TrustLinkReport = true;
        Assert.Equal(LinkState.Unknown, viewModel.Link);
        _monitor.ReportLink(connected: true);
        Assert.Equal(LinkState.Connected, viewModel.Link);

        viewModel.Settings.TrustLinkReport = false;
        Assert.Equal(LinkState.Unknown, viewModel.Link);
        _monitor.ReportLink(connected: false);
        Assert.Equal(LinkState.Unknown, viewModel.Link);

        _monitor.Unplug();
        Assert.Equal(LinkState.DongleMissing, viewModel.Link);
    }

    [Fact]
    public void Trust_changed_without_dongle_or_before_the_start_keeps_the_dongle_missing()
    {
        var viewModel = Start();
        viewModel.Settings.TrustLinkReport = true;
        Assert.Equal(LinkState.DongleMissing, viewModel.Link);

        _monitor.IsPresent = true;
        var notStarted = Create();
        notStarted.Settings.TrustLinkReport = !notStarted.Settings.TrustLinkReport;
        Assert.Equal(LinkState.DongleMissing, notStarted.Link);
    }

    // --- Volume ---

    [Fact]
    public void Volumes_are_shown_in_percent()
    {
        _mic.Muted = true;

        var viewModel = StartConnectable();

        Assert.True(viewModel.AudioAvailable);
        Assert.Equal(40, viewModel.OutputVolume);
        Assert.False(viewModel.OutputMuted);
        Assert.Equal(80, viewModel.MicVolume);
        Assert.True(viewModel.MicMuted);
    }

    [Fact]
    public void External_volume_change_updates_property()
    {
        var viewModel = StartConnectable();
        var changes = new PropertyChanges(viewModel);

        _output.ChangeTo(0.68f, muted: true);
        _mic.ChangeTo(0.33f);

        Assert.Equal(68, viewModel.OutputVolume);
        Assert.True(viewModel.OutputMuted);
        Assert.Equal(33, viewModel.MicVolume);
        Assert.Equal(
            [nameof(MainViewModel.OutputVolume), nameof(MainViewModel.OutputMuted), nameof(MainViewModel.MicVolume)],
            changes);
    }

    [Fact]
    public void Setting_volume_writes_endpoint()
    {
        var viewModel = StartConnectable();

        viewModel.OutputVolume = 68;
        viewModel.OutputMuted = true;
        viewModel.MicVolume = 25;
        viewModel.MicMuted = true;

        Assert.Equal(0.68f, _output.Level);
        Assert.True(_output.Muted);
        Assert.Equal(0.25f, _mic.Level);
        Assert.True(_mic.Muted);
    }

    [Theory]
    [InlineData(-5, 0)]
    [InlineData(250, 100)]
    [InlineData(double.NaN, 40)]
    public void Volume_stays_in_its_range(double value, double expected)
    {
        var viewModel = StartConnectable();

        viewModel.OutputVolume = value;

        Assert.Equal(expected, viewModel.OutputVolume);
        Assert.Equal((float)(expected / 100), _output.Level);
    }

    [Fact]
    public void Volume_that_only_differs_by_rounding_is_no_change()
    {
        var viewModel = StartConnectable();
        var changes = new PropertyChanges(viewModel);

        viewModel.OutputVolume = 68.4;
        _output.ChangeTo(0.6837f); // what the device has made of it
        _output.ChangeTo(0.6796f);

        Assert.Equal(68, viewModel.OutputVolume);
        Assert.Equal([nameof(MainViewModel.OutputVolume)], changes);

        viewModel.OutputVolume = 68;
        Assert.Equal(0.6796f, _output.Level); // not written again
    }

    // Otherwise the microphone would be shown as muted while others can hear it.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Mute_that_windows_refuses_is_not_shown(bool muted)
    {
        _output.Muted = muted;
        _mic.Muted = muted;
        var viewModel = StartConnectable();
        _output.IsRefusing = true;
        _mic.IsRefusing = true;
        var changes = new PropertyChanges(viewModel);

        viewModel.OutputMuted = !muted;
        viewModel.MicMuted = !muted;

        Assert.Equal(muted, viewModel.OutputMuted);
        Assert.Equal(muted, viewModel.MicMuted);

        // The buttons have changed already and have to be told to go back.
        Assert.Equal([nameof(MainViewModel.OutputMuted), nameof(MainViewModel.MicMuted)], changes);
    }

    [Fact]
    public void Volume_that_windows_refuses_is_not_shown()
    {
        var viewModel = StartConnectable();
        _output.IsRefusing = true;
        _mic.IsRefusing = true;
        var changes = new PropertyChanges(viewModel);

        viewModel.OutputVolume = 10;
        viewModel.MicVolume = 10;

        Assert.Equal(40, viewModel.OutputVolume);
        Assert.Equal(80, viewModel.MicVolume);
        Assert.Equal([nameof(MainViewModel.OutputVolume), nameof(MainViewModel.MicVolume)], changes);
    }

    [Fact]
    public void After_setting_what_the_endpoint_has_made_of_it_is_shown_at_once()
    {
        var viewModel = StartConnectable();
        _output.MaxLevel = 0.75f;
        _ui.IsHolding = true; // no notification comes through

        viewModel.OutputVolume = 90;
        viewModel.MicMuted = true;

        Assert.Equal(75, viewModel.OutputVolume);
        Assert.True(viewModel.MicMuted);
    }

    [Fact]
    public void Setting_volume_and_mute_reports_each_change_once()
    {
        var viewModel = StartConnectable();
        var changes = new PropertyChanges(viewModel);

        viewModel.OutputVolume = 68;
        viewModel.MicMuted = true;

        Assert.Equal([nameof(MainViewModel.OutputVolume), nameof(MainViewModel.MicMuted)], changes);
    }

    // The audio endpoints replace a control that has failed.
    [Fact]
    public void Control_that_replaces_a_failed_one_shows_and_takes_values_again()
    {
        var viewModel = StartConnectable();
        _mic.IsRefusing = true;
        viewModel.MicMuted = true;
        Assert.False(viewModel.MicMuted);

        var mic = new FakeVolume(0.8f);
        _endpoints.Replace(_output, mic);
        viewModel.MicMuted = true;

        Assert.True(viewModel.AudioAvailable);
        Assert.True(viewModel.MicMuted);
        Assert.True(mic.Muted);
    }

    [Fact]
    public void No_endpoints_means_audio_unavailable_and_setters_noop()
    {
        _monitor.IsPresent = true;
        var viewModel = Start();
        var changes = new PropertyChanges(viewModel);

        viewModel.OutputVolume = 68;
        viewModel.OutputMuted = true;
        viewModel.MicVolume = 68;
        viewModel.MicMuted = true;

        Assert.False(viewModel.AudioAvailable);
        Assert.Equal(0, viewModel.OutputVolume);
        Assert.False(viewModel.OutputMuted);
        Assert.Equal(0, viewModel.MicVolume);
        Assert.False(viewModel.MicMuted);
        Assert.Empty(changes);
    }

    [Fact]
    public void Audio_is_unavailable_while_one_endpoint_is_missing_but_the_other_still_works()
    {
        var viewModel = StartConnectable();

        _endpoints.Replace(_output, null);
        viewModel.OutputVolume = 30;
        viewModel.MicVolume = 30;

        Assert.False(viewModel.AudioAvailable);
        Assert.Equal(0.3f, _output.Level);
        Assert.Equal(0.8f, _mic.Level);
    }

    [Fact]
    public void Replaced_endpoints_are_followed_instead_of_the_old_ones()
    {
        var viewModel = StartConnectable();
        var output = new FakeVolume(0.1f);
        var mic = new FakeVolume(0.2f);

        _endpoints.Replace(null, null);
        Assert.False(viewModel.AudioAvailable);
        _endpoints.Replace(output, mic);

        Assert.True(viewModel.AudioAvailable);
        Assert.Equal(10, viewModel.OutputVolume);
        Assert.Equal(20, viewModel.MicVolume);
        Assert.Null(_output.Subscribers);
        Assert.Null(_mic.Subscribers);

        output.ChangeTo(0.15f);
        viewModel.MicVolume = 25;
        Assert.Equal(15, viewModel.OutputVolume);
        Assert.Equal(0.25f, mic.Level);
        Assert.Equal(0.8f, _mic.Level);
    }

    [Fact]
    public void Endpoint_that_stays_is_not_subscribed_to_twice()
    {
        StartConnectable();

        _endpoints.Replace(_output, new FakeVolume());

        Assert.Single(_output.Subscribers!.GetInvocationList());
    }

    // --- Volume guard ---

    [Fact]
    public void Guard_applies_on_connect_when_enabled()
    {
        var viewModel = StartConnectable(Guarding with { TrustLinkReport = true });
        _output.ChangeTo(0.9f);
        Assert.Equal(90, viewModel.OutputVolume); // not yet connected

        _monitor.ReportLink(connected: true);
        Assert.Equal(50, viewModel.OutputVolume);
        Assert.Equal(0.5f, _output.Level);

        _output.ChangeTo(0.9f);
        _monitor.ReportLink(connected: true);
        Assert.Equal(90, viewModel.OutputVolume); // was connected already

        _monitor.ReportLink(connected: false);
        _monitor.ReportLink(connected: true);
        Assert.Equal(50, viewModel.OutputVolume);
    }

    [Fact]
    public void Guard_applies_on_dongle_plug_when_report_untrusted()
    {
        var viewModel = Start(Guarding);
        _endpoints.Replace(_output, _mic);
        _output.ChangeTo(0.9f);
        Assert.Equal(90, viewModel.OutputVolume);

        _monitor.Plug();

        Assert.Equal(50, viewModel.OutputVolume);
        Assert.Equal(0.8f, _mic.Level);
    }

    // Whether it has just been plugged in is not known then, so the ears come first.
    [Fact]
    public void Guard_applies_at_the_start_to_a_dongle_that_is_plugged_in_already()
    {
        _output.ChangeTo(0.9f);

        StartConnectable(Guarding);

        Assert.Equal(0.5f, _output.Level);
    }

    // The dongle is there before Windows has set up its audio endpoints.
    [Fact]
    public void Guard_applies_to_an_output_that_appears_after_connecting()
    {
        Start(Guarding);
        _monitor.Plug();
        _output.ChangeTo(0.9f);

        _endpoints.Replace(_output, _mic);
        Assert.Equal(0.5f, _output.Level);

        _output.ChangeTo(0.9f);
        _endpoints.Replace(_output, new FakeVolume());
        Assert.Equal(0.9f, _output.Level); // the same output as before
    }

    [Fact]
    public void Guard_does_not_apply_when_disabled_or_when_only_the_trust_changes()
    {
        var viewModel = StartConnectable();
        _output.ChangeTo(0.9f);
        _monitor.Unplug();
        _monitor.Plug();
        Assert.Equal(0.9f, _output.Level);

        viewModel.Settings.VolumeGuardEnabled = true;
        viewModel.Settings.TrustLinkReport = true;
        viewModel.Settings.TrustLinkReport = false;
        Assert.Equal(0.9f, _output.Level);
    }

    // --- Sidetone ---

    [Fact]
    public void Sidetone_can_be_switched_on_and_off()
    {
        var viewModel = StartConnectable();
        var changes = new PropertyChanges(viewModel);

        viewModel.SidetoneEnabled = true;
        Assert.True(_sidetone.Running);
        Assert.True(viewModel.SidetoneEnabled);
        Assert.Contains(nameof(MainViewModel.SidetoneEnabled), changes);

        viewModel.SidetoneEnabled = false;
        Assert.False(_sidetone.Running);
        Assert.False(viewModel.SidetoneEnabled);
    }

    [Fact]
    public void Sidetone_level_is_taken_from_the_settings_and_kept_in_them()
    {
        var viewModel = Create(new AppSettings { SidetoneLevel = 0.25 });
        viewModel.Start();
        Assert.Equal(0.25, viewModel.SidetoneLevel);
        Assert.Equal(0.25f, _sidetone.Level);

        var changes = new PropertyChanges(viewModel);
        viewModel.SidetoneLevel = 0.5;
        viewModel.SidetoneLevel = 0.5;
        Assert.Equal(0.5f, _sidetone.Level);
        Assert.Equal([nameof(MainViewModel.SidetoneLevel)], changes);
        _time.Advance(150);
        Assert.Equal(0.5, Stored().SidetoneLevel);

        viewModel.SidetoneLevel = 7;
        Assert.Equal(1, viewModel.SidetoneLevel);
        Assert.Equal(1f, _sidetone.Level);
    }

    [Fact]
    public void Sidetone_notice_shown_once_and_persisted()
    {
        var viewModel = StartConnectable();
        Assert.False(viewModel.ShowSidetoneNotice);

        viewModel.SidetoneEnabled = true;
        Assert.True(viewModel.ShowSidetoneNotice);

        viewModel.SidetoneEnabled = false;
        Assert.False(viewModel.ShowSidetoneNotice);

        viewModel.SidetoneEnabled = true;
        Assert.False(viewModel.ShowSidetoneNotice);

        _time.Advance(150);
        Assert.True(Stored().SidetoneNoticeShown);

        var next = Create();
        next.Start();
        next.SidetoneEnabled = true;
        Assert.True(next.SidetoneEnabled);
        Assert.False(next.ShowSidetoneNotice);
    }

    [Fact]
    public void Sidetone_that_cannot_start_goes_back_to_off_without_notice()
    {
        _sidetone.CanStart = false;
        var viewModel = StartConnectable();

        viewModel.SidetoneEnabled = true;

        Assert.False(viewModel.SidetoneEnabled);
        Assert.False(viewModel.ShowSidetoneNotice);
        _time.Advance(150);
        Assert.False(Stored().SidetoneNoticeShown);
    }

    [Fact]
    public void Sidetone_cannot_be_switched_on_while_disconnected()
    {
        var viewModel = StartConnectable(Trusting);
        _monitor.ReportLink(connected: false);

        AssertSidetoneIsBlocked(viewModel);

        _monitor.ReportLink(connected: true);
        viewModel.SidetoneEnabled = true;
        Assert.True(viewModel.SidetoneEnabled);
    }

    [Fact]
    public void Sidetone_cannot_be_switched_on_without_dongle()
    {
        var viewModel = Start();
        _endpoints.Replace(_output, _mic);

        AssertSidetoneIsBlocked(viewModel);
    }

    [Fact]
    public void Sidetone_cannot_be_switched_on_without_audio()
    {
        var viewModel = StartConnectable();
        _endpoints.Replace(_output, null);

        AssertSidetoneIsBlocked(viewModel);
    }

    [Fact]
    public void Sidetone_goes_off_when_the_link_is_lost()
    {
        var viewModel = StartConnectable(Trusting);
        viewModel.SidetoneEnabled = true;

        _monitor.ReportLink(connected: false);

        Assert.False(viewModel.SidetoneEnabled);
        Assert.False(_sidetone.Running);
    }

    [Fact]
    public void Sidetone_goes_off_when_an_endpoint_is_lost()
    {
        var viewModel = StartConnectable();
        viewModel.SidetoneEnabled = true;

        _endpoints.Replace(_output, null);

        Assert.False(viewModel.SidetoneEnabled);
        Assert.False(_sidetone.Running);
    }

    [Fact]
    public void Sidetone_goes_off_when_it_fails()
    {
        var viewModel = StartConnectable();
        viewModel.SidetoneEnabled = true;
        var changes = new PropertyChanges(viewModel);

        _sidetone.Fail();

        Assert.False(viewModel.SidetoneEnabled);
        Assert.Contains(nameof(MainViewModel.SidetoneEnabled), changes);
    }

    // Opening the audio devices can take seconds.
    [Fact]
    public void Sidetone_is_switched_in_the_background_and_shown_as_on_meanwhile()
    {
        var viewModel = StartConnectable();
        _background.IsHolding = true;

        viewModel.SidetoneEnabled = true;
        Assert.False(_sidetone.Running);
        Assert.True(viewModel.SidetoneEnabled);
        Assert.False(viewModel.ShowSidetoneNotice);

        _background.RunHeld();
        Assert.True(_sidetone.Running);
        Assert.True(viewModel.SidetoneEnabled);
        Assert.True(viewModel.ShowSidetoneNotice);

        viewModel.SidetoneEnabled = false;
        Assert.True(_sidetone.Running);
        Assert.False(viewModel.SidetoneEnabled);

        _background.RunHeld();
        Assert.False(_sidetone.Running);
    }

    [Fact]
    public void Sidetone_switched_off_while_still_starting_does_not_go_on_again()
    {
        var viewModel = StartConnectable();
        _background.IsHolding = true;
        viewModel.SidetoneEnabled = true;
        viewModel.SidetoneEnabled = false;
        var changes = new PropertyChanges(viewModel);

        _background.RunHeld();

        Assert.False(viewModel.SidetoneEnabled);
        Assert.False(_sidetone.Running);
        Assert.Empty(changes);
        _time.Advance(150);
        Assert.False(Stored().SidetoneNoticeShown); // nobody has seen it
    }

    [Fact]
    public void Link_lost_while_the_sidetone_is_still_starting_switches_it_off()
    {
        var viewModel = StartConnectable();
        _background.IsHolding = true;
        viewModel.SidetoneEnabled = true;

        _monitor.Unplug();
        _background.RunHeld();

        Assert.False(viewModel.SidetoneEnabled);
        Assert.False(_sidetone.Running);
    }

    // --- Equalizer ---

    [Fact]
    public void Eq_unavailable_without_apo()
    {
        var viewModel = StartConnectable();

        Assert.False(viewModel.ApoInstalled);
        Assert.False(viewModel.EqAvailable);
        Assert.False(viewModel.OutputEqAvailable);
        Assert.False(viewModel.MicEqAvailable);
    }

    [Theory]
    [InlineData(true, true, true)]
    [InlineData(true, true, false)]
    [InlineData(true, false, true)]
    [InlineData(true, false, false)]
    [InlineData(false, true, true)]
    public void Eq_is_available_for_the_sides_it_is_set_up_for(bool installed, bool output, bool mic)
    {
        _locator.Status = new(installed, _apoDir.Path, output, mic);

        var viewModel = StartConnectable();

        Assert.Equal(installed, viewModel.ApoInstalled);
        Assert.Equal(installed && output, viewModel.OutputEqAvailable);
        Assert.Equal(installed && mic, viewModel.MicEqAvailable);
        Assert.Equal(installed && (output || mic), viewModel.EqAvailable);
        Assert.Equal((FakeAudioEndpoints.OutputGuid, FakeAudioEndpoints.MicGuid), _locator.Asked);
    }

    [Fact]
    public void Eq_is_looked_for_again_when_endpoints_change_or_on_request()
    {
        var viewModel = Start();
        Assert.Equal((null, null), _locator.Asked);

        _endpoints.Replace(_output, _mic);
        Assert.Equal((FakeAudioEndpoints.OutputGuid, FakeAudioEndpoints.MicGuid), _locator.Asked);
        Assert.False(viewModel.EqAvailable);

        var changes = new PropertyChanges(viewModel);
        InstallApo();
        viewModel.RefreshEqualizer();

        Assert.True(viewModel.EqAvailable);
        Assert.Equal(
            [
                nameof(MainViewModel.ApoInstalled),
                nameof(MainViewModel.OutputEqAvailable),
                nameof(MainViewModel.MicEqAvailable),
                nameof(MainViewModel.EqAvailable),
            ],
            changes);
        Assert.True(File.Exists(EqFile));
    }

    [Fact]
    public void Selecting_profile_applies_and_persists()
    {
        InstallApo();
        var viewModel = StartConnectable(
            new AppSettings { OutputEq = new(true, "Neutral"), MicEq = new(true, "Neutral") });
        var changes = new PropertyChanges(viewModel);

        viewModel.OutputProfile = "Bass";
        viewModel.MicProfile = "Stimme klar";
        _time.Advance(150);

        Assert.Equal("Bass", viewModel.OutputProfile);
        Assert.Equal("Stimme klar", viewModel.MicProfile);
        Assert.Equal([nameof(MainViewModel.OutputProfile), nameof(MainViewModel.MicProfile)], changes);
        Assert.Equal(new EqSelection(true, "Bass"), Stored().OutputEq);
        Assert.Equal(new EqSelection(true, "Stimme klar"), Stored().MicEq);

        var text = File.ReadAllText(EqFile);
        Assert.Contains($"Device: {FakeAudioEndpoints.OutputGuid}\r\nPreamp: -5.5 dB\r\n", text);
        Assert.Contains($"Device: {FakeAudioEndpoints.MicGuid}\r\nPreamp: -3 dB\r\n", text);
    }

    [Fact]
    public void Eq_toggle_off_applies_empty_side()
    {
        InstallApo();
        var viewModel = StartConnectable(
            new AppSettings { OutputEq = new(true, "Bass"), MicEq = new(true, "Stimme klar") });
        Assert.Contains(FakeAudioEndpoints.OutputGuid, File.ReadAllText(EqFile)); // applied by Start()
        var changes = new PropertyChanges(viewModel);

        viewModel.OutputEqEnabled = false;
        _time.Advance(150);

        Assert.DoesNotContain(FakeAudioEndpoints.OutputGuid, File.ReadAllText(EqFile));
        Assert.Contains(FakeAudioEndpoints.MicGuid, File.ReadAllText(EqFile));
        Assert.Equal(new EqSelection(false, "Bass"), Stored().OutputEq);
        Assert.Equal([nameof(MainViewModel.OutputEqEnabled)], changes);

        viewModel.MicEqEnabled = false;
        _time.Advance(150);

        Assert.DoesNotContain("Device:", File.ReadAllText(EqFile));
        Assert.False(viewModel.MicEqEnabled);
    }

    [Fact]
    public void Eq_stays_in_effect_when_unplugged_and_closed_and_started_without_dongle()
    {
        InstallApo();
        var viewModel = StartConnectable(
            new AppSettings { OutputEq = new(true, "Bass"), MicEq = new(true, "Stimme klar") });
        var applied = File.ReadAllText(EqFile);
        Assert.Contains($"Device: {FakeAudioEndpoints.OutputGuid}\r\n", applied);
        Assert.Contains($"Device: {FakeAudioEndpoints.MicGuid}\r\n", applied);

        _endpoints.Replace(null, null);
        _monitor.Unplug();
        Assert.Equal((null, null), _locator.Asked);
        Assert.Equal(applied, File.ReadAllText(EqFile));

        viewModel.Dispose();
        Assert.Equal(applied, File.ReadAllText(EqFile));

        Start();
        Assert.Equal((null, null), _locator.Asked);
        Assert.Equal(applied, File.ReadAllText(EqFile));
    }

    [Fact]
    public void Eq_error_is_shown()
    {
        InstallApo();
        Directory.Delete(_apoDir.Path);

        var viewModel = Create();
        var changes = new PropertyChanges(viewModel);
        viewModel.Start();

        Assert.NotNull(viewModel.EqError);
        Assert.Contains(nameof(MainViewModel.EqError), changes);
    }

    // --- Start, threads and end ---

    [Fact]
    public void First_start_switches_the_autostart_on()
    {
        Start();

        Assert.True(_autostart.Enabled);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Start_applies_the_stored_autostart_setting(bool enabled)
    {
        _autostart.Enabled = !enabled;

        Start(new AppSettings { StartWithWindows = enabled });

        Assert.Equal(enabled, _autostart.Enabled);
    }

    // The user may have switched it off, which nobody knows any more.
    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void Corrupt_settings_leave_the_autostart_as_it_is(bool enabled)
    {
        _autostart.Enabled = enabled;
        _dir.Write(SettingsFile, "{ \"Start");

        var viewModel = StartConnectable();
        Assert.Equal(enabled, viewModel.Settings.StartWithWindows);
        viewModel.Dispose();
        Start(); // with what has been saved since, if anything

        Assert.Equal(enabled, _autostart.Enabled);
        Assert.Equal(1, _autostart.WriteCount); // only the one of this test
    }

    [Fact]
    public void Autostart_can_be_switched_on_after_corrupt_settings()
    {
        _dir.Write(SettingsFile, "{ \"Start");
        var viewModel = Start();

        viewModel.Settings.StartWithWindows = true;

        Assert.True(_autostart.Enabled);
    }

    // It may well be readable the next time, so only what the user does may replace it.
    [Fact]
    public void Unreadable_settings_leave_the_autostart_and_the_file_as_they_are()
    {
        var stored = new AppSettings { StartWithWindows = false, VolumeGuardPercent = 30 };
        var viewModel = StartWithUnreadableSettings(stored);
        _endpoints.Replace(_output, _mic);
        viewModel.Dispose();

        Assert.False(_autostart.Enabled);
        Assert.Equal(0, _autostart.WriteCount);
        Assert.Equal(stored, Stored());
        Assert.False(File.Exists(_dir.File(SettingsFile + ".bad")));
    }

    [Fact]
    public void Change_by_the_user_after_unreadable_settings_is_saved_with_everything_else()
    {
        var viewModel = StartWithUnreadableSettings(new AppSettings { StartWithWindows = false });
        _endpoints.Replace(_output, _mic);

        viewModel.Settings.VolumeGuardPercent = 40;
        _time.Advance(150);

        Assert.Equal(40, Stored().VolumeGuardPercent);
        Assert.False(Stored().StartWithWindows);
        Assert.Equal(FakeAudioEndpoints.OutputGuid, Stored().LastOutputEndpointGuid);
        Assert.True(File.Exists(_dir.File(SettingsFile + ".bad")));

        _endpoints.Replace(null, null);
        _endpoints.OutputGuidNow = "{5c1a3f0e-7b2d-4e6f-8a90-b1c2d3e4f506}";
        _endpoints.Replace(_output, _mic);
        _time.Advance(150);

        Assert.Equal(_endpoints.OutputGuidNow, Stored().LastOutputEndpointGuid);
    }

    [Fact]
    public void Second_start_does_nothing()
    {
        var viewModel = StartConnectable();

        viewModel.Start();

        Assert.Single(_monitor.PresenceSubscribers!.GetInvocationList());
        Assert.Single(_endpoints.Subscribers!.GetInvocationList());
    }

    [Fact]
    public void Events_take_effect_on_the_ui_thread_only()
    {
        var viewModel = StartConnectable(Trusting);
        viewModel.SidetoneEnabled = true;
        var changes = new PropertyChanges(viewModel);
        var newOutput = new FakeVolume(0.1f);
        _ui.IsHolding = true;

        _output.ChangeTo(0.6f);
        _monitor.ReportLink(connected: true);
        _sidetone.Fail();
        _endpoints.Replace(newOutput, null);
        _monitor.Unplug();

        Assert.Empty(changes);
        Assert.Equal(LinkState.Unknown, viewModel.Link);
        Assert.Equal(40, viewModel.OutputVolume);
        Assert.True(viewModel.SidetoneEnabled);
        Assert.True(viewModel.AudioAvailable);
        Assert.Null(newOutput.Subscribers);

        _ui.RunHeld();

        Assert.Equal(LinkState.DongleMissing, viewModel.Link);
        Assert.Equal(10, viewModel.OutputVolume);
        Assert.False(viewModel.SidetoneEnabled);
        Assert.False(viewModel.AudioAvailable);
        Assert.Equal(2, changes.Count(name => name == nameof(MainViewModel.Link)));
    }

    [Fact]
    public void Events_that_are_still_waiting_when_disposed_are_ignored()
    {
        var viewModel = StartConnectable(Trusting);
        viewModel.SidetoneEnabled = true;
        var changes = AllChanges(viewModel);
        _ui.IsHolding = true;
        var (presence, report, endpoints, volume) = Subscribers();
        RaiseAll(presence, report, endpoints, volume);

        viewModel.Dispose();
        _ui.RunHeld();

        Assert.Empty(changes);
        Assert.Equal(LinkState.Unknown, viewModel.Link);
    }

    // The services do not wait for an event that is just being raised.
    [Fact]
    public void Events_that_arrive_after_dispose_are_ignored()
    {
        var viewModel = StartConnectable(Trusting);
        viewModel.SidetoneEnabled = true;
        var changes = AllChanges(viewModel);
        var (presence, report, endpoints, volume) = Subscribers();

        viewModel.Dispose();
        RaiseAll(presence, report, endpoints, volume);

        Assert.Empty(changes);
        Assert.Equal(LinkState.Unknown, viewModel.Link);
        Assert.Null(_output.Subscribers);
    }

    [Fact]
    public void Dispose_unsubscribes_from_everything_and_can_be_repeated()
    {
        var viewModel = StartConnectable();

        viewModel.Dispose();
        viewModel.Dispose();

        Assert.Null(_monitor.PresenceSubscribers);
        Assert.Null(_monitor.ReportSubscribers);
        Assert.Null(_endpoints.Subscribers);
        Assert.Null(_output.Subscribers);
        Assert.Null(_mic.Subscribers);
    }

    [Fact]
    public void Dispose_saves_and_applies_the_last_changes()
    {
        InstallApo();
        var viewModel = StartConnectable(new AppSettings { OutputEq = new(true, "Bass") });
        viewModel.OutputEqEnabled = false;

        viewModel.Dispose();

        Assert.False(Stored().OutputEq.Enabled);
        Assert.DoesNotContain("Device:", File.ReadAllText(EqFile));
    }

    [Fact]
    public void Can_be_disposed_without_start_and_not_be_started_afterwards()
    {
        var viewModel = Create();

        viewModel.Dispose();
        viewModel.Start();

        Assert.False(_monitor.IsStarted);
        Assert.Null(_monitor.PresenceSubscribers);
    }

    private const string SettingsFile = "settings.json";

    private string EqFile => _apoDir.File(EqualizerService.FileName);

    private AppSettings Stored() => new SettingsStore(_dir.Path).Load();

    private void InstallApo() => _locator.Status = new(true, _apoDir.Path, true, true);

    private MainViewModel Create(AppSettings? stored = null)
    {
        if (stored is not null)
            new SettingsStore(_dir.Path).Save(stored);

        return new MainViewModel(
            _monitor, _endpoints, _sidetone, new EqualizerService(_locator), new ProfileStore(_dir.Path),
            new SettingsStore(_dir.Path), _autostart, _ui, _background, _time);
    }

    /// <summary>Without dongle and endpoints, unless the test has added them.</summary>
    private MainViewModel Start(AppSettings? stored = null)
    {
        var viewModel = Create(stored);
        viewModel.Start();
        return viewModel;
    }

    private MainViewModel StartWithUnreadableSettings(AppSettings stored)
    {
        new SettingsStore(_dir.Path).Save(stored);
        MainViewModel viewModel;
        using (File.Open(_dir.File(SettingsFile), FileMode.Open, FileAccess.Read, FileShare.None))
            viewModel = Create();

        viewModel.Start();
        return viewModel;
    }

    /// <summary>With dongle and endpoints.</summary>
    private MainViewModel StartConnectable(AppSettings? stored = null)
    {
        _monitor.IsPresent = true;
        _endpoints.Replace(_output, _mic);
        return Start(stored);
    }

    private void AssertSidetoneIsBlocked(MainViewModel viewModel)
    {
        viewModel.SidetoneEnabled = true;

        Assert.False(viewModel.SidetoneEnabled);
        Assert.False(_sidetone.Running);
    }

    /// <summary>The changes of the view model and of those it contains.</summary>
    private static List<string?> AllChanges(MainViewModel viewModel)
    {
        List<string?> all = [];
        foreach (var part in new ObservableObject[]
            { viewModel, viewModel.Diagnostics, viewModel.Equalizer, viewModel.Equalizer.Output, viewModel.Settings })
            part.PropertyChanged += (_, e) => all.Add(e.PropertyName);
        return all;
    }

    private (Action<bool>, Action<HidReport>, Action, Action) Subscribers() => (
        _monitor.PresenceSubscribers!,
        _monitor.ReportSubscribers!,
        _endpoints.Subscribers!,
        _output.Subscribers!);

    /// <summary>One event of every kind, each of which would change something.</summary>
    private void RaiseAll(Action<bool> presence, Action<HidReport> report, Action endpoints, Action volume)
    {
        InstallApo();
        report(FakeDongleMonitor.LinkReport(connected: true));
        _output.ChangeTo(0.9f);
        volume();
        _sidetone.Fail();
        endpoints();
        presence(false);
    }
}
