using System.Numerics;
using Mmx200Companion.Core.Equalizer;

namespace Mmx200Companion.Core.Tests;

public sealed class ProfileStoreTests : IDisposable
{
    private const string FileName = "profiles.json";

    private static readonly double[] Flat = new double[10];

    private readonly TempDir _dir = new();
    private readonly List<string> _log = [];

    public void Dispose() => _dir.Dispose();

    [Fact]
    public void Has_builtin_profiles_per_target()
    {
        var store = Store();

        Assert.Equal(["Neutral", "Bass", "Shooter"], Names(store, EqTarget.Output));
        Assert.Equal(["Neutral", "Stimme klar"], Names(store, EqTarget.Mic));
        Assert.All(["Neutral", "Bass", "Shooter", "Stimme klar"], name => Assert.True(store.IsBuiltIn(name)));
        Assert.True(store.IsBuiltIn("stimme KLAR"));
        Assert.False(store.IsBuiltIn("Mein"));
        Assert.False(Directory.Exists(_dir.Path)); // reading creates nothing
    }

    [Theory]
    [InlineData(EqTarget.Output)]
    [InlineData(EqTarget.Mic)]
    public void Neutral_is_all_zero(EqTarget target)
    {
        var neutral = Store().Get(target, "Neutral");

        Assert.Equal("Neutral", neutral.Name);
        Assert.Equal(0, neutral.PreampDb);
        Assert.Equal(Flat, neutral.GainsDb);
    }

    [Theory]
    [InlineData(EqTarget.Output, "Bass")]
    [InlineData(EqTarget.Output, "Shooter")]
    [InlineData(EqTarget.Mic, "Stimme klar")]
    public void Builtin_profiles_change_the_sound_but_cannot_clip(EqTarget target, string name)
    {
        var profile = Store().Get(target, name);

        Assert.Equal(10, profile.GainsDb.Count);
        Assert.Contains(profile.GainsDb, gain => gain != 0);
        AssertSame(profile.Normalized(), profile); // all values within the limits
        Assert.True(profile.PreampDb <= -profile.GainsDb.Max());
        // Neighbouring bands overlap, so the curve as a whole reaches higher than its largest band.
        Assert.True(profile.PreampDb + PeakDb(profile) <= 0);
    }

    [Fact]
    public void Builtin_profiles_shape_the_intended_ranges()
    {
        var store = Store();

        var bass = store.Get(EqTarget.Output, "Bass").GainsDb;
        Assert.True(bass[0] >= 3 && bass[1] >= 3); // lows up
        Assert.All(bass.Skip(4), gain => Assert.Equal(0, gain));

        var shooter = store.Get(EqTarget.Output, "Shooter").GainsDb;
        Assert.True(shooter[0] < 0 && shooter[1] < 0); // deep bass down
        Assert.True(shooter[6] >= 3 && shooter[7] >= 3); // footsteps at 2 and 4 kHz up

        var voice = store.Get(EqTarget.Mic, "Stimme klar").GainsDb;
        Assert.True(voice[0] <= -6 && voice[1] <= -6); // rumble down
        Assert.True(voice[6] > 0 && voice[7] > 0); // presence up
    }

    [Fact]
    public void Save_and_reload_custom_profile()
    {
        Store().Save(EqTarget.Output, new EqProfile("  Mein Profil ", -3, [20, -20, 2.5]));

        var profile = Store().Get(EqTarget.Output, "Mein Profil");

        AssertSame(new EqProfile("Mein Profil", -3, [12, -12, 2.5, 0, 0, 0, 0, 0, 0, 0]), profile);
        Assert.False(Store().IsBuiltIn("Mein Profil"));
        Assert.Empty(_log);
    }

    [Fact]
    public void Save_normalizes_before_storing()
    {
        // JSON has no notation for these, so they must not reach the file.
        Store().Save(EqTarget.Output, new EqProfile("Mein", double.NaN, [double.PositiveInfinity, 2]));

        AssertSame(new EqProfile("Mein", 0, [0, 2, 0, 0, 0, 0, 0, 0, 0, 0]), Store().Get(EqTarget.Output, "Mein"));
    }

    [Fact]
    public void Saving_the_same_name_overwrites_the_profile()
    {
        var store = Store();
        store.Save(EqTarget.Mic, new EqProfile("Mein", -1, [1]));
        store.Save(EqTarget.Mic, new EqProfile("Mein", -2, [2]));

        Assert.Equal(["Neutral", "Stimme klar", "Mein"], Names(store, EqTarget.Mic));
        Assert.Equal(-2, store.Get(EqTarget.Mic, "Mein").PreampDb);
        Assert.Equal(_dir.File(FileName), Assert.Single(Directory.GetFiles(_dir.Path))); // no temp file
    }

    [Fact]
    public void Custom_profiles_follow_the_builtins_sorted_by_name()
    {
        var store = Store();
        foreach (var name in new[] { "zulu", "Alpha", "mike", "Bravo" })
            store.Save(EqTarget.Output, Profile(name));

        Assert.Equal(["Neutral", "Bass", "Shooter", "Alpha", "Bravo", "mike", "zulu"], Names(store, EqTarget.Output));
    }

    [Fact]
    public void Targets_keep_their_own_profiles()
    {
        var store = Store();
        store.Save(EqTarget.Output, new EqProfile("Mein", -1, [1]));
        store.Save(EqTarget.Mic, new EqProfile("mein", -2, [2])); // unique per target only

        Assert.Equal(-1, store.Get(EqTarget.Output, "Mein").PreampDb);
        Assert.Equal(-2, store.Get(EqTarget.Mic, "Mein").PreampDb);

        store.Delete(EqTarget.Mic, "Mein");

        Assert.Equal(["Neutral", "Stimme klar"], Names(store, EqTarget.Mic));
        Assert.Contains("Mein", Names(store, EqTarget.Output));
    }

    [Theory]
    [InlineData(EqTarget.Output, "Neutral")]
    [InlineData(EqTarget.Output, "Bass")]
    [InlineData(EqTarget.Output, " shooter ")]
    [InlineData(EqTarget.Mic, "STIMME KLAR")]
    [InlineData(EqTarget.Mic, "Bass")] // built-in names are taken on both targets, as IsBuiltIn has none
    public void Builtin_cannot_be_deleted_renamed_or_overwritten(EqTarget target, string name)
    {
        var store = Store();
        var before = Names(store, target);

        Assert.Throws<InvalidOperationException>(() => store.Save(target, new EqProfile(name, 3, [3])));
        Assert.Throws<InvalidOperationException>(() => store.Rename(target, name, "Anders"));
        Assert.Throws<InvalidOperationException>(() => store.Delete(target, name));

        Assert.Equal(before, Names(store, target));
        Assert.Equal(0, store.Get(target, "Neutral").PreampDb);
        Assert.False(Directory.Exists(_dir.Path));
    }

    [Fact]
    public void Duplicate_name_differs_only_in_case_is_rejected()
    {
        var store = Store();
        store.Save(EqTarget.Output, new EqProfile("Mein", -1, [1]));
        store.Save(EqTarget.Output, Profile("Anders"));

        Assert.Throws<ArgumentException>(() => store.Save(EqTarget.Output, new EqProfile("MEIN", -2, [2])));
        Assert.Throws<ArgumentException>(() => store.Rename(EqTarget.Output, "Anders", "mEIN"));
        Assert.Throws<ArgumentException>(() => store.Rename(EqTarget.Output, "Anders", "bass"));

        Assert.Equal(["Neutral", "Bass", "Shooter", "Anders", "Mein"], Names(store, EqTarget.Output));
        Assert.Equal(-1, store.Get(EqTarget.Output, "Mein").PreampDb);
    }

    [Fact]
    public void Rename_keeps_the_values()
    {
        Store().Save(EqTarget.Output, new EqProfile("Alt", -4, [4]));

        Store().Rename(EqTarget.Output, "alt", "  Neu ");

        Assert.Equal(["Neutral", "Bass", "Shooter", "Neu"], Names(Store(), EqTarget.Output));
        AssertSame(new EqProfile("Neu", -4, [4, 0, 0, 0, 0, 0, 0, 0, 0, 0]), Store().Get(EqTarget.Output, "Neu"));
    }

    [Fact]
    public void Rename_may_change_only_the_case()
    {
        var store = Store();
        store.Save(EqTarget.Mic, Profile("mein"));

        store.Rename(EqTarget.Mic, "mein", "Mein");

        Assert.Equal(["Neutral", "Stimme klar", "Mein"], Names(store, EqTarget.Mic));
    }

    [Fact]
    public void Rename_of_an_unknown_profile_is_rejected()
    {
        var store = Store();

        Assert.Throws<ArgumentException>(() => store.Rename(EqTarget.Output, "Fehlt", "Neu"));
        Assert.Equal(["Neutral", "Bass", "Shooter"], Names(store, EqTarget.Output));
    }

    [Fact]
    public void Delete_removes_the_custom_profile()
    {
        Store().Save(EqTarget.Output, Profile("Mein"));
        Store().Save(EqTarget.Output, Profile("Anders"));

        Store().Delete(EqTarget.Output, "MEIN");
        Store().Delete(EqTarget.Output, "Fehlt"); // nothing to do

        Assert.Equal(["Neutral", "Bass", "Shooter", "Anders"], Names(Store(), EqTarget.Output));
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("12345678901234567890123456789012345678901")] // 41 characters
    public void Invalid_names_rejected(string name)
    {
        var store = Store();
        store.Save(EqTarget.Output, Profile("Mein"));

        Assert.Throws<ArgumentException>(() => store.Save(EqTarget.Output, Profile(name)));
        Assert.Throws<ArgumentException>(() => store.Rename(EqTarget.Output, "Mein", name));

        Assert.Equal(["Neutral", "Bass", "Shooter", "Mein"], Names(store, EqTarget.Output));
    }

    [Theory]
    [InlineData("x")]
    [InlineData("  1234567890123456789012345678901234567890  ")] // 40 characters after trimming
    public void Names_of_1_to_40_characters_are_accepted(string name)
    {
        var store = Store();

        store.Save(EqTarget.Output, Profile(name));

        Assert.Equal(name.Trim(), Names(store, EqTarget.Output)[^1]);
    }

    [Fact]
    public void Unknown_profile_name_falls_back_to_Neutral()
    {
        var store = Store();
        store.Save(EqTarget.Mic, Profile("Mein"));

        Assert.Equal("Neutral", store.Get(EqTarget.Output, "Mein").Name); // a profile of the other target
        Assert.Equal("Neutral", store.Get(EqTarget.Output, "Stimme klar").Name);
        Assert.Equal("Neutral", store.Get(EqTarget.Mic, "").Name);
    }

    [Fact]
    public void Get_ignores_case_and_surrounding_blanks()
    {
        var store = Store();
        store.Save(EqTarget.Output, Profile("Mein"));

        Assert.Equal("Mein", store.Get(EqTarget.Output, " mEIN ").Name);
        Assert.Equal("Bass", store.Get(EqTarget.Output, "bass").Name);
    }

    [Theory]
    [InlineData("{ \"Output\": [ { \"Na")]
    [InlineData("")]
    [InlineData("null")]
    [InlineData("[]")]
    public void Corrupt_profiles_file_keeps_builtins_and_bad_copy(string content)
    {
        _dir.Write(FileName, content);
        var store = Store();

        Assert.Equal(["Neutral", "Bass", "Shooter"], Names(store, EqTarget.Output));
        Assert.Equal(["Neutral", "Stimme klar"], Names(store, EqTarget.Mic));
        Assert.Equal(content, File.ReadAllText(_dir.File(FileName + ".bad")));
        Assert.NotEmpty(_log);

        store.Save(EqTarget.Output, Profile("Mein"));

        Assert.Contains("Mein", Names(Store(), EqTarget.Output));
        Assert.Equal(content, File.ReadAllText(_dir.File(FileName + ".bad")));
    }

    [Fact]
    public void Unusable_entries_of_an_edited_file_are_left_out()
    {
        _dir.Write(FileName, """
            {
              "Output": [
                null,
                { "PreampDb": 1 },
                { "Name": "   " },
                { "Name": "12345678901234567890123456789012345678901" },
                { "Name": "bass", "PreampDb": 12 },
                { "Name": " Mein ", "PreampDb": -99, "GainsDb": [ 99, 1e400 ], "Extra": true },
                { "Name": "MEIN", "PreampDb": -1 },
                { "Name": "Leer" }
              ],
              "Mic": null
            }
            """);
        var store = Store();

        Assert.Equal(["Neutral", "Bass", "Shooter", "Leer", "Mein"], Names(store, EqTarget.Output));
        Assert.Equal(["Neutral", "Stimme klar"], Names(store, EqTarget.Mic));
        Assert.True(store.Get(EqTarget.Output, "Bass").PreampDb < 0); // still the built-in one
        AssertSame(new EqProfile("Mein", -24, [12, 0, 0, 0, 0, 0, 0, 0, 0, 0]), store.Get(EqTarget.Output, "Mein"));
        AssertSame(new EqProfile("Leer", 0, Flat), store.Get(EqTarget.Output, "Leer"));
        Assert.False(File.Exists(_dir.File(FileName + ".bad")));
        Assert.NotEmpty(_log);
    }

    [Fact]
    public void Unreadable_file_is_not_overwritten()
    {
        Store().Save(EqTarget.Output, Profile("Mein"));
        var content = File.ReadAllText(_dir.File(FileName));
        var store = Store();

        // Readers are locked out, but replacing the file stays possible: the store must not do it.
        using (File.Open(_dir.File(FileName), FileMode.Open, FileAccess.ReadWrite, FileShare.Delete))
        {
            Assert.Equal(["Neutral", "Bass", "Shooter"], Names(store, EqTarget.Output));

            store.Save(EqTarget.Output, Profile("Neu"));
            store.Rename(EqTarget.Output, "Mein", "Anders");
            store.Delete(EqTarget.Output, "Mein");
        }

        Assert.Equal(content, File.ReadAllText(_dir.File(FileName)));
        Assert.NotEmpty(_log);
        Assert.False(File.Exists(_dir.File(FileName + ".bad")));
        Assert.Contains("Mein", Names(store, EqTarget.Output)); // readable again
    }

    [Fact]
    public void Failed_save_is_reported_and_does_not_throw()
    {
        // A file where the directory should be: nothing can be created in it.
        File.WriteAllText(_dir.Path, "");

        Store().Save(EqTarget.Output, Profile("Mein"));

        Assert.NotEmpty(_log);
    }

    [Fact]
    public void Normalized_clamps_and_pads()
    {
        var gains = new double[] { 20, -20, 1 };

        var profile = new EqProfile(" Mein ", 30, gains).Normalized();

        Assert.Equal("Mein", profile.Name);
        Assert.Equal(12, profile.PreampDb);
        Assert.Equal([12, -12, 1, 0, 0, 0, 0, 0, 0, 0], profile.GainsDb);
        Assert.Equal([20, -20, 1], gains); // the original is left alone
        Assert.Equal(-24, new EqProfile("x", -30, []).Normalized().PreampDb);
    }

    [Fact]
    public void Normalized_cuts_surplus_values_and_zeroes_what_is_not_a_number()
    {
        double[] gains = [double.NaN, double.PositiveInfinity, double.NegativeInfinity, 1, 2, 3, 4, 5, 6, 7, 8, 9];

        var profile = new EqProfile("x", double.NaN, gains).Normalized();

        Assert.Equal(0, profile.PreampDb);
        Assert.Equal([0, 0, 0, 1, 2, 3, 4, 5, 6, 7], profile.GainsDb);
        Assert.Equal(0, new EqProfile("x", double.NegativeInfinity, gains).Normalized().PreampDb);
    }

    [Fact]
    public void Bands_are_the_ten_octaves()
    {
        Assert.Equal([31, 62, 125, 250, 500, 1000, 2000, 4000, 8000, 16000], EqProfile.BandsHz);
    }

    private ProfileStore Store() => new(_dir.Path, _log.Add);

    private static string[] Names(ProfileStore store, EqTarget target) => [.. store.For(target).Select(p => p.Name)];

    private static EqProfile Profile(string name) => new(name, 0, []);

    // Record equality compares the gain lists by reference.
    private static void AssertSame(EqProfile expected, EqProfile actual)
    {
        Assert.Equal(expected.Name, actual.Name);
        Assert.Equal(expected.PreampDb, actual.PreampDb);
        Assert.Equal(expected.GainsDb, actual.GainsDb);
    }

    // The highest point of the curve: peaking filters with Q 1.41 (audio EQ cookbook) in series.
    private static double PeakDb(EqProfile profile)
    {
        const double sampleRate = 48000, q = 1.41;
        var peak = 0.0;
        for (var frequency = 10.0; frequency < 22000; frequency *= 1.005)
        {
            var z = Complex.FromPolarCoordinates(1, -2 * Math.PI * frequency / sampleRate);
            var total = 0.0;
            foreach (var (center, gain) in EqProfile.BandsHz.Zip(profile.GainsDb))
            {
                var a = Math.Pow(10, gain / 40);
                var w = 2 * Math.PI * center / sampleRate;
                var alpha = Math.Sin(w) / (2 * q);
                var middle = -2 * Math.Cos(w) * z;
                var response = (1 + alpha * a + middle + (1 - alpha * a) * z * z)
                    / (1 + alpha / a + middle + (1 - alpha / a) * z * z);
                total += 20 * Math.Log10(response.Magnitude);
            }

            peak = Math.Max(peak, total);
        }

        return peak;
    }
}
