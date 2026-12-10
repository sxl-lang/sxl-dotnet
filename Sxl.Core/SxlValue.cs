using System.Collections.ObjectModel;

namespace Sxl;

public enum SxlValueKind { Null, Boolean, Number, String, Array, Object, Date, Timestamp, Integer, Decimal }

/// <summary>Immutable, JSON-independent Core 0.3 value. Object insertion order is retained for ordinary encoding.</summary>
public sealed class SxlValue
{
    public SxlValueKind Kind { get; }
    private readonly object? data;
    private SxlValue(SxlValueKind kind, object? value) => (Kind, data) = (kind, value);
    public static SxlValue Null { get; } = new(SxlValueKind.Null, null);
    public static SxlValue Boolean(bool value) => new(SxlValueKind.Boolean, value);
    public static SxlValue Number(double value) => double.IsFinite(value)
        ? new(SxlValueKind.Number, value) : throw new ArgumentOutOfRangeException(nameof(value));
    public static SxlValue String(string value) => new(SxlValueKind.String, value ?? throw new ArgumentNullException(nameof(value)));
    public static SxlValue Native(SxlNativeScalar value)
    {
        ArgumentNullException.ThrowIfNull(value);
        return new(value.Kind switch {
            "date" => SxlValueKind.Date, "timestamp" => SxlValueKind.Timestamp,
            "int" => SxlValueKind.Integer, "decimal" => SxlValueKind.Decimal,
            _ => throw new ArgumentException("Unknown native kind", nameof(value))
        }, value);
    }
    public static SxlValue Array(IEnumerable<SxlValue> values)
    {
        ArgumentNullException.ThrowIfNull(values);
        var copy = values.ToArray();
        foreach (var value in copy) ArgumentNullException.ThrowIfNull(value);
        return new(SxlValueKind.Array, System.Array.AsReadOnly(copy));
    }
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
    public bool AsBoolean() => Get<bool>(SxlValueKind.Boolean);
    public double AsNumber() => Get<double>(SxlValueKind.Number);
    public string AsString() => Get<string>(SxlValueKind.String);
    public IReadOnlyList<SxlValue> AsArray() => Get<IReadOnlyList<SxlValue>>(SxlValueKind.Array);
    public IReadOnlyList<KeyValuePair<string, SxlValue>> AsObject() => Get<ObjectData>(SxlValueKind.Object).Members;
    public bool TryGetMember(string key, out SxlValue? value) => Get<ObjectData>(SxlValueKind.Object).Lookup.TryGetValue(key, out value);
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
