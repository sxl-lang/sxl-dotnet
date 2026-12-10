using Sxl;
using System.Text.Json;

internal static class ValueJsonTests
{
    public static int Run()
    {
        int passed=0;
        void Check(bool ok,string name) { if(!ok) throw new Exception(name); passed++; }
        void Reject(string input,string pointer,string kind)
        {
            try { SxlCodec.ToJsonValue(SxlCodec.ParseValue(input)); throw new Exception("Native export accepted"); }
            catch(SxlNativeJsonException e) when(e.Pointer==pointer && e.Kind==kind) { passed++; }
        }
        Reject("@int(9007199254740993)","","int");
        Reject("{a:[null,@decimal(1.20)]}","/a/1","decimal");
        Reject("{\"a~/b\":@date(\"2024-02-29\")}","/a~0~1b","date");
        Reject("@table(t:timestamp)[2024-01-01T00:00:00Z]","/0/t","timestamp");
        Reject("{z:@int(1),a:@decimal(2)}","/z","int");
        Reject("{\"\":@int(1)}","/","int");
        var native=SxlCodec.ParseValue("[@int(9007199254740993),@decimal(1.2300),@date(\"2024-02-29\"),@timestamp(\"2024-01-01T01:00:00.100+01:00\"),null]");
        var json=SxlCodec.ToJsonValue(native,SxlNativeJsonMode.String);
        Check(json=="[\"9007199254740993\",\"1.23\",\"2024-02-29\",\"2024-01-01T00:00:00.1Z\",null]","Projection");
        Check(SxlCodec.FromJsonValue(json).AsArray()[0].Kind==SxlValueKind.String,"Projection loses native identity");
        var historical=SxlCodec.FromJsonValue("{\"tag\":\"@int(1)\",\"kind\":\"int\",\"value\":\"1\",\"n\":-0,\"a\":[true,null,1.5]}");
        Check(historical.TryGetMember("tag",out var tag)&&tag!.Kind==SxlValueKind.String,"No tag inference");
        Check(historical.TryGetMember("n",out var n)&&BitConverter.DoubleToInt64Bits(n!.AsNumber())<0,"Negative zero");
        Check(historical.SemanticEquals(SxlCodec.FromJsonValue(SxlCodec.ToJsonValue(historical))),"Historical roundtrip");
        foreach(var input in new[]{"{ \"a\":1,\"\\u0061\":2}","[1,]","/*x*/1","1e999","@int(1)","true false"})
        {
            try { SxlCodec.FromJsonValue(input); throw new Exception("Invalid JSON accepted: "+input); }
            catch(JsonException) { passed++; }
        }
        void Limit(Action action,string name)
        {
            try { action(); throw new Exception("Limit bypass: "+name); }
            catch(SxlResourceLimitException e) when(e.Limit==name) { passed++; }
        }
        Limit(()=>SxlCodec.FromJsonValue("[1]",new(MaxDepth:0)),"MaxDepth");
        Limit(()=>SxlCodec.FromJsonValue("[1]",new(MaxNodes:1)),"MaxNodes");
        Limit(()=>SxlCodec.FromJsonValue("[1]",new(MaxArrayElements:0)),"MaxArrayElements");
        Limit(()=>SxlCodec.FromJsonValue("{\"a\":1}",new(MaxObjectMembers:0)),"MaxObjectMembers");
        Limit(()=>SxlCodec.FromJsonValue("\"é\"",new(MaxInputBytes:3)),"MaxInputBytes");
        Limit(()=>SxlCodec.FromJsonValue("\"abc\"",new(MaxStringLength:2)),"MaxStringLength");
        Limit(()=>SxlCodec.ToJsonValue(SxlValue.String("é"),maxOutputBytes:3),"MaxOutputBytes");
        Limit(()=>SxlCodec.ToJsonValue(native,SxlNativeJsonMode.String,new(MaxExactNumberDigits:2)),"MaxExactNumberDigits");
        Check(SxlCodec.ToJsonValue(SxlValue.String("é"),maxOutputBytes:4)=="\"é\"","UTF8 boundary");
        return passed;
    }
}
