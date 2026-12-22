namespace Mmx200Companion.Core.Audio;

/// <summary>Reads the ids that Windows gives to audio endpoints.</summary>
public static class EndpointId
{
    /// <summary>
    /// Finds the GUID in an id such as
    /// <c>{0.0.0.00000000}.{03974355-2716-4cb8-9290-1a61678792d3}</c>. The result keeps the braces
    /// and is lower-case. Returns false, with an empty result, for an id without one.
    /// </summary>
    public static bool TryGetGuid(string id, out string guid)
    {
        guid = "";

        var start = id.LastIndexOf('{');
        if (start < 0 || !Guid.TryParseExact(id.AsSpan(start), "B", out var parsed))
            return false;

        guid = parsed.ToString("B");
        return true;
    }
}
