using Sxl;
using System.Text;
using System.Text.Json;

internal static class ValueWriterTests
{
    public static int Run(string path)
    {
        int passed=0;
        void Check(bool ok,string name) { if(!ok) throw new Exception(name); passed++; }
        void Wire(string input,string expected,SxlWriteOptions? options=null)
        {
            var v=SxlCodec.ParseValue(input);
            var actual=SxlCodec.StringifyValue(v,options);
            Check(actual==expected,"Wire mismatch: "+actual+" != "+expected);
            Check(v.SemanticEquals(SxlCodec.ParseValue(actual)),"Roundtrip: "+input);
        }
        Wire("[@int(1),@int(2)]","@array(int)[1,2]");
        Wire("[@int(1),null,@int(2)]","[@int(1),null,@int(2)]");
        Wire("[@int(1)]","[@int(1)]");
        Wire("[@int(1),@decimal(2)]","[@int(1),@decimal(2)]");
        Wire("@array(int?)[null,null]","[null,null]");
        Wire("@array(int)[]","[]");
        Wire("@array(int)[1,2]","[@int(1),@int(2)]",new(Structural:false));
        Wire("@array(int)[1,2]","@array(int)[1,2]",new(Tables:false));
        Wire("@table(a:int,b:decimal?,c)[1|2.0|true\n2|null|false]","@table(a:int,b:decimal?,c)[\n1|2|true\n2|null|false\n]");
        Wire("@table(a:int)[1]","@table(a)[\n@int(1)\n]",new(Structural:false));
        Wire("@table(a:int)[1]","[{a:@int(1)}]",new(Tables:false));
        Wire("@table(a:int?)[1\nnull]", "@table(a)[\n@int(1)\nnull\n]");
        using var doc=JsonDocument.Parse(File.ReadAllText(path));
        foreach(var test in doc.RootElement.GetProperty("valid").EnumerateArray())
        {
            var v=SxlCodec.ParseValue(test.GetProperty("sxl").GetString()!);
            foreach(var options in new[]{new SxlWriteOptions(),new SxlWriteOptions(Structural:false),new SxlWriteOptions(Tables:false),new SxlWriteOptions(Tables:false,Structural:false)})
                Check(v.SemanticEquals(SxlCodec.ParseValue(SxlCodec.StringifyValue(v,options))),"Fixture roundtrip: "+test.GetProperty("name").GetString());
        }
        var unicode=SxlValue.String("é");
        var bytes=Encoding.UTF8.GetByteCount(SxlCodec.StringifyValue(unicode));
        Check(SxlCodec.StringifyValue(unicode,new(MaxOutputBytes:bytes))=="\"é\"","UTF8 boundary");
        void Limit(SxlValue value,SxlWriteOptions options,string name)
        {
            try { SxlCodec.StringifyValue(value,options); throw new Exception("Limit bypass: "+name); }
            catch(SxlResourceLimitException e) when(e.Limit==name) { passed++; }
        }
        Limit(unicode,new(MaxOutputBytes:bytes-1),"MaxOutputBytes");
        Limit(SxlCodec.ParseValue("@int(123)"),new(Limits:new(MaxExactNumberDigits:2)),"MaxExactNumberDigits");
        Limit(SxlCodec.ParseValue("@table(a:int)[1]"),new(Limits:new(MaxNodes:2)),"MaxNodes");
        Limit(SxlCodec.ParseValue("@table(a:int)[1]"),new(Limits:new(MaxDepth:1)),"MaxDepth");
        Limit(SxlCodec.ParseValue("@array(int)[1,2]"),new(Limits:new(MaxArrayElements:1)),"MaxArrayElements");
        return passed;
    }
}
