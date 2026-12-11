using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;

namespace Sxl;

/// <summary>Immutable native scalar with normalized, lossless Core 0.3 semantics.</summary>
public sealed class SxlNativeScalar : IEquatable<SxlNativeScalar>
{
    /// <summary>Native type tag: date, timestamp, int or decimal.</summary>
    public string Kind { get; }
    /// <summary>Normalized lossless textual payload; timestamps are UTC.</summary>
    public string Payload { get; }
    /// <summary>Exact signed coefficient for integers and decimals; null for temporal values.</summary>
    public BigInteger? Coefficient { get; }
    /// <summary>Number of fractional decimal digits after normalization; zero for other kinds.</summary>
    public int Scale { get; }
    private SxlNativeScalar(string kind, string payload, BigInteger? coefficient = null, int scale = 0)
        => (Kind, Payload, Coefficient, Scale) = (kind, payload, coefficient, scale);

    /// <summary>Default maximum count of exact-number digits before normalization.</summary>
    public const int DefaultMaxExactNumberDigits = 4096;
    private static readonly CultureInfo Invariant = CultureInfo.InvariantCulture;
    /// <summary>Validates and normalizes a native payload. Invalid syntax throws FormatException; excessive digits throw SxlExactNumberLimitException.</summary>
    public static SxlNativeScalar Parse(string kind, string payload, int maxExactNumberDigits = DefaultMaxExactNumberDigits)
    {
        ArgumentNullException.ThrowIfNull(payload);
        if (maxExactNumberDigits < 0) throw new ArgumentOutOfRangeException(nameof(maxExactNumberDigits));
        switch (kind)
        {
            case "int":
            case "decimal":
                if ((long)payload.Length > (long)maxExactNumberDigits + 2 && payload.Count(char.IsAsciiDigit)>maxExactNumberDigits) throw new SxlExactNumberLimitException(maxExactNumberDigits);
                var pattern = kind == "int" ? @"\A-?(0|[1-9][0-9]*)\z" : @"\A-?(0|[1-9][0-9]*)(\.[0-9]+)?\z";
                if (!Regex.IsMatch(payload, pattern, RegexOptions.CultureInvariant | RegexOptions.NonBacktracking)) throw new FormatException("Invalid exact number");
                if (payload.Count(char.IsAsciiDigit) > maxExactNumberDigits) throw new SxlExactNumberLimitException(maxExactNumberDigits);
                var point = payload.IndexOf('.');
                var scale = point < 0 ? 0 : payload.Length - point - 1;
                var digits = payload.Replace(".", "");
                int end = digits.Length;
                while (scale > 0 && digits[end - 1] == '0') { scale--; end--; }
                digits = digits[..end];
                var coefficient = BigInteger.Parse(digits, NumberStyles.AllowLeadingSign, Invariant);
                if (coefficient.IsZero) scale = 0;
                var abs = BigInteger.Abs(coefficient).ToString(Invariant);
                if (scale > 0) { abs = abs.PadLeft(scale + 1, '0'); abs = abs.Insert(abs.Length - scale, "."); }
                return new(kind, (coefficient.Sign < 0 ? "-" : "") + abs, coefficient, scale);
            case "date":
                if (payload.Length != 10 || !Regex.IsMatch(payload, @"\A[0-9]{4}-[0-9]{2}-[0-9]{2}\z") ||
                    !DateOnly.TryParseExact(payload, "yyyy-MM-dd", Invariant, DateTimeStyles.None, out _))
                    throw new FormatException("Invalid Gregorian date");
                return new(kind, payload);
            case "timestamp":
                if (payload.Length is < 20 or > 35) throw new FormatException("Invalid timestamp length");
                var m = Regex.Match(payload, @"\A([0-9]{4}-[0-9]{2}-[0-9]{2}T[0-9]{2}:[0-9]{2}:[0-9]{2})(?:\.([0-9]{1,9}))?(Z|[+-][0-9]{2}:[0-9]{2})\z", RegexOptions.CultureInvariant | RegexOptions.NonBacktracking);
                if (!m.Success || !DateTime.TryParseExact(m.Groups[1].Value, "yyyy-MM-dd'T'HH:mm:ss", Invariant, DateTimeStyles.None, out var local))
                    throw new FormatException("Invalid timestamp");
                var zone = m.Groups[3].Value;
                int minutes = 0;
                if (zone != "Z")
                {
                    int h = int.Parse(zone.AsSpan(1,2), Invariant), min = int.Parse(zone.AsSpan(4,2), Invariant);
                    if (h > 14 || min > 59 || (h == 14 && min != 0) || zone == "-00:00") throw new FormatException("Invalid offset");
                    minutes = (h * 60 + min) * (zone[0] == '-' ? -1 : 1);
                }
                DateTime utc;
                try { utc = local.AddTicks(-minutes * TimeSpan.TicksPerMinute); }
                catch (ArgumentOutOfRangeException e) { throw new FormatException("UTC year outside range", e); }
                var fraction = m.Groups[2].Value.TrimEnd('0');
                return new(kind, utc.ToString("yyyy-MM-dd'T'HH:mm:ss", Invariant) + (fraction.Length == 0 ? "" : "." + fraction) + "Z");
            default: throw new FormatException("Unknown native kind");
        }
    }
    /// <summary>Returns the native scalar in inline SXL syntax.</summary>
    public string ToInline() => "@" + Kind + "(" + (Kind is "date" or "timestamp" ? "\"" + Payload + "\"" : Payload) + ")";
    /// <summary>Compares normalized kind and payload with another native scalar.</summary>
    public bool Equals(SxlNativeScalar? other) => other is not null && Kind == other.Kind && Payload == other.Payload;
    /// <summary>Tests whether an object is an equivalent native scalar.</summary>
    public override bool Equals(object? obj) => obj is SxlNativeScalar other && Equals(other);
    /// <summary>Returns a hash consistent with native scalar equality; not a persistent identifier.</summary>
    public override int GetHashCode() => HashCode.Combine(Kind, Payload);
}

/// <summary>Reports an exceeded exact-number digit budget.</summary>
/// <param name="limit">Configured digit budget.</param>
public sealed class SxlExactNumberLimitException(int limit) : Exception("Exact number digit limit exceeded")
{
    /// <summary>Configured maximum digit count.</summary>
    public int Limit { get; } = limit;
}
