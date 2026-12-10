using Sxl;
using System.Text;
using System.Text.Json;

internal static class ValueCanonicalTests
{
    public static int Run(string path, string historicalPath)
    {
        int passed=0;
        void Check(bool ok,string name) { if(!ok) throw new Exception(name); passed++; }
        const string profile=SxlCodec.NativeCanonicalProfile;
        using var doc=JsonDocument.Parse(File.ReadAllText(path));
        foreach(var test in doc.RootElement.GetProperty("valid").EnumerateArray())
        {
            var name=test.GetProperty("name").GetString()!;
            var value=SxlCodec.ParseValue(test.GetProperty("sxl").GetString()!);
            var expected=test.GetProperty("canonical").GetString()!;
            var actual=SxlCodec.CanonicalizeValue(value,profile);
            Check(actual==expected,"Canonical text: "+name);
            Check(SxlCodec.CanonicalizeValueBytes(value,profile).SequenceEqual(Encoding.UTF8.GetBytes(expected)),"Canonical bytes: "+name);
            var reparsed=SxlCodec.ParseValue(actual);
            Check(value.SemanticEquals(reparsed),"Canonical semantics: "+name);
            Check(SxlCodec.CanonicalizeValue(reparsed,profile)==actual,"Canonical idempotence: "+name);
        }
        using var historical=JsonDocument.Parse(File.ReadAllText(historicalPath), new JsonDocumentOptions { MaxDepth = 256 });
        foreach(var test in historical.RootElement.GetProperty("valid").EnumerateArray())
        {
            var input=test.GetProperty("sxl").GetString()!;
            var v=SxlCodec.ParseValue(input);
            var old=SxlCodec.Canonicalize(SxlCodec.Parse(input));
            Check(SxlCodec.CanonicalizeValue(v)==old,"Historical compatibility: "+input);
            Check(SxlCodec.CanonicalizeValue(v,profile)==old,"Historical profile agreement: "+input);
        }
        var native=SxlCodec.ParseValue("{z:[@int(1)],a:null}");
        foreach(var p in new[]{SxlCodec.HistoricalCanonicalProfile,"unknown",""})
        {
            try { SxlCodec.CanonicalizeValue(native,p); throw new Exception("Profile accepted: "+p); }
            catch(SxlCanonicalProfileException e) when(e.Profile==p) { passed++; }
        }
        Check(SxlCodec.CanonicalizeValue(native,profile)=="{a:null,z:[@int(1)]}","Recursive ordering");
        Check(SxlCodec.CanonicalizeValue(SxlCodec.ParseValue("@array(int?)[1,null,2]"),profile)=="[@int(1),null,@int(2)]","Expansion");
        Check(SxlCodec.CanonicalizeValue(SxlValue.Number(-0d),profile)=="-0","Negative zero");
        Check(SxlCodec.CanonicalizeValue(SxlValue.String("\ud800"),profile)=="\"\\ud800\"","Unpaired surrogate");
        var bytes=SxlCodec.CanonicalizeValueBytes(native,profile);
        Check(SxlCodec.CanonicalizeValueBytes(native,profile,maxOutputBytes:bytes.Length).SequenceEqual(bytes),"Exact byte limit");
        try { SxlCodec.CanonicalizeValue(native,profile,maxOutputBytes:bytes.Length-1); throw new Exception("Output limit bypass"); }
        catch(SxlResourceLimitException e) when(e.Limit=="MaxOutputBytes") { passed++; }
        try { SxlCodec.CanonicalizeValue(native,profile,new(MaxNodes:2)); throw new Exception("Node limit bypass"); }
        catch(SxlResourceLimitException e) when(e.Limit=="MaxNodes") { passed++; }
        return passed;
    }
}
