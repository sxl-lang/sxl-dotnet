using System.Globalization;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;

namespace Sxl;

/// <summary>Parser, serializer, and JSON adapters for SXL core 0.2.</summary>
public static partial class SxlCodec
{
    public const string SxlSpecVersion = "0.2";
    public const int MaxDepth = 128;

    public static JsonNode? Parse(string text)
    {
        ArgumentNullException.ThrowIfNull(text);
        return new Parser(text).Parse();
    }

    public static string Stringify(JsonNode? value, bool tables = true) => Emit(value, tables, 0);

    public static string FromJson(string json)
    {
        ArgumentNullException.ThrowIfNull(json);
        var node = JsonNode.Parse(json, documentOptions: new JsonDocumentOptions { MaxDepth = MaxDepth + 1 });
        return Stringify(node);
    }

    public static string ToJson(string sxl) => Parse(sxl)?.ToJsonString() ?? "null";

    private static string Emit(JsonNode? node, bool tables, int depth)
    {
        if (depth > MaxDepth) throw new ArgumentOutOfRangeException(nameof(node), "Nesting limit exceeded.");
        if (node is null) return "null";

        if (node is JsonValue value)
        {
            if (value.TryGetValue<string>(out var s)) return IsBare(s) ? s : JsonSerializer.Serialize(s);
            if (value.TryGetValue<bool>(out var b)) return b ? "true" : "false";

            var raw = value.ToJsonString();
            if (!double.TryParse(raw, NumberStyles.Float, CultureInfo.InvariantCulture, out var number) || !double.IsFinite(number))
                throw new ArgumentException("SXL core 0.2 supports only finite IEEE-754 numbers.", nameof(node));
            if (BitConverter.DoubleToInt64Bits(number) == BitConverter.DoubleToInt64Bits(-0d)) return "-0";
            return number.ToString("R", CultureInfo.InvariantCulture);
        }

        if (node is JsonArray array)
        {
            if (tables && TryTable(array, depth, out var table)) return table;
            return "[" + string.Join(",", array.Select(x => Emit(x, tables, depth + 1))) + "]";
        }

        if (node is JsonObject obj)
            return "{" + string.Join(",", obj.Select(p => EmitKey(p.Key) + ":" + Emit(p.Value, tables, depth + 1))) + "}";

        throw new ArgumentException("Unsupported JSON node.", nameof(node));
    }

    private static bool TryTable(JsonArray array, int depth, out string result)
    {
        result = string.Empty;
        if (array.Count == 0 || array[0] is not JsonObject first || first.Count == 0) return false;
        var keys = first.Select(p => p.Key).ToArray();
        foreach (var item in array)
            if (item is not JsonObject row || !row.Select(p => p.Key).SequenceEqual(keys, StringComparer.Ordinal)) return false;

        var sb = new StringBuilder("@table(");
        sb.Append(string.Join(",", keys.Select(EmitKey))).Append(")[\n");
        foreach (var item in array.Cast<JsonObject>())
            sb.Append(string.Join("|", keys.Select(k => Emit(item[k], true, depth + 2)))).Append('\n');
        sb.Append(']');
        result = sb.ToString();
        return true;
    }

    private static string EmitKey(string key) => IsIdentifier(key) ? key : JsonSerializer.Serialize(key);
    private static bool IsBare(string value) => IsIdentifier(value) && value is not ("true" or "false" or "null" or "NaN" or "Infinity");
    private static bool IsIdentifier(string value)
    {
        if (value.Length == 0 || !IsIdentStart(value[0])) return false;
        for (var i = 1; i < value.Length; i++) if (!IsIdentPart(value[i])) return false;
        return true;
    }
    private static bool IsIdentStart(char c) => c is >= 'A' and <= 'Z' or >= 'a' and <= 'z' or '_';
    private static bool IsIdentPart(char c) => IsIdentStart(c) || c is >= '0' and <= '9';

    private sealed class Parser(string text)
    {
        private int _i;

        public JsonNode? Parse()
        {
            var value = ReadValue(0);
            SkipWhitespace();
            if (_i != text.Length) Fail("Unexpected input");
            return value;
        }

        private JsonNode? ReadValue(int depth)
        {
            if (depth > MaxDepth) Fail("Nesting limit");
            SkipWhitespace();
            if (_i >= text.Length) Fail("Expected value");
            if (text[_i] == '"') return JsonValue.Create(ReadString());
            if (text[_i] == '{') return ReadObject(depth);
            if (text[_i] == '[') return ReadArray(depth);
            if (text.AsSpan(_i).StartsWith("@table".AsSpan(), StringComparison.Ordinal)) return ReadTable(depth);

            if (IsIdentStart(text[_i]))
            {
                var token = ReadIdentifier();
                return token switch
                {
                    "true" => JsonValue.Create(true),
                    "false" => JsonValue.Create(false),
                    "null" => null,
                    "NaN" or "Infinity" => FailNode("Expected value"),
                    _ => JsonValue.Create(token)
                };
            }
            return JsonValue.Create(ReadNumber());
        }

        private JsonObject ReadObject(int depth)
        {
            _i++;
            var obj = new JsonObject();
            var seen = new HashSet<string>(StringComparer.Ordinal);
            SkipWhitespace();
            if (Consume('}')) return obj;
            while (true)
            {
                var key = ReadKey();
                if (!seen.Add(key)) Fail("Duplicate key");
                Need(':');
                obj.Add(key, ReadValue(depth + 1));
                SkipWhitespace();
                if (Consume('}')) return obj;
                Need(',');
                SkipWhitespace();
                if (_i < text.Length && text[_i] == '}') Fail("Trailing comma");
            }
        }

        private JsonArray ReadArray(int depth)
        {
            _i++;
            var array = new JsonArray();
            SkipWhitespace();
            if (Consume(']')) return array;
            while (true)
            {
                array.Add(ReadValue(depth + 1));
                SkipWhitespace();
                if (Consume(']')) return array;
                Need(',');
                SkipWhitespace();
                if (_i < text.Length && text[_i] == ']') Fail("Trailing comma");
            }
        }

        private JsonArray ReadTable(int depth)
        {
            _i += 6;
            Need('(');
            SkipWhitespace();
            if (_i < text.Length && text[_i] == ')') Fail("Expected key");
            var keys = new List<string> { ReadKey() };
            while (true)
            {
                SkipWhitespace();
                if (!Consume(',')) break;
                keys.Add(ReadKey());
            }
            if (keys.Distinct(StringComparer.Ordinal).Count() != keys.Count) Fail("Duplicate column");
            Need(')');
            Need('[');
            SkipWhitespace();
            if (Consume(']')) return new JsonArray();

            var rows = new JsonArray();
            while (true)
            {
                var row = new JsonObject();
                for (var c = 0; c < keys.Count; c++)
                {
                    if (c > 0) Need('|');
                    row.Add(keys[c], ReadValue(depth + 2));
                }
                rows.Add(row);
                var newline = SkipWhitespace();
                if (Consume(']')) return rows;
                if (!newline) Fail("Expected newline between rows");
                if (_i >= text.Length) Fail("Expected ]");
            }
        }

        private string ReadKey()
        {
            SkipWhitespace();
            if (_i < text.Length && text[_i] == '"') return ReadString();
            if (_i >= text.Length || !IsIdentStart(text[_i])) Fail("Expected key");
            return ReadIdentifier();
        }

        private string ReadIdentifier()
        {
            var start = _i++;
            while (_i < text.Length && IsIdentPart(text[_i])) _i++;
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
        private JsonNode? FailNode(string message) { Fail(message); return null; }
        private string FailString(string message) { Fail(message); return string.Empty; }
        private char FailChar(string message) { Fail(message); return '\0'; }
        private double FailDouble(string message) { Fail(message); return 0; }
    }
}

public sealed class SxlParseException(string message, int offset) : FormatException($"{message} at offset {offset}")
{
    public int Offset { get; } = offset;
}
