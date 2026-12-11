using System.Text;
using System.Text.Json;

namespace Sxl;

/// <summary>Policy for exporting native values to JSON.</summary>
public enum SxlNativeJsonMode
{
    /// <summary>Reject native values.</summary>
    Reject,
    /// <summary>Project native payloads to JSON strings, losing native identity.</summary>
    String
}

/// <summary>Reports a native value rejected by strict JSON export.</summary>
/// <param name="pointer">JSON Pointer to the native value.</param>
/// <param name="kind">Native type tag.</param>
public sealed class SxlNativeJsonException(string pointer, string kind) : InvalidOperationException("Native " + kind + " cannot be exported to JSON at " + pointer)
{
    /// <summary>JSON Pointer to the rejected value; empty for the root.</summary>
    public string Pointer { get; } = pointer;
    /// <summary>Native type tag of the rejected value.</summary>
    public string Kind { get; } = kind;
}

public static partial class SxlCodec
{
    /// <summary>Imports strict JSON into the immutable value tree. Numbers use finite binary64; duplicate keys and invalid Unicode are rejected.</summary>
    public static SxlValue FromJson(string json, SxlParseLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(json);
        var l = JsonLimits(limits);
        if (Encoding.UTF8.GetByteCount(json)>l.MaxInputBytes) throw new SxlResourceLimitException("MaxInputBytes");
        // Decode incrementally: enforce expanded budgets before building collections.
        byte[] utf8;
        try { utf8=new UTF8Encoding(false,true).GetBytes(json); }
        catch(EncoderFallbackException e) { throw new JsonException("Invalid JSON Unicode",e); }
        var reader=new Utf8JsonReader(utf8,new JsonReaderOptions { MaxDepth=130 });
        int nodes=0;
        if(!reader.Read()) throw new JsonException("Expected JSON value");
        var value=ReadJson(ref reader,l,0,ref nodes);
        if(reader.Read()) throw new JsonException("Trailing JSON input");
        return value;
    }

    private static SxlValue ReadJson(ref Utf8JsonReader r,SxlParseLimits l,int depth,ref int nodes)
    {
        JsonCount(l,depth,ref nodes);
        switch(r.TokenType)
        {
            case JsonTokenType.Null: return SxlValue.Null;
            case JsonTokenType.True: return SxlValue.Boolean(true);
            case JsonTokenType.False: return SxlValue.Boolean(false);
            case JsonTokenType.Number:
                if(!r.TryGetDouble(out var n)||!double.IsFinite(n)) throw new JsonException("Nonfinite binary64 number");
                return SxlValue.Number(n);
            case JsonTokenType.String:
                return SxlValue.String(JsonString(ref r,l));
            case JsonTokenType.StartArray:
                var a=new List<SxlValue>();
                while(r.Read() && r.TokenType!=JsonTokenType.EndArray)
                {
                    JsonCheck(a.Count+1,l.MaxArrayElements,"MaxArrayElements");
                    a.Add(ReadJson(ref r,l,depth+1,ref nodes));
                }
                if(r.TokenType!=JsonTokenType.EndArray) throw new JsonException("Unterminated array");
                return SxlValue.Array(a);
            case JsonTokenType.StartObject:
                var o=new List<KeyValuePair<string,SxlValue>>();
                var seen=new HashSet<string>(StringComparer.Ordinal);
                while(r.Read() && r.TokenType!=JsonTokenType.EndObject)
                {
                    JsonCheck(o.Count+1,l.MaxObjectMembers,"MaxObjectMembers");
                    if(r.TokenType!=JsonTokenType.PropertyName) throw new JsonException("Expected property");
                    var key=JsonString(ref r,l);
                    if(!seen.Add(key)) throw new JsonException("Duplicate JSON key");
                    if(!r.Read()) throw new JsonException("Expected property value");
                    o.Add(new(key,ReadJson(ref r,l,depth+1,ref nodes)));
                }
                if(r.TokenType!=JsonTokenType.EndObject) throw new JsonException("Unterminated object");
                return SxlValue.Object(o);
            default: throw new JsonException("Expected JSON value");
        }
    }
    private static string JsonString(ref Utf8JsonReader r,SxlParseLimits l)
    {
        // Each UTF-16 code unit occupies at most six bytes in a JSON string token.
        if(r.ValueSpan.Length>6L*l.MaxStringLength) throw new SxlResourceLimitException("MaxStringLength");
        string s;
        try { s=r.GetString()!; }
        catch(InvalidOperationException e) { throw new JsonException("Invalid JSON Unicode",e); }
        JsonCheck(s.Length,l.MaxStringLength,"MaxStringLength");
        return s;
    }

    /// <summary>Exports JSON; native values are rejected by default. String projection is explicitly lossy and does not retain native type identity.</summary>
    public static string ToJson(SxlValue value, SxlNativeJsonMode native = SxlNativeJsonMode.Reject,
        SxlParseLimits? limits = null,int maxOutputBytes=16777216)
    {
        ArgumentNullException.ThrowIfNull(value);
        if(native is not (SxlNativeJsonMode.Reject or SxlNativeJsonMode.String)) throw new ArgumentOutOfRangeException(nameof(native));
        if(maxOutputBytes<0) throw new ArgumentOutOfRangeException(nameof(maxOutputBytes));
        var l=JsonLimits(limits);
        var output=new StringBuilder();
        int bytes=0,nodes=0;
        void Add(string s)
        {
            int size=Encoding.UTF8.GetByteCount(s);
            if(size>maxOutputBytes-bytes) throw new SxlResourceLimitException("MaxOutputBytes");
            bytes+=size; output.Append(s);
        }
        void Quote(string s) { JsonCheck(s.Length,l.MaxStringLength,"MaxStringLength"); Add(CanonicalQuote(s)); }
        void Write(SxlValue v,int depth,string pointer)
        {
            JsonCount(l,depth,ref nodes);
            switch(v.Kind)
            {
                case SxlValueKind.Null: Add("null"); break;
                case SxlValueKind.Boolean: Add(v.AsBoolean()?"true":"false"); break;
                case SxlValueKind.Number: Add(CanonicalNumber(v.AsNumber())); break;
                case SxlValueKind.String: Quote(v.AsString()); break;
                case SxlValueKind.Array:
                    var a=v.AsArray(); JsonCheck(a.Count,l.MaxArrayElements,"MaxArrayElements"); Add("[");
                    for(int i=0;i<a.Count;i++) { if(i>0) Add(","); Write(a[i],depth+1,pointer+"/"+i.ToString(System.Globalization.CultureInfo.InvariantCulture)); }
                    Add("]"); break;
                case SxlValueKind.Object:
                    var o=v.AsObject(); JsonCheck(o.Count,l.MaxObjectMembers,"MaxObjectMembers"); Add("{");
                    for(int i=0;i<o.Count;i++)
                    {
                        if(i>0) Add(","); Quote(o[i].Key); Add(":");
                        Write(o[i].Value,depth+1,pointer+"/"+o[i].Key.Replace("~","~0").Replace("/","~1"));
                    }
                    Add("}"); break;
                default:
                    var scalar=v.AsNative();
                    if(native==SxlNativeJsonMode.Reject) throw new SxlNativeJsonException(pointer,scalar.Kind);
                    if(scalar.Kind is "int" or "decimal") JsonCheck(scalar.Payload.Count(char.IsAsciiDigit),l.MaxExactNumberDigits,"MaxExactNumberDigits");
                    Quote(scalar.Payload); break;
            }
        }
        Write(value,0,"");
        return output.ToString();
    }
    private static SxlParseLimits JsonLimits(SxlParseLimits? limits)
    {
        var l=limits??new();
        if(l.MaxDepth>128 || new[]{l.MaxInputBytes,l.MaxDepth,l.MaxNodes,l.MaxStringLength,l.MaxArrayElements,l.MaxObjectMembers,l.MaxTableRows,l.MaxTableColumns,l.MaxExactNumberDigits}.Any(n=>n<0)) throw new ArgumentOutOfRangeException(nameof(limits));
        return l;
    }
    private static void JsonCheck(int n,int max,string name) { if(n>max) throw new SxlResourceLimitException(name); }
    private static void JsonCount(SxlParseLimits l,int depth,ref int nodes)
    {
        JsonCheck(depth,l.MaxDepth,"MaxDepth");
        if(nodes>=l.MaxNodes) throw new SxlResourceLimitException("MaxNodes");
        nodes++;
    }
}
