using System.Text;
using System.Text.Json;

namespace Sxl;

public enum SxlNativeJsonMode { Reject, String }

public sealed class SxlNativeJsonException(string pointer, string kind) : InvalidOperationException("Native " + kind + " cannot be exported to JSON at " + pointer)
{
    public string Pointer { get; } = pointer;
    public string Kind { get; } = kind;
}

public static partial class SxlCodec
{
    public static SxlValue FromJsonValue(string json, SxlParseLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(json);
        var l = JsonLimits(limits);
        if (Encoding.UTF8.GetByteCount(json)>l.MaxInputBytes) throw new SxlResourceLimitException("MaxInputBytes");
        using var doc=JsonDocument.Parse(json,new JsonDocumentOptions { MaxDepth=130 });
        int nodes=0;
        SxlValue Read(JsonElement e,int depth)
        {
            JsonCount(l,depth,ref nodes);
            switch(e.ValueKind)
            {
                case JsonValueKind.Null: return SxlValue.Null;
                case JsonValueKind.True: return SxlValue.Boolean(true);
                case JsonValueKind.False: return SxlValue.Boolean(false);
                case JsonValueKind.Number:
                    if(!e.TryGetDouble(out var n)||!double.IsFinite(n)) throw new JsonException("Nonfinite binary64 number");
                    return SxlValue.Number(n);
                case JsonValueKind.String:
                    var s=e.GetString()!; JsonCheck(s.Length,l.MaxStringLength,"MaxStringLength"); return SxlValue.String(s);
                case JsonValueKind.Array:
                    JsonCheck(e.GetArrayLength(),l.MaxArrayElements,"MaxArrayElements");
                    return SxlValue.Array(e.EnumerateArray().Select(x=>Read(x,depth+1)));
                case JsonValueKind.Object:
                    var members=new List<KeyValuePair<string,SxlValue>>();
                    var seen=new HashSet<string>(StringComparer.Ordinal);
                    foreach(var p in e.EnumerateObject())
                    {
                        JsonCheck(members.Count+1,l.MaxObjectMembers,"MaxObjectMembers");
                        JsonCheck(p.Name.Length,l.MaxStringLength,"MaxStringLength");
                        if(!seen.Add(p.Name)) throw new JsonException("Duplicate JSON key");
                        members.Add(new(p.Name,Read(p.Value,depth+1)));
                    }
                    return SxlValue.Object(members);
                default: throw new JsonException("Unsupported JSON value");
            }
        }
        return Read(doc.RootElement,0);
    }

    public static string ToJsonValue(SxlValue value, SxlNativeJsonMode native = SxlNativeJsonMode.Reject,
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
