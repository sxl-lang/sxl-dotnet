using Sxl;
using System.Text;
using System.Numerics;

internal static class DocumentationTests
{
    public static int Run()
    {
        var value = SxlCodec.Parse("{id:@int(9007199254740993)}");
        var sxl = SxlCodec.Stringify(value);
        var canonical = SxlCodec.Canonicalize(value, SxlCodec.NativeCanonicalProfile);
        var bytes = SxlCodec.CanonicalizeBytes(value, SxlCodec.NativeCanonicalProfile);
        var json = SxlCodec.ToJson(value, SxlNativeJsonMode.String);
        var imported = SxlCodec.FromJson(json);
        if (!value.SemanticEquals(SxlCodec.Parse(sxl))) throw new Exception("README roundtrip");
        if (canonical != "{id:@int(9007199254740993)}" || !bytes.SequenceEqual(Encoding.UTF8.GetBytes(canonical))) throw new Exception("README canonical");
        if (json != "{\"id\":\"9007199254740993\"}" || imported.SemanticEquals(value)) throw new Exception("README lossy projection");
        var exact = SxlValue.Native(SxlNativeScalar.Parse("decimal", "123.4500"));
        var scalar = exact.AsNative();
        if (scalar.Payload != "123.45" || scalar.Coefficient != new BigInteger(12345) || scalar.Scale != 2) throw new Exception("README decimal");
        return 4;
    }
}
