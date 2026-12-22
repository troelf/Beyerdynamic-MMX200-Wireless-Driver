using System.Globalization;
using System.Text;

namespace Mmx200Companion.Core.Equalizer;

/// <summary>The equalizer of one audio path, as it goes into the file.</summary>
/// <param name="EndpointGuid">The audio endpoint in braces; null or blank if there is none.</param>
/// <param name="Enabled">Whether the equalizer of this path is on.</param>
/// <param name="Profile">The profile to apply.</param>
public sealed record EqSide(string? EndpointGuid, bool Enabled, EqProfile Profile);

/// <summary>Builds the text of the Equalizer APO include file.</summary>
public static class EqConfigWriter
{
    private const string Header = "# MMX 200 Companion - generated file, changes will be overwritten";

    /// <summary>
    /// The header line, then one block for the output and one for the microphone. A side that is off,
    /// has no endpoint or changes nothing gets no block. Lines end with CRLF, numbers use the dot.
    /// </summary>
    public static string Build(EqSide output, EqSide mic)
    {
        var text = new StringBuilder(Header + "\r\n");
        AppendBlock(text, output);
        AppendBlock(text, mic);
        return text.ToString();
    }

    private static void AppendBlock(StringBuilder text, EqSide side)
    {
        if (!side.Enabled || string.IsNullOrWhiteSpace(side.EndpointGuid))
            return;

        var profile = side.Profile.Normalized();
        var preamp = Round(profile.PreampDb);
        var filters = EqProfile.BandsHz
            .Zip(profile.GainsDb, (hz, gain) => (Hz: hz, Gain: Round(gain)))
            .Where(filter => filter.Gain != 0)
            .ToList();

        if (preamp == 0 && filters.Count == 0)
            return;

        var invariant = CultureInfo.InvariantCulture;
        text.Append(invariant, $"Device: {side.EndpointGuid}\r\n");
        if (preamp != 0)
            text.Append(invariant, $"Preamp: {preamp:0.##} dB\r\n");

        for (var i = 0; i < filters.Count; i++)
        {
            var (hz, gain) = filters[i];
            text.Append(invariant, $"Filter {i + 1}: ON PK Fc {hz} Hz Gain {gain:0.##} dB Q 1.41\r\n");
        }
    }

    // Rounded before the test for zero, so that no line says "0 dB" or "-0 dB".
    private static double Round(double db) => Math.Round(db, 2);
}
