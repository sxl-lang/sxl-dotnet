using System.Collections.ObjectModel;

namespace Sxl;

/// <summary>Semantic value kinds; native kinds remain distinct from JSON kinds.</summary>
public enum SxlValueKind
{
    /// <summary>Null value.</summary>
    Null,
    /// <summary>Boolean value.</summary>
    Boolean,
    /// <summary>Finite binary64 number.</summary>
    Number,
    /// <summary>Text value.</summary>
    String,
    /// <summary>Ordered sequence.</summary>
    Array,
    /// <summary>Ordinal-keyed members.</summary>
    Object,
    /// <summary>Gregorian date.</summary>
    Date,
    /// <summary>UTC instant.</summary>
    Timestamp,
    /// <summary>Exact integer.</summary>
    Integer,
    /// <summary>Exact decimal.</summary>
    Decimal,
}

/// <summary>Immutable, JSON-independent Core 0.3 value. Object insertion order is retained for ordinary encoding.</summary>
public sealed class SxlValue
{
    /// <summary>Semantic kind of this value.</summary>
    public SxlValueKind Kind { get; }
    private readonly object? data;
    private SxlValue(SxlValueKind kind, object? value) => (Kind, data) = (kind, value);
    /// <summary>Shared immutable null value.</summary>
    public static SxlValue Null { get; } = new(SxlValueKind.Null, null);
    /// <summary>Creates a Boolean value.</summary>
    public static SxlValue Boolean(bool value) => new(SxlValueKind.Boolean, value);
    /// <summary>Creates a finite binary64 number; nonfinite values are rejected.</summary>
    public static SxlValue Number(double value) => double.IsFinite(value)
        ? new(SxlValueKind.Number, value) : throw new ArgumentOutOfRangeException(nameof(value));
    /// <summary>Creates a string value; null references are rejected.</summary>
    public static SxlValue String(string value) => new(SxlValueKind.String, value ?? throw new ArgumentNullException(nameof(value)));
    /// <summary>Wraps a normalized native scalar without losing its kind.</summary>
    public static SxlValue Native(SxlNativeScalar value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new(value.Kind switch {
            "date" => SxlValueKind.Date, "timestamp" => SxlValueKind.Timestamp,
            "int" => SxlValueKind.Integer, "decimal" => SxlValueKind.Decimal,
            _ => throw new ArgumentException("Unknown native kind", nameof(value))
        }, value);
    }
    /// <summary>Copies the supplied sequence into an immutable ordered array; null elements are rejected.</summary>
    public static SxlValue Array(IEnumerable<SxlValue> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var copy = values.ToArray();
        foreach (var value in copy) ArgumentNullException.ThrowIfNull(value);
        return new(SxlValueKind.Array, System.Array.AsReadOnly(copy));
    }
    /// <summary>Copies members in insertion order; duplicate ordinal keys and null references are rejected.</summary>
    public static SxlValue Object(IEnumerable<KeyValuePair<string, SxlValue>> members)
    {
        ArgumentNullException.ThrowIfNull(members);
        var ordered = new List<KeyValuePair<string, SxlValue>>();
        var lookup = new Dictionary<string, SxlValue>(StringComparer.Ordinal);
        foreach (var member in members)
        {
            ArgumentNullException.ThrowIfNull(member.Key);
            ArgumentNullException.ThrowIfNull(member.Value);
            if (!lookup.TryAdd(member.Key, member.Value)) throw new ArgumentException("Duplicate object key", nameof(members));
            ordered.Add(member);
        }
        return new(SxlValueKind.Object, new ObjectData(ordered.AsReadOnly(), new ReadOnlyDictionary<string, SxlValue>(lookup)));
    }
    private sealed record ObjectData(IReadOnlyList<KeyValuePair<string, SxlValue>> Members, IReadOnlyDictionary<string, SxlValue> Lookup);
    private T Get<T>(SxlValueKind kind) => Kind == kind ? (T)data! : throw new InvalidOperationException("Unexpected SXL value kind");
    /// <summary>Returns the Boolean payload; throws InvalidOperationException for other kinds.</summary>
    public bool AsBoolean() => Get<bool>(SxlValueKind.Boolean);
    /// <summary>Returns the binary64 payload; throws InvalidOperationException for other kinds.</summary>
    public double AsNumber() => Get<double>(SxlValueKind.Number);
    /// <summary>Returns the string payload; throws InvalidOperationException for other kinds.</summary>
    public string AsString() => Get<string>(SxlValueKind.String);
    /// <summary>Returns the read-only ordered elements; throws InvalidOperationException for other kinds.</summary>
    public IReadOnlyList<SxlValue> AsArray() => Get<IReadOnlyList<SxlValue>>(SxlValueKind.Array);
    /// <summary>Returns read-only members in insertion order; throws InvalidOperationException for other kinds.</summary>
    public IReadOnlyList<KeyValuePair<string, SxlValue>> AsObject() => Get<ObjectData>(SxlValueKind.Object).Members;
    /// <summary>Looks up an ordinal object key; returns false and a null output if absent. Throws InvalidOperationException for nonobjects.</summary>
    public bool TryGetMember(string key, out SxlValue? value) => Get<ObjectData>(SxlValueKind.Object).Lookup.TryGetValue(key, out value);
    /// <summary>Returns the native scalar; throws InvalidOperationException for nonnative values.</summary>
    public SxlNativeScalar AsNative() => data is SxlNativeScalar scalar ? scalar : throw new InvalidOperationException("Expected native scalar");

    /// <summary>Structural semantic comparison; object order is ignored, array order and native identity are retained.</summary>
    public bool SemanticEquals(SxlValue? other)
    {
        if (other is null) return false;
        var pending = new Stack<(SxlValue Left, SxlValue Right)>();
        var visited = new HashSet<(SxlValue Left, SxlValue Right)>();
        pending.Push((this, other));
        while (pending.TryPop(out var pair))
        {
            var (a, b) = pair;
            if (ReferenceEquals(a,b)) continue;
            if (a.Kind != b.Kind) return false;
            if (!visited.Add(pair)) continue;
            switch (a.Kind)
            {
                case SxlValueKind.Null: break;
                case SxlValueKind.Boolean: if (a.AsBoolean() != b.AsBoolean()) return false; break;
                case SxlValueKind.Number:
                    if (BitConverter.DoubleToInt64Bits(a.AsNumber()) != BitConverter.DoubleToInt64Bits(b.AsNumber())) return false;
                    break;
                case SxlValueKind.String: if (!string.Equals(a.AsString(), b.AsString(), StringComparison.Ordinal)) return false; break;
                case SxlValueKind.Array:
                    var aa = a.AsArray(); var ba = b.AsArray();
                    if (aa.Count != ba.Count) return false;
                    for (int i = 0; i < aa.Count; i++) pending.Push((aa[i], ba[i]));
                    break;
                case SxlValueKind.Object:
                    var am = a.AsObject();
                    if (am.Count != b.AsObject().Count) return false;
                    foreach (var member in am)
                    {
                        if (!b.TryGetMember(member.Key, out var v)) return false;
                        pending.Push((member.Value, v!));
                    }
                    break;
                default: if (!a.AsNative().Equals(b.AsNative())) return false; break;
            }
        }
        return true;
    }
}
