using Sxl;
using System.Text.Json;
foreach(var line in File.ReadLines(args[0]))
{
    using var doc=JsonDocument.Parse(line);
    var q=doc.RootElement;
    var id=q.GetProperty("id").GetString();
    var input=q.GetProperty("sxl").GetString()!;
    var limits=q.TryGetProperty("limits",out var l)?JsonSerializer.Deserialize<SxlParseLimits>(l.GetRawText(),new JsonSerializerOptions{PropertyNameCaseInsensitive=true}):null;
    object result;
    try {
        var v=SxlCodec.Parse(input,limits);
        result=new {id,status="ok",canonical=SxlCodec.Canonicalize(v,SxlCodec.NativeCanonicalProfile),wires=new[]{SxlCodec.Stringify(v),SxlCodec.Stringify(v,new(Tables:false,Structural:false)),SxlCodec.Stringify(v,new(Tables:false)),SxlCodec.Stringify(v,new(Structural:false))}};
    }
    catch(SxlParseException) { result=new{id,status="syntax"}; }
    catch(SxlResourceLimitException e) { result=new{id,status="limit",limit=char.ToLowerInvariant(e.Limit[0])+e.Limit[1..]}; }
    catch(SxlExactNumberLimitException) { result=new{id,status="limit",limit="maxExactNumberDigits"}; }
    Console.WriteLine(JsonSerializer.Serialize(result));
}
