using System.Globalization;
using System.Text;
using System.Text.Json.Nodes;

namespace Sxl;
public static partial class SxlCodec
{
    /// <summary>Encodes a core value using SXL Canonical Encoding Profile 1.</summary>
    /// <param name="node">A decoded core value; null represents the SXL null literal.</param>
    /// <returns>Canonical text. Encode as UTF-8 without a BOM or trailing newline for canonical bytes.</returns>
    /// <remarks>Profile identifier: sxl-core-0.2-canonical-1. Ordinary serialization is unchanged.
    /// Host-created JSON nodes are subject to System.Text.Json conversion behavior.
    /// The depth limit applies; configurable byte and node budgets are not implemented.</remarks>
    public static string Canonicalize(JsonNode? node) => CanonicalEmit(node, 0);
    private static string CanonicalEmit(JsonNode? node, int depth)
    {
        if (depth > MaxDepth) throw new ArgumentOutOfRangeException(nameof(node));
        if (node is null) return "null";
        if (node is JsonArray a) return "[" + string.Join(",", a.Select(x => CanonicalEmit(x, depth+1))) + "]";
        if (node is JsonObject o) return "{" + string.Join(",", o.OrderBy(p => p.Key, StringComparer.Ordinal).Select(p => (IsIdentifier(p.Key) ? p.Key : CanonicalQuote(p.Key)) + ":" + CanonicalEmit(p.Value, depth+1))) + "}";
        if (node is JsonValue v)
        {
            if (v.TryGetValue<string>(out var s)) return IsBare(s) ? s : CanonicalQuote(s);
            if (v.TryGetValue<bool>(out var b)) return b ? "true" : "false";
            if (!double.TryParse(v.ToJsonString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var n) || !double.IsFinite(n)) throw new ArgumentException("Nonfinite or unsupported number");
            return CanonicalNumber(n);
        }
        throw new ArgumentException("Unsupported node");
    }
    private static string CanonicalQuote(string s)
    {
        var b = new StringBuilder("\"");
        for (int i=0;i<s.Length;i++)
        {
            char c=s[i];
            switch(c)
            {
                case '"': b.Append("\\\""); break;
                case '\\': b.Append("\\\\"); break;
                case '\b': b.Append("\\b"); break;
                case '\f': b.Append("\\f"); break;
                case '\n': b.Append("\\n"); break;
                case '\r': b.Append("\\r"); break;
                case '\t': b.Append("\\t"); break;
                default:
                    if (char.IsHighSurrogate(c) && i+1<s.Length && char.IsLowSurrogate(s[i+1])) { b.Append(c).Append(s[++i]); }
                    else if (c<32 || char.IsSurrogate(c)) b.Append("\\u").Append(((int)c).ToString("x4",CultureInfo.InvariantCulture));
                    else b.Append(c);
                    break;
            }
        }
        return b.Append('"').ToString();
    }
    private static string CanonicalNumber(double n)
    {
        if(n==0) return BitConverter.DoubleToInt64Bits(n)<0 ? "-0" : "0";
        var sign=n<0?"-":"";
        var parts=Math.Abs(n).ToString("R",CultureInfo.InvariantCulture).Split('E','e');
        int exponent=parts.Length==2?int.Parse(parts[1],CultureInfo.InvariantCulture):0;
        int point=parts[0].IndexOf('.');
        if(point<0)point=parts[0].Length;
        var digits=parts[0].Replace(".","");
        int k=point+exponent;
        while(digits.Length>1 && digits[0]=='0'){digits=digits[1..];k--;}
        digits=digits.TrimEnd('0');
        if(k>0 && k<=21) return sign+(k>=digits.Length?digits+new string('0',k-digits.Length):digits.Insert(k,"."));
        if(k<=0 && k> -6) return sign+"0."+new string('0',-k)+digits;
        int e=k-1;
        return sign+digits[0]+(digits.Length>1?"."+digits[1..]:"")+"e"+(e>=0?"+":"")+e.ToString(CultureInfo.InvariantCulture);
    }
}
