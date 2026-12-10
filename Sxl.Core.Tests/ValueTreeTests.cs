using Sxl;

internal static class ValueTreeTests
{
    public static int Run()
    {
        int passed = 0;
        void Check(bool condition, string name) { if (!condition) throw new Exception(name); passed++; }
        void Reject<T>(Action action) where T : Exception
        {
            try { action(); } catch (T) { passed++; return; }
            throw new Exception("Expected " + typeof(T).Name);
        }
        static KeyValuePair<string,SxlValue> M(string key, SxlValue value) => new(key,value);
        var integer = SxlValue.Native(SxlNativeScalar.Parse("int","9007199254740993"));
        var dec = SxlValue.Native(SxlNativeScalar.Parse("decimal","1.00"));
        var date = SxlValue.Native(SxlNativeScalar.Parse("date","2024-02-29"));
        var timestamp = SxlValue.Native(SxlNativeScalar.Parse("timestamp","2024-02-29T12:00:00.123456789Z"));
        var input = new[] { integer, dec, date, timestamp, SxlValue.Null, SxlValue.Boolean(true), SxlValue.Number(-0d), SxlValue.String("null") };
        var array = SxlValue.Array(input);
        input[0] = SxlValue.Null;
        Check(ReferenceEquals(array.AsArray()[0],integer),"Array snapshot");
        Reject<NotSupportedException>(() => ((IList<SxlValue>)array.AsArray())[0] = SxlValue.Null);
        var members = new List<KeyValuePair<string,SxlValue>> { M("z",array), M("a",date), M("__proto__",SxlValue.Null) };
        var obj = SxlValue.Object(members);
        var reversed = SxlValue.Object(members.AsEnumerable().Reverse());
        members.Clear();
        Check(obj.AsObject().Count == 3 && obj.AsObject()[0].Key == "z","Object snapshot and order");
        Reject<NotSupportedException>(() => ((IList<KeyValuePair<string,SxlValue>>)obj.AsObject()).Clear());
        Check(obj.SemanticEquals(reversed),"Object semantic order independence");
        Check(obj.TryGetMember("__proto__",out var v) && ReferenceEquals(v,SxlValue.Null),"Explicit null");
        Check(!obj.TryGetMember("missing",out _),"Missing member");
        Check(integer.Kind == SxlValueKind.Integer && dec.Kind == SxlValueKind.Decimal && date.Kind == SxlValueKind.Date && timestamp.Kind == SxlValueKind.Timestamp,"Native kinds");
        Check(!dec.SemanticEquals(SxlValue.Native(SxlNativeScalar.Parse("int","1"))),"Decimal distinct from integer");
        Check(!dec.SemanticEquals(SxlValue.Number(1)),"Decimal distinct from binary64");
        Check(!integer.SemanticEquals(SxlValue.String(integer.AsNative().Payload)),"Native distinct from string");
        Check(!SxlValue.Number(-0d).SemanticEquals(SxlValue.Number(0d)),"Signed zero");
        Check(!SxlValue.Array(new[]{date,dec}).SemanticEquals(SxlValue.Array(new[]{dec,date})),"Array order");
        Check(SxlValue.Native(SxlNativeScalar.Parse("decimal","1.000")).SemanticEquals(dec),"Decimal normalization");
        Check(!obj.SemanticEquals(null),"Host null is not SXL null");
        Reject<ArgumentException>(() => SxlValue.Object(new[]{M("a",date),M("a",dec)}));
        Reject<ArgumentNullException>(() => SxlValue.Array(new SxlValue[]{null!}));
        Reject<ArgumentNullException>(() => SxlValue.Object(new[]{M("a",null!)}));
        Reject<ArgumentNullException>(() => SxlValue.Object(new[]{M(null!,date)}));
        Reject<ArgumentOutOfRangeException>(() => SxlValue.Number(double.NaN));
        Reject<ArgumentOutOfRangeException>(() => SxlValue.Number(double.PositiveInfinity));
        Reject<InvalidOperationException>(() => date.AsString());
        Reject<InvalidOperationException>(() => SxlValue.Null.AsNative());
        var a = SxlValue.Null; var b = SxlValue.Null;
        for (int i=0;i<1000;i++) { a=SxlValue.Array(new[]{a,a}); b=SxlValue.Array(new[]{b,b}); }
        Check(a.SemanticEquals(b),"Iterative shared-subtree comparison");
        return passed;
    }
}
