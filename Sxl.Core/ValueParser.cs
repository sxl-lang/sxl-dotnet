using System.Globalization;
using System.Text;

namespace Sxl;

/// <summary>Resource budgets for parsing and encoding. Depth cannot exceed 128; limits must be nonnegative.</summary>
/// <param name="MaxInputBytes">Maximum UTF-8 input bytes.</param>
/// <param name="MaxDepth">Maximum nesting depth, root at zero.</param>
/// <param name="MaxNodes">Maximum expanded value nodes.</param>
/// <param name="MaxStringLength">Maximum UTF-16 code units per string or key.</param>
/// <param name="MaxArrayElements">Maximum elements per array.</param>
/// <param name="MaxObjectMembers">Maximum members per object.</param>
/// <param name="MaxTableRows">Maximum rows per table.</param>
/// <param name="MaxTableColumns">Maximum columns per table.</param>
/// <param name="MaxExactNumberDigits">Maximum exact-number digits.</param>
public sealed record SxlParseLimits(int MaxInputBytes = 16777216, int MaxDepth = 128, int MaxNodes = 1000000, int MaxStringLength = 1048576, int MaxArrayElements = 100000, int MaxObjectMembers = 10000, int MaxTableRows = 100000, int MaxTableColumns = 1024, int MaxExactNumberDigits = 4096);
/// <summary>Reports an exceeded configured resource budget.</summary>
/// <param name="limit">Name of the exceeded budget.</param>
public sealed class SxlResourceLimitException(string limit) : Exception("SXL resource limit exceeded: " + limit)
{
    /// <summary>Name of the exceeded budget.</summary>
    public string Limit { get; } = limit;
}
public static partial class SxlCodec
{
    /// <summary>Parse historical and native Core syntax directly into an independent value tree.</summary>
    public static SxlValue Parse(string text, SxlParseLimits? limits = null)
    {
        ArgumentNullException.ThrowIfNull(text);
        limits ??= new();
        if (limits.MaxDepth > 128 || new[]{limits.MaxInputBytes,limits.MaxDepth,limits.MaxNodes,limits.MaxStringLength,limits.MaxArrayElements,limits.MaxObjectMembers,limits.MaxTableRows,limits.MaxTableColumns,limits.MaxExactNumberDigits}.Any(n=>n<0))
            throw new ArgumentOutOfRangeException(nameof(limits));
        if (Encoding.UTF8.GetByteCount(text) > limits.MaxInputBytes) throw new SxlResourceLimitException("MaxInputBytes");
        return new ValueParser(text,limits).Parse();
    }
    private sealed class ValueParser(string text, SxlParseLimits limits)
    {
        private int _i;

        public SxlValue Parse()
        {
            var value = ReadValue(0);
            SkipWhitespace();
            if (_i != text.Length) Fail("Unexpected input");
            return value;
        }

        private SxlValue ReadValue(int depth)
        {
            Count(depth);
            SkipWhitespace();
            if (_i >= text.Length) Fail("Expected value");
            if (text[_i] == '"') return SxlValue.String(ReadString());
            if (text[_i] == '{') return ReadObject(depth);
            if (text[_i] == '[') return ReadArray(depth);
            if (text[_i] == '@') return ReadTag(depth);

            if (IsIdentStart(text[_i]))
            {
                var token = ReadIdentifier(false);
                return token switch
                {
                    "true" => SxlValue.Boolean(true),
                    "false" => SxlValue.Boolean(false),
                    "null" => SxlValue.Null,
                    "NaN" or "Infinity" => FailNode("Expected value"),
                    _ => token.Length > limits.MaxStringLength ? throw new SxlResourceLimitException("MaxStringLength") : SxlValue.String(token)
                };
            }
            return SxlValue.Number(ReadNumber());
        }

        private int nodes;
        private void Count(int depth)
        {
            if (depth > limits.MaxDepth) throw new SxlResourceLimitException("MaxDepth");
            if (nodes >= limits.MaxNodes) throw new SxlResourceLimitException("MaxNodes");
            nodes++;
        }
        private static void Capacity(int count, int max, string name)
        { if (count >= max) throw new SxlResourceLimitException(name); }

        private SxlValue ReadObject(int depth)
        {
            _i++;
            var members = new List<KeyValuePair<string,SxlValue>>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            SkipWhitespace();
            if (Consume('}')) return SxlValue.Object(members);
            while (true)
            {
                Capacity(members.Count, limits.MaxObjectMembers, "MaxObjectMembers");
                var key = ReadKey();
                if (!seen.Add(key)) Fail("Duplicate key");
                Need(':');
                members.Add(new(key, ReadValue(depth + 1)));
                SkipWhitespace();
                if (Consume('}')) return SxlValue.Object(members);
                Need(',');
            }
        }
        private SxlValue ReadArray(int depth, Declaration? declaration = null)
        {
            _i++;
            var values = new List<SxlValue>();
            SkipWhitespace();
            if (Consume(']')) return SxlValue.Array(values);
            while (true)
            {
                Capacity(values.Count, limits.MaxArrayElements, "MaxArrayElements");
                values.Add(declaration is null ? ReadValue(depth+1) : ReadTyped(declaration.Value, depth+1));
                SkipWhitespace();
                if (Consume(']')) return SxlValue.Array(values);
                Need(',');
            }
        }
        private readonly record struct Declaration(string Kind, bool Nullable);
        private Declaration ReadDeclaration()
        {
            SkipWhitespace();
            if (_i >= text.Length || !IsIdentStart(text[_i])) Fail("Expected type");
            var kind = ReadIdentifier(false);
            if (kind is not ("date" or "timestamp" or "int" or "decimal")) Fail("Unknown type");
            SkipWhitespace();
            return new(kind, Consume('?'));
        }
        private SxlValue ReadTag(int depth)
        {
            _i++;
            if (_i >= text.Length || !IsIdentStart(text[_i])) Fail("Expected tag");
            var tag = ReadIdentifier(false);
            if (tag == "table") return ReadTable(depth);
            Need('(');
            if (tag == "array")
            {
                var declaration = ReadDeclaration();
                Need(')'); SkipWhitespace();
                if (_i >= text.Length || text[_i] != '[') Fail("Expected [");
                return ReadArray(depth, declaration);
            }
            if (tag is not ("date" or "timestamp" or "int" or "decimal")) Fail("Unknown tag");
            SkipWhitespace();
            string payload;
            if (tag is "date" or "timestamp")
            {
                if (!Consume('"')) Fail("Expected quoted temporal payload");
                int start = _i;
                while (_i < text.Length && text[_i] != '"') { if (_i-start >= 35) Fail("Temporal payload too long"); _i++; }
                payload = text[start.._i];
                if (!Consume('"')) Fail("Unterminated temporal payload");
            }
            else payload = ReadPayload(tag);
            Need(')');
            return Native(tag, payload);
        }
        private string ReadPayload(string kind)
        {
            SkipWhitespace();
            int start = _i, digits = 0;
            while (_i < text.Length && text[_i] is not (' ' or '\t' or '\r' or '\n' or ',' or '|' or ']' or ')')) {
                if (kind is "int" or "decimal") { if (char.IsAsciiDigit(text[_i]) && ++digits > limits.MaxExactNumberDigits) throw new SxlExactNumberLimitException(limits.MaxExactNumberDigits); }
                else if (_i-start >= 35) Fail("Temporal payload too long");
                _i++;
            }
            if (start == _i) Fail("Expected payload");
            return text[start.._i];
        }
        private SxlValue Native(string kind, string payload)
        {
            try { return SxlValue.Native(SxlNativeScalar.Parse(kind,payload,limits.MaxExactNumberDigits)); }
            catch (FormatException) { return FailNode("Invalid native payload"); }
        }
        private SxlValue ReadTyped(Declaration declaration, int depth)
        {
            Count(depth);
            var payload = ReadPayload(declaration.Kind);
            if (payload == "null" && declaration.Nullable) return SxlValue.Null;
            return Native(declaration.Kind,payload);
        }
        private SxlValue ReadTable(int depth)
        {
            Need('(');
            var columns = new List<(string Key, Declaration? Type)>();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            while (true)
            {
                Capacity(columns.Count, limits.MaxTableColumns, "MaxTableColumns");
                var key = ReadKey();
                if (!seen.Add(key)) Fail("Duplicate column");
                SkipWhitespace();
                Declaration? type = Consume(':') ? ReadDeclaration() : null;
                columns.Add((key,type));
                SkipWhitespace();
                if (!Consume(',')) break;
            }
            Need(')'); Need('['); SkipWhitespace();
            var rows = new List<SxlValue>();
            if (Consume(']')) return SxlValue.Array(rows);
            while (true)
            {
                Capacity(rows.Count, limits.MaxTableRows, "MaxTableRows");
                Capacity(rows.Count, limits.MaxArrayElements, "MaxArrayElements");
                if (columns.Count > limits.MaxObjectMembers) throw new SxlResourceLimitException("MaxObjectMembers");
                Count(depth+1);
                var row = new List<KeyValuePair<string,SxlValue>>();
                foreach (var column in columns)
                {
                    if (row.Count > 0) Need('|');
                    row.Add(new(column.Key,column.Type is { } t ? ReadTyped(t,depth+2) : ReadValue(depth+2)));
                }
                rows.Add(SxlValue.Object(row));
                var newline = SkipWhitespace();
                if (Consume(']')) return SxlValue.Array(rows);
                if (!newline || _i >= text.Length) Fail("Expected newline between rows");
            }
        }

        private string ReadKey()
        {
            SkipWhitespace();
            if (_i < text.Length && text[_i] == '"') return ReadString();
            if (_i >= text.Length || !IsIdentStart(text[_i])) Fail("Expected key");
            return ReadIdentifier();
        }

        private string ReadIdentifier(bool checkLength = true)
        {
            var start = _i++;
            while (_i < text.Length && IsIdentPart(text[_i])) _i++;
            if (checkLength && _i - start > limits.MaxStringLength) throw new SxlResourceLimitException("MaxStringLength");
            return text[start.._i];
        }

        private string ReadString()
        {
            if (!Consume('"')) Fail("Expected string");
            var sb = new StringBuilder();
            while (_i < text.Length)
            {
                var c = text[_i++];
                if (c == '"') return sb.ToString();
                if (sb.Length >= limits.MaxStringLength) throw new SxlResourceLimitException("MaxStringLength");
                if (c < 0x20) Fail("Control character in string");
                if (c != '\\') { sb.Append(c); continue; }
                if (_i >= text.Length) Fail("Invalid escape");
                var e = text[_i++];
                switch (e)
                {
                    case '"': sb.Append('"'); break;
                    case '\\': sb.Append('\\'); break;
                    case '/': sb.Append('/'); break;
                    case 'b': sb.Append('\b'); break;
                    case 'f': sb.Append('\f'); break;
                    case 'n': sb.Append('\n'); break;
                    case 'r': sb.Append('\r'); break;
                    case 't': sb.Append('\t'); break;
                    case 'u': sb.Append(ReadUnicodeEscape()); break;
                    default: Fail("Invalid escape"); break;
                }
            }
            return FailString("Unterminated string");
        }

        private char ReadUnicodeEscape()
        {
            if (_i + 4 > text.Length) return FailChar("Invalid unicode escape");
            var value = 0;
            for (var j = 0; j < 4; j++)
            {
                var c = text[_i++];
                var digit = c switch
                {
                    >= '0' and <= '9' => c - '0',
                    >= 'a' and <= 'f' => c - 'a' + 10,
                    >= 'A' and <= 'F' => c - 'A' + 10,
                    _ => -1
                };
                if (digit < 0) return FailChar("Invalid unicode escape");
                value = (value << 4) | digit;
            }
            return (char)value;
        }

        private double ReadNumber()
        {
            var start = _i;
            Consume('-');
            if (_i >= text.Length) return FailDouble("Expected number");
            if (text[_i] == '0') _i++;
            else if (text[_i] is >= '1' and <= '9') { while (_i < text.Length && char.IsAsciiDigit(text[_i])) _i++; }
            else return FailDouble("Expected number");

            if (_i < text.Length && text[_i] == '.')
            {
                _i++;
                if (_i >= text.Length || !char.IsAsciiDigit(text[_i])) return FailDouble("Invalid number");
                while (_i < text.Length && char.IsAsciiDigit(text[_i])) _i++;
            }
            if (_i < text.Length && text[_i] is 'e' or 'E')
            {
                _i++;
                if (_i < text.Length && text[_i] is '+' or '-') _i++;
                if (_i >= text.Length || !char.IsAsciiDigit(text[_i])) return FailDouble("Invalid exponent");
                while (_i < text.Length && char.IsAsciiDigit(text[_i])) _i++;
            }

            var token = text[start.._i];
            if (!double.TryParse(token, NumberStyles.Float, CultureInfo.InvariantCulture, out var value) || !double.IsFinite(value))
                return FailDouble("Nonfinite number");
            return value;
        }

        private bool SkipWhitespace()
        {
            var newline = false;
            while (_i < text.Length && text[_i] is ' ' or '\t' or '\r' or '\n')
            {
                if (text[_i] == '\n') newline = true;
                _i++;
            }
            return newline;
        }

        private void Need(char c) { SkipWhitespace(); if (!Consume(c)) Fail("Expected " + c); }
        private bool Consume(char c) { if (_i < text.Length && text[_i] == c) { _i++; return true; } return false; }
        private void Fail(string message) => throw new SxlParseException(message, _i);
        private SxlValue FailNode(string message) { Fail(message); return SxlValue.Null; }
        private string FailString(string message) { Fail(message); return string.Empty; }
        private char FailChar(string message) { Fail(message); return '\0'; }
        private double FailDouble(string message) { Fail(message); return 0; }
    }
}
