using System.Text;

namespace Sxl;

public sealed class SxlCanonicalProfileException(string profile, string message) : ArgumentException(message)
{
    public string Profile { get; } = profile;
}

public static partial class SxlCodec
{
    public const string HistoricalCanonicalProfile = "sxl-core-0.2-canonical-1";
    public const string NativeCanonicalProfile = "sxl-core-0.3-canonical-1";

    /// <summary>Canonical text with explicit profile selection; historical profile remains the default.</summary>
    public static string CanonicalizeValue(SxlValue value, string profile = HistoricalCanonicalProfile,
        SxlParseLimits? limits = null, int maxOutputBytes = 16777216)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile is not (HistoricalCanonicalProfile or NativeCanonicalProfile))
            throw new SxlCanonicalProfileException(profile, "Unsupported canonical profile");
        return WriteValue(value, new SxlWriteOptions(Tables:false, Structural:false, MaxOutputBytes:maxOutputBytes, Limits:limits), profile);
    }

    /// <summary>Canonical UTF-8 bytes without BOM or trailing newline.</summary>
    public static byte[] CanonicalizeValueBytes(SxlValue value, string profile = HistoricalCanonicalProfile,
        SxlParseLimits? limits = null, int maxOutputBytes = 16777216)
        => Encoding.UTF8.GetBytes(CanonicalizeValue(value,profile,limits,maxOutputBytes));
}
