using System.Text;

namespace Sxl;

/// <summary>Reports an unsupported canonical profile or a value incompatible with that profile.</summary>
/// <param name="profile">Requested profile.</param>
/// <param name="message">Error description.</param>
public sealed class SxlCanonicalProfileException(string profile, string message) : ArgumentException(message)
{
    /// <summary>Canonical profile associated with the error.</summary>
    public string Profile { get; } = profile;
}

public static partial class SxlCodec
{
    /// <summary>Historical Core 0.2 canonical profile; rejects native values.</summary>
    public const string HistoricalCanonicalProfile = "sxl-core-0.2-canonical-1";
    /// <summary>Core 0.3 canonical profile retaining native identity.</summary>
    public const string NativeCanonicalProfile = "sxl-core-0.3-canonical-1";

    /// <summary>Canonical text with explicit profile selection; historical profile remains the default.</summary>
    public static string Canonicalize(SxlValue value, string profile = HistoricalCanonicalProfile,
        SxlParseLimits? limits = null, int maxOutputBytes = 16777216)
    {
        ArgumentNullException.ThrowIfNull(profile);
        if (profile is not (HistoricalCanonicalProfile or NativeCanonicalProfile))
            throw new SxlCanonicalProfileException(profile, "Unsupported canonical profile");
        return WriteValue(value, new SxlWriteOptions(Tables:false, Structural:false, MaxOutputBytes:maxOutputBytes, Limits:limits), profile);
    }

    /// <summary>Canonical UTF-8 bytes without BOM or trailing newline.</summary>
    public static byte[] CanonicalizeBytes(SxlValue value, string profile = HistoricalCanonicalProfile,
        SxlParseLimits? limits = null, int maxOutputBytes = 16777216)
        => Encoding.UTF8.GetBytes(Canonicalize(value,profile,limits,maxOutputBytes));
}
