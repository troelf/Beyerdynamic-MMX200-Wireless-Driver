using Mmx200Companion.Core.Settings;

namespace Mmx200Companion.Core.Equalizer;

/// <summary>
/// The built-in equalizer profiles and those of the user, which are kept in "profiles.json". Every
/// target has its own profiles. Names are compared ignoring case and surrounding blanks; the names
/// of the built-in profiles are taken on all targets. IO errors are logged and not thrown: the
/// profiles of the user are then missing, or a change is lost. The messages of all other exceptions
/// are meant for the user, so they do not name a parameter.
/// </summary>
/// <param name="dir">The folder of the file; created on the first save.</param>
/// <param name="log">Receives a message for every problem with the file.</param>
public sealed class ProfileStore(string dir, Action<string>? log = null)
{
    private const int MaxNameLength = 40;

    private static readonly StringComparer Names = StringComparer.OrdinalIgnoreCase;

    // The values leave headroom for the whole curve, which reaches higher than its largest band
    // because neighbouring bands overlap.
    private static readonly EqProfile Neutral = new("Neutral", 0, [0, 0, 0, 0, 0, 0, 0, 0, 0, 0]);

    private static readonly EqProfile[] OutputBuiltIns =
    [
        Neutral,
        new("Bass", -5.5, [4, 4, 2.5, 0.5, 0, 0, 0, 0, 0, 0]),
        new("Shooter", -4.5, [-4, -3, -2, -1, 0, 1, 3, 3.5, 1, 0]),
    ];

    private static readonly EqProfile[] MicBuiltIns =
    [
        Neutral,
        new("Stimme klar", -3, [-12, -9, -2, 0, 0, 0, 2, 2.5, 0, 0]),
    ];

    private readonly JsonFile<StoredProfiles> _file = new(dir, "profiles.json", log);

    /// <summary>The built-in profiles of the target, then those of the user sorted by name.</summary>
    public IReadOnlyList<EqProfile> For(EqTarget target)
    {
        var custom = ReadCustom()?[target] ?? [];
        return [.. BuiltIns(target), .. custom.OrderBy(profile => profile.Name, Names)];
    }

    public bool IsBuiltIn(string name) =>
        OutputBuiltIns.Concat(MicBuiltIns).Any(profile => Names.Equals(profile.Name, name.Trim()));

    /// <summary>The profile of that name, or "Neutral" if there is none.</summary>
    public EqProfile Get(EqTarget target, string name) =>
        For(target).FirstOrDefault(profile => Names.Equals(profile.Name, name.Trim())) ?? Neutral;

    /// <summary>Adds a profile of the user, or overwrites the one with exactly this name.</summary>
    /// <exception cref="ArgumentException">
    /// The name is not 1 to 40 characters long, or differs only in case from an existing one.
    /// </exception>
    /// <exception cref="InvalidOperationException">The name belongs to a built-in profile.</exception>
    public void Save(EqTarget target, EqProfile profile)
    {
        var added = profile.Normalized();
        CheckLength(added.Name);
        CheckNotBuiltIn(added.Name);

        if (ReadCustom() is not { } custom)
            return;

        var profiles = custom[target];
        var index = IndexOf(profiles, added.Name);
        if (index < 0)
            profiles.Add(added);
        else if (profiles[index].Name == added.Name)
            profiles[index] = added;
        else
            throw NameTaken(profiles[index].Name);

        Write(custom);
    }

    /// <summary>Renames a profile of the user.</summary>
    /// <exception cref="ArgumentException">
    /// There is no such profile, or the new name is not 1 to 40 characters long or already taken.
    /// </exception>
    /// <exception cref="InvalidOperationException">The profile to rename is a built-in one.</exception>
    public void Rename(EqTarget target, string oldName, string newName)
    {
        CheckNotBuiltIn(oldName);
        var name = newName.Trim();
        CheckLength(name);
        if (IsBuiltIn(name))
            throw NameTaken(name);

        if (ReadCustom() is not { } custom)
            return;

        var profiles = custom[target];
        var index = IndexOf(profiles, oldName);
        if (index < 0)
            throw new ArgumentException($"There is no profile \"{oldName}\".");

        // Another profile of that name; changing the case of the own name is fine.
        var other = IndexOf(profiles, name);
        if (other >= 0 && other != index)
            throw NameTaken(profiles[other].Name);

        profiles[index] = profiles[index] with { Name = name };
        Write(custom);
    }

    /// <summary>Deletes a profile of the user. Unknown names are ignored.</summary>
    /// <exception cref="InvalidOperationException">The profile is a built-in one.</exception>
    public void Delete(EqTarget target, string name)
    {
        CheckNotBuiltIn(name);

        if (ReadCustom() is not { } custom)
            return;

        var index = IndexOf(custom[target], name);
        if (index < 0)
            return;

        custom[target].RemoveAt(index);
        Write(custom);
    }

    private static EqProfile[] BuiltIns(EqTarget target) =>
        target == EqTarget.Output ? OutputBuiltIns : MicBuiltIns;

    private static int IndexOf(List<EqProfile> profiles, string name) =>
        profiles.FindIndex(profile => Names.Equals(profile.Name, name.Trim()));

    private static void CheckLength(string name)
    {
        if (name.Length is 0 or > MaxNameLength)
            throw new ArgumentException($"A profile name needs 1 to {MaxNameLength} characters.");
    }

    private void CheckNotBuiltIn(string name)
    {
        if (IsBuiltIn(name))
            throw new InvalidOperationException($"\"{name.Trim()}\" is a built-in profile and cannot be changed.");
    }

    private static ArgumentException NameTaken(string name) => new($"There already is a profile \"{name}\".");

    // Read anew for every call. Null if the file cannot be read: it must not be overwritten then,
    // or the profiles in it would be lost.
    private Dictionary<EqTarget, List<EqProfile>>? ReadCustom()
    {
        if (_file.Read(out var stored) == LoadResult.Unreadable)
            return null;

        return new()
        {
            [EqTarget.Output] = Usable(stored?.Output),
            [EqTarget.Mic] = Usable(stored?.Mic),
        };
    }

    // The file may have been edited by hand.
    private List<EqProfile> Usable(List<StoredProfile?>? stored)
    {
        List<EqProfile> profiles = [];
        foreach (var entry in stored ?? [])
        {
            var name = entry?.Name?.Trim() ?? "";
            if (name.Length is 0 or > MaxNameLength || IsBuiltIn(name) || IndexOf(profiles, name) >= 0)
                log?.Invoke($"Skipping a profile with an unusable or repeated name: \"{name}\"");
            else
                profiles.Add(new EqProfile(name, entry!.PreampDb, entry.GainsDb ?? []).Normalized());
        }

        return profiles;
    }

    private void Write(Dictionary<EqTarget, List<EqProfile>> custom) =>
        _file.Write(new(Stored(custom[EqTarget.Output]), Stored(custom[EqTarget.Mic])));

    private static List<StoredProfile?> Stored(List<EqProfile> profiles) =>
        [.. profiles.Select(profile => new StoredProfile(profile.Name, profile.PreampDb, [.. profile.GainsDb]))];

    // The content of the file. Everything may be missing in it.
    private sealed record StoredProfiles(List<StoredProfile?>? Output, List<StoredProfile?>? Mic);

    private sealed record StoredProfile(string? Name, double PreampDb, double[]? GainsDb);
}
