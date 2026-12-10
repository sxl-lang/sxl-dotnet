# SXL for .NET — Core 0.3 development

Independent .NET 8 implementation of [Core 0.3](https://github.com/sxl-lang/sxl/blob/2b853e92dbc6d73b286938827b3cdde097874c41/spec/core-0.3.md). This branch is unreleased; the published 0.2.0 package has a different API.

## Unified API (breaking change)

```csharp
using Sxl;
var value = SxlCodec.Parse("{id:@int(9007199254740993)}");
var sxl = SxlCodec.Stringify(value);
var canonical = SxlCodec.Canonicalize(value, SxlCodec.NativeCanonicalProfile);
var bytes = SxlCodec.CanonicalizeBytes(value, SxlCodec.NativeCanonicalProfile);
var json = SxlCodec.ToJson(value, SxlNativeJsonMode.String);
var imported = SxlCodec.FromJson(json);
```

All decoded values use immutable SxlValue, including explicit SxlValue.Null. No JsonNode codec or compatibility aliases remain. FromJson returns a value, ToJson accepts a value. JSON export rejects native values by default; explicit string projection loses native identity. JSON import never infers native types. Historical syntax and canonical profile remain supported; the historical canonical profile is the default and rejects native values. Structural and table options are independent. Resource limits are configurable within the supported depth ceiling; they are not a CPU or memory sandbox. Parsing never executes operations.
