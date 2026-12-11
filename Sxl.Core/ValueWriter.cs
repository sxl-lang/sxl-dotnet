using System.Text;

namespace Sxl;

/// <summary>Options for ordinary SXL encoding and resource budgets.</summary>
/// <param name="Tables">Enable table encoding.</param>
/// <param name="Structural">Enable typed structural encoding.</param>
/// <param name="MaxOutputBytes">Maximum UTF-8 output bytes.</param>
/// <param name="Limits">Traversal limits; null uses defaults.</param>
public sealed record SxlWriteOptions(bool Tables = true, bool Structural = true, int MaxOutputBytes = 16777216, SxlParseLimits? Limits = null);

public static partial class SxlCodec
{
    /// <summary>Encodes a value as ordinary SXL, optionally using compact tables and typed arrays; enforces output and traversal budgets.</summary>
    public static string Stringify(SxlValue value, SxlWriteOptions? options = null)
    {
        return WriteValue(value, options, null);
    }
    private static string WriteValue(SxlValue value, SxlWriteOptions? options, string? profile)
    {
        ArgumentNullException.ThrowIfNull(value);
        options ??= new();
        var l = options.Limits ?? new();
        if (l.MaxDepth > 128 || new[]{options.MaxOutputBytes,l.MaxInputBytes,l.MaxDepth,l.MaxNodes,l.MaxStringLength,l.MaxArrayElements,l.MaxObjectMembers,l.MaxTableRows,l.MaxTableColumns,l.MaxExactNumberDigits}.Any(n=>n<0))
            throw new ArgumentOutOfRangeException(nameof(options));
        return new ValueWriter(options,l,profile).Write(value);
    }
    private sealed class ValueWriter(SxlWriteOptions options, SxlParseLimits limits, string? profile)
    {
        private readonly StringBuilder output = new();
        private int bytes, nodes;
        private void Add(string s)
        {
            int size = Encoding.UTF8.GetByteCount(s);
            if (size > options.MaxOutputBytes - bytes) throw new SxlResourceLimitException("MaxOutputBytes");
            bytes += size;
            output.Append(s);
        }
        private static void Check(int n,int max,string name)
        { if(n>max) throw new SxlResourceLimitException(name); }
        private void Count(int depth)
        {
            Check(depth,limits.MaxDepth,"MaxDepth");
            if(nodes>=limits.MaxNodes) throw new SxlResourceLimitException("MaxNodes");
            nodes++;
        }
        private void Key(string s)
        {
            Check(s.Length,limits.MaxStringLength,"MaxStringLength");
            Add(IsIdentifier(s)?s:CanonicalQuote(s));
        }
        private void Scalar(SxlNativeScalar scalar,bool typed)
        {
            if(profile == HistoricalCanonicalProfile) throw new SxlCanonicalProfileException(profile, "Native values are not supported by this profile");
            if(scalar.Kind is "int" or "decimal")
                Check(scalar.Payload.Count(char.IsAsciiDigit),limits.MaxExactNumberDigits,"MaxExactNumberDigits");
            Add(typed?scalar.Payload:scalar.ToInline());
        }
        public string Write(SxlValue value) { Emit(value,0); return output.ToString(); }
        private void Emit(SxlValue value,int depth)
        {
            Count(depth);
            switch(value.Kind)
            {
                case SxlValueKind.Null: Add("null"); break;
                case SxlValueKind.Boolean: Add(value.AsBoolean()?"true":"false"); break;
                case SxlValueKind.Number: Add(CanonicalNumber(value.AsNumber())); break;
                case SxlValueKind.String:
                    var s=value.AsString(); Check(s.Length,limits.MaxStringLength,"MaxStringLength");
                    Add(IsBare(s)?s:CanonicalQuote(s)); break;
                case SxlValueKind.Object:
                    var members=value.AsObject(); Check(members.Count,limits.MaxObjectMembers,"MaxObjectMembers");
                    if(profile is not null) members=members.OrderBy(m=>m.Key,StringComparer.Ordinal).ToArray();
                    Add("{");
                    for(int i=0;i<members.Count;i++) { if(i>0) Add(","); Key(members[i].Key); Add(":"); Emit(members[i].Value,depth+1); }
                    Add("}"); break;
                case SxlValueKind.Array: Array(value.AsArray(),depth); break;
                default: Scalar(value.AsNative(),false); break;
            }
        }
        private static bool IsNative(SxlValue v) => v.Kind is SxlValueKind.Date or SxlValueKind.Timestamp or SxlValueKind.Integer or SxlValueKind.Decimal;
        private static string? Declaration(IReadOnlyList<SxlValue> values,int column=-1)
        {
            string? kind=null; bool nullable=false; long saving=0;
            foreach(var item in values)
            {
                var v=column<0?item:item.AsObject()[column].Value;
                if(v.Kind==SxlValueKind.Null) { nullable=true; continue; }
                if(!IsNative(v)) return null;
                var k=v.AsNative().Kind;
                if(kind is not null && kind!=k) return null;
                kind=k;
                saving+=k.Length+3+(k is "date" or "timestamp"?2:0);
            }
            if(kind is null) return null;
            var declaration=kind+(nullable?"?":"");
            return saving>(column<0?8:1)+declaration.Length?declaration:null;
        }
        private void Typed(SxlValue v,int depth)
        {
            Count(depth);
            if(v.Kind==SxlValueKind.Null) Add("null"); else Scalar(v.AsNative(),true);
        }
        private void Array(IReadOnlyList<SxlValue> values,int depth)
        {
            Check(values.Count,limits.MaxArrayElements,"MaxArrayElements");
            Check(values.Count,limits.MaxNodes-nodes,"MaxNodes");
            if(options.Tables && values.Count>0 && values[0].Kind==SxlValueKind.Object)
            {
                var first=values[0].AsObject();
                Check(first.Count,limits.MaxObjectMembers,"MaxObjectMembers");
                // Bound candidate inspection by the expanded node budget, even for shared trees.
                long inspected=0;
                bool Matches(SxlValue v) {
                    if(v.Kind!=SxlValueKind.Object || v.AsObject().Count!=first.Count) return false;
                    var row=v.AsObject();
                    for(int i=0;i<first.Count;i++) {
                        if(++inspected>limits.MaxNodes-nodes) throw new SxlResourceLimitException("MaxNodes");
                        Check(row[i].Key.Length,limits.MaxStringLength,"MaxStringLength");
                        if(!string.Equals(row[i].Key,first[i].Key,StringComparison.Ordinal)) return false;
                    }
                    return true;
                }
                if(first.Count>0 && values.All(Matches))
                { Table(values,first,depth); return; }
            }
            var declaration=options.Structural?Declaration(values):null;
            if(declaration is not null) Add("@array("+declaration+")");
            Add("[");
            for(int i=0;i<values.Count;i++)
            { if(i>0) Add(","); if(declaration is null) Emit(values[i],depth+1); else Typed(values[i],depth+1); }
            Add("]");
        }
        private void Table(IReadOnlyList<SxlValue> rows,IReadOnlyList<KeyValuePair<string,SxlValue>> first,int depth)
        {
            Check(rows.Count,limits.MaxTableRows,"MaxTableRows");
            Check(first.Count,limits.MaxTableColumns,"MaxTableColumns");
            Check(first.Count,limits.MaxObjectMembers,"MaxObjectMembers");
            if((long)rows.Count*(first.Count+1L)>limits.MaxNodes-nodes) throw new SxlResourceLimitException("MaxNodes");
            Check(depth+2,limits.MaxDepth,"MaxDepth");
            var declarations=new string?[first.Count];
            Add("@table(");
            for(int c=0;c<first.Count;c++)
            {
                if(c>0) Add(",");
                Key(first[c].Key);
                if(options.Structural) declarations[c]=Declaration(rows,c);
                if(declarations[c] is not null) Add(":"+declarations[c]);
            }
            Add(")[\n");
            foreach(var row in rows)
            {
                Count(depth+1);
                var members=row.AsObject();
                for(int c=0;c<members.Count;c++)
                {
                    if(c>0) Add("|");
                    if(declarations[c] is null) Emit(members[c].Value,depth+2); else Typed(members[c].Value,depth+2);
                }
                Add("\n");
            }
            Add("]");
        }
    }
}
