# Sxl.Core

.NET parser, serializer, and JSON adapters for **SXL core 0.2**.

```csharp
using Sxl;

var value = SxlCodec.Parse("{name:Alice,active:true}");
var sxl = SxlCodec.Stringify(value);
var fromJson = SxlCodec.FromJson("{\"id\":1}");
var json = SxlCodec.ToJson("{id:1}");
```

The package uses `System.Text.Json.Nodes` for JSON-compatible values and has no third-party runtime dependencies. Parsing is data-only and never executes operations. See the [central specification](https://github.com/sxl-lang/sxl/blob/b02fdf9427463d3bdab18a4e2949e82ad5b361a6/spec/core.md) for the authoritative language definition.
