using Sxl;
using System.Text.Json;

internal static class SecurityTests
{
    public static int Run()
    {
        int passed=0;
        void Check(bool ok,string name) { if(!ok) throw new Exception(name); passed++; }
        void Limit(Action action,string name)
        {
            try { action(); throw new Exception("Limit bypass: "+name); }
            catch(SxlResourceLimitException e) when(e.Limit==name) { passed++; }
        }
        var zero=new SxlParseLimits(MaxStringLength:0);
        Check(SxlCodec.Parse("true",zero).AsBoolean(),"Boolean not a string");
        Check(SxlCodec.Parse("@int(1)",zero).Kind==SxlValueKind.Integer,"Tag not a string");
        Check(SxlCodec.Parse("@array(int?)[null,1]",zero).AsArray().Count==2,"Declaration not a string");
        foreach(var input in new[]{"@int("+new string('9',100000)+")","@array(decimal)[0."+new string('0',100000)+"]"})
        {
            try { SxlCodec.Parse(input); throw new Exception("Oversized exact number accepted"); }
            catch(SxlExactNumberLimitException) { passed++; }
        }
        foreach(var input in new[]{"@date(\""+new string('1',100000)+"\")","@array(timestamp)["+new string('1',100000)+"]","\"\\u00xz\"","@table(a:int)[1|2]"})
        {
            try { SxlCodec.Parse(input); throw new Exception("Malformed input accepted"); }
            catch(SxlParseException) { passed++; }
        }
        var deep=new string('[',129)+"0"+new string(']',129);
        Limit(()=>SxlCodec.Parse(deep),"MaxDepth");
        Limit(()=>SxlCodec.FromJson(deep),"MaxDepth");
        Limit(()=>SxlCodec.FromJson("["+string.Join(",",Enumerable.Repeat("0",10000))+"]",new(MaxNodes:5)),"MaxNodes");
        var row=SxlValue.Object(Enumerable.Range(0,100).Select(i=>new KeyValuePair<string,SxlValue>("k"+i,SxlValue.Null)));
        var shared=SxlValue.Array(Enumerable.Repeat(row,1000));
        Limit(()=>SxlCodec.Stringify(shared,new(Limits:new(MaxNodes:2000))),"MaxNodes");
        Limit(()=>SxlCodec.Canonicalize(shared,limits:new(MaxNodes:2000)),"MaxNodes");
        Limit(()=>SxlCodec.ToJson(shared,limits:new(MaxNodes:2000)),"MaxNodes");
        foreach(var input in new[]{"\"\\ud800\"","\"\ud800\""})
        {
            try { SxlCodec.FromJson(input); throw new Exception("Invalid JSON Unicode accepted"); }
            catch(JsonException) { passed++; }
        }
        Check(SxlCodec.Parse("\"\\ud800\"").AsString()=="\ud800","SXL surrogate semantics retained");
        var methods=typeof(SxlCodec).GetMethods(System.Reflection.BindingFlags.Public|System.Reflection.BindingFlags.Static|System.Reflection.BindingFlags.DeclaredOnly);
        Check(methods.Select(m=>m.Name).OrderBy(x=>x).SequenceEqual(new[]{"Canonicalize","CanonicalizeBytes","FromJson","Parse","Stringify","ToJson"}),"Unified API surface");
        var rng=new Random(30203);
        SxlValue Generate(int depth)
        {
            int k=rng.Next(depth==0?8:10);
            return k switch {
                0=>SxlValue.Null,1=>SxlValue.Boolean(rng.Next(2)==0),
                2=>SxlValue.Number(rng.NextDouble()*1000-500),
                3=>SxlValue.String(new[]{"null","a|b","é","😀","a\nb","\ud800"}[rng.Next(6)]),
                4=>SxlValue.Native(SxlNativeScalar.Parse("int",rng.NextInt64().ToString(System.Globalization.CultureInfo.InvariantCulture))),
                5=>SxlValue.Native(SxlNativeScalar.Parse("decimal","0."+rng.Next(100000).ToString(System.Globalization.CultureInfo.InvariantCulture))),
                6=>SxlValue.Native(SxlNativeScalar.Parse("date","2024-02-29")),
                7=>SxlValue.Native(SxlNativeScalar.Parse("timestamp","2024-01-01T01:00:00.123456789+01:00")),
                8=>SxlValue.Array(Enumerable.Range(0,rng.Next(5)).Select(_=>Generate(depth-1))),
                _=>SxlValue.Object(Enumerable.Range(0,rng.Next(5)).Select(i=>new KeyValuePair<string,SxlValue>("k/"+i,Generate(depth-1))))
            };
        }
        for(int i=0;i<500;i++)
        {
            var v=Generate(4);
            Check(v.SemanticEquals(SxlCodec.Parse(SxlCodec.Stringify(v))),"Seeded structural roundtrip "+i);
            Check(v.SemanticEquals(SxlCodec.Parse(SxlCodec.Stringify(v,new(Tables:false,Structural:false)))),"Seeded inline roundtrip "+i);
            var c=SxlCodec.Canonicalize(v,SxlCodec.NativeCanonicalProfile);
            Check(c==SxlCodec.Canonicalize(SxlCodec.Parse(c),SxlCodec.NativeCanonicalProfile),"Seeded canonical idempotence "+i);
        }
        return passed;
    }
}
