using Sxl;
using System.Text.Json;

internal static class ValueParserTests
{
    public static int Run(string path)
    {
        using var doc = JsonDocument.Parse(File.ReadAllText(path));
        var root = doc.RootElement;
        if (root.GetProperty("format").GetString() != "sxl-core-0.3-fixtures-1") throw new Exception("Fixture format mismatch");
        int passed = 0;
        foreach (var test in root.GetProperty("valid").EnumerateArray())
        {
            var actual = SxlCodec.ParseValue(test.GetProperty("sxl").GetString()!);
            var expected = SxlCodec.ParseValue(test.GetProperty("canonical").GetString()!);
            if (!actual.SemanticEquals(expected)) throw new Exception("Parser mismatch: " + test.GetProperty("name").GetString());
            passed++;
        }
        foreach (var test in root.GetProperty("invalid").EnumerateArray())
        {
            try { SxlCodec.ParseValue(test.GetProperty("sxl").GetString()!); throw new Exception("Accepted invalid: " + test.GetProperty("name").GetString()); }
            catch (SxlParseException) { passed++; }
        }
        var scalar = SxlCodec.ParseValue("@int(9007199254740993)");
        if (scalar.Kind != SxlValueKind.Integer || scalar.AsNative().Payload != "9007199254740993") throw new Exception("Exact integer lost");
        var array = SxlCodec.ParseValue("@array(decimal?)[1.20,null]").AsArray();
        if (array[0].Kind != SxlValueKind.Decimal || array[0].AsNative().Payload != "1.2" || array[1].Kind != SxlValueKind.Null) throw new Exception("Typed array mismatch");
        var row = SxlCodec.ParseValue("@table(a:int,b)[1|true]").AsArray()[0];
        if (!row.TryGetMember("a",out var a) || a!.Kind != SxlValueKind.Integer || !row.TryGetMember("b",out var b) || !b!.AsBoolean()) throw new Exception("Typed table mismatch");
        passed += 3;
        foreach (var (input, limits, name) in new[] {
            ("abc",new SxlParseLimits(MaxInputBytes:2),"MaxInputBytes"),
            ("[1]",new SxlParseLimits(MaxDepth:0),"MaxDepth"),
            ("@table(a)[1]",new SxlParseLimits(MaxNodes:2),"MaxNodes"),
            ("abc",new SxlParseLimits(MaxStringLength:2),"MaxStringLength"),
            ("@array(int)[1,2]",new SxlParseLimits(MaxArrayElements:1),"MaxArrayElements"),
            ("{a:1,b:2}",new SxlParseLimits(MaxObjectMembers:1),"MaxObjectMembers"),
            ("@table(a,b)[]",new SxlParseLimits(MaxTableColumns:1),"MaxTableColumns"),
            ("@table(a)[1\n2]",new SxlParseLimits(MaxTableRows:1),"MaxTableRows")
        }) {
            try { SxlCodec.ParseValue(input,limits); throw new Exception("Limit bypass: " + name); }
            catch (SxlResourceLimitException e) when (e.Limit == name) { passed++; }
        }
        try { SxlCodec.ParseValue("@decimal(1.000)",new SxlParseLimits(MaxExactNumberDigits:3)); throw new Exception("Exact digit limit bypass"); }
        catch (SxlExactNumberLimitException) { passed++; }
        return passed;
    }
}
