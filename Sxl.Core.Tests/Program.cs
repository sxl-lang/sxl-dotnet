using System.Text.Json;
using Sxl;

if (args.Length is < 1 or > 2) throw new ArgumentException("Pass conformance/core-0.2.json");
using var corpus = JsonDocument.Parse(File.ReadAllText(args[0]), new JsonDocumentOptions { MaxDepth = 256 });
var root = corpus.RootElement;
if (root.GetProperty("formatVersion").GetInt32() != 1) throw new Exception("Corpus format mismatch");
if (root.GetProperty("specVersion").GetString() != "0.2") throw new Exception("Spec version mismatch");
var passed = ValueTreeTests.Run() + ValueJsonTests.Run() + SecurityTests.Run() + DocumentationTests.Run();
if (args.Length == 2) passed += ValueParserTests.Run(args[1]) + ValueWriterTests.Run(args[1]) + ValueCanonicalTests.Run(args[1], args[0]);
foreach (var (kind, input, expected) in new[] {
    ("date", "2024-02-29", "2024-02-29"),
    ("timestamp", "2026-12-10T09:30:00.123456789-05:00", "2026-12-10T14:30:00.123456789Z"),
    ("timestamp", "2024-03-01T00:00:00+01:00", "2024-02-29T23:00:00Z"),
    ("int", "9007199254740993", "9007199254740993"),
    ("int", "-0", "0"),
    ("decimal", "-0.000", "0"),
    ("decimal", "0.0012300", "0.00123")
}) {
    var scalar = SxlNativeScalar.Parse(kind, input);
    if (scalar.Payload != expected || !scalar.Equals(SxlNativeScalar.Parse(kind, expected))) throw new Exception("Native scalar mismatch: " + input);
    passed++;
}
foreach (var (kind, input) in new[] {
    ("date", "1900-02-29"), ("timestamp", "0001-01-01T00:00:00+01:00"),
    ("timestamp", "2024-01-01T00:00:00-00:00"), ("timestamp", "2024-01-01T00:00:60Z"),
    ("int", "01"), ("decimal", "1e2"), ("decimal", "1.2\n")
}) {
    try { SxlNativeScalar.Parse(kind, input); throw new Exception("Invalid native scalar accepted: " + input); }
    catch (FormatException) { passed++; }
}
try { SxlNativeScalar.Parse("int", new string('9', 4097)); throw new Exception("Digit limit bypass"); }
catch (SxlExactNumberLimitException) { passed++; }


foreach (var test in root.GetProperty("valid").EnumerateArray())
{
    var id = test.GetProperty("id").GetString()!;
    var sxl = test.GetProperty("sxl").GetString()!;
    var expected = test.GetProperty("value");
    var actual = SxlCodec.Parse(sxl);
    AssertEquivalent(expected, actual, id);
    if (test.TryGetProperty("negativeZero", out var negativeZero) && negativeZero.GetBoolean())
    {
        var d = actual.AsNumber();
        if (BitConverter.DoubleToInt64Bits(d) != BitConverter.DoubleToInt64Bits(-0d)) throw new Exception(id + ": negative zero lost");
    }
    AssertEquivalent(expected, SxlCodec.Parse(SxlCodec.Stringify(actual)), id + " round-trip");
    AssertEquivalent(expected, SxlCodec.Parse(SxlCodec.Stringify(actual, new(Tables:false, Structural:false))), id + " no-tables");
    passed++;
}

foreach (var test in root.GetProperty("invalid").EnumerateArray())
{
    var id = test.GetProperty("id").GetString()!;
    try { SxlCodec.Parse(test.GetProperty("sxl").GetString()!); throw new Exception(id + ": invalid input accepted"); }
    catch (SxlParseException) { passed++; }
    catch (SxlResourceLimitException) { passed++; }
}

var jsonProbe = "{\"name\":\"Alice\",\"active\":true,\"items\":[1,2]}";
var converted = SxlCodec.FromJson(jsonProbe);
using var expectedJson = JsonDocument.Parse(jsonProbe);
AssertEquivalent(expectedJson.RootElement, converted, "FromJson");
using var backJson = JsonDocument.Parse(SxlCodec.ToJson(converted));
AssertJsonEquivalent(expectedJson.RootElement, backJson.RootElement, "ToJson");
passed += 2;
Console.WriteLine($"Sxl.Core spec {SxlCodec.SxlSpecVersion}: {passed} checks passed");

static void AssertEquivalent(JsonElement expected, SxlValue actual, string id)
{
    using var actualDoc = JsonDocument.Parse(SxlCodec.ToJson(actual), new JsonDocumentOptions { MaxDepth = 256 });
    AssertJsonEquivalent(expected, actualDoc.RootElement, id);
}

static void AssertJsonEquivalent(JsonElement expected, JsonElement actual, string id)
{
    if (expected.ValueKind != actual.ValueKind) throw new Exception($"{id}: kind {actual.ValueKind} != {expected.ValueKind}");
    switch (expected.ValueKind)
    {
        case JsonValueKind.Object:
            var ep = expected.EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
            var ap = actual.EnumerateObject().ToDictionary(p => p.Name, p => p.Value);
            if (!ep.Keys.ToHashSet().SetEquals(ap.Keys)) throw new Exception(id + ": object keys differ");
            foreach (var key in ep.Keys) AssertJsonEquivalent(ep[key], ap[key], id + "." + key);
            break;
        case JsonValueKind.Array:
            var ea = expected.EnumerateArray().ToArray();
            var aa = actual.EnumerateArray().ToArray();
            if (ea.Length != aa.Length) throw new Exception(id + ": array length differs");
            for (var i = 0; i < ea.Length; i++) AssertJsonEquivalent(ea[i], aa[i], id + "[" + i + "]");
            break;
        case JsonValueKind.Number:
            if (expected.GetDouble() != actual.GetDouble()) throw new Exception(id + ": numbers differ");
            break;
        case JsonValueKind.String:
            if (expected.GetString() != actual.GetString()) throw new Exception(id + ": strings differ");
            break;
        case JsonValueKind.True:
        case JsonValueKind.False:
            if (expected.GetBoolean() != actual.GetBoolean()) throw new Exception(id + ": booleans differ");
            break;
        case JsonValueKind.Null:
            break;
        default:
            throw new Exception(id + ": unsupported expected kind");
    }
}
