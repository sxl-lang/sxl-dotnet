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

## Canonical encoding (unreleased)

The development implementation supports the optional [SXL Canonical Encoding Profile 1](https://github.com/sxl-lang/sxl/blob/f0fe1a8d3b02c7f3c71e6a8e2a00e351c31cea99/spec/canonical-1.md), identified as `sxl-core-0.2-canonical-1`. This is a separate profile of Core 0.2, not a new core grammar. The published 0.1.0 package does not expose this API.

```csharp
using Sxl;
using System.Text;

var value = SxlCodec.Parse("{z:1,a:2}");
string canonical = SxlCodec.Canonicalize(value); // {a:2,z:1}
byte[] bytes = new UTF8Encoding(false, true).GetBytes(canonical);
```

`Canonicalize(JsonNode? node)` returns canonical text, not a byte array. Encode it as UTF-8 without a BOM or appended newline. Object keys are sorted by ordinal UTF-16 code units; array order is retained; tables expand to ordinary arrays of objects. Bare identifiers and quoted strings follow the profile, including escaped unpaired surrogates and no Unicode normalization. Finite binary64 numbers use canonical decimal notation, preserving negative zero. Ordinary `Stringify` is unchanged.

For source documents, use `Parse` before canonicalizing so invalid syntax and duplicate keys are rejected. Prefer parsed SXL values when exact core fidelity matters. Host-created JsonNode values are subject to System.Text.Json conversion behavior; arbitrary precision, custom CLR values and JSON adapters are not guaranteed to preserve all core distinctions. The encoder converts numeric nodes to finite binary64 and uses .NET round-trip digits with normalized notation. It does not implement a separate ECMAScript runtime.

The expanded depth limit is 128. This implementation does not yet provide the TypeScript SDK's configurable byte, node or collection budgets; it allocates output strings and is not a hard memory or CPU sandbox. Apply external input and resource controls for untrusted workloads. Canonicalization is not authentication, authorization or execution.

The pinned candidate implementation passed 11,498 canonical vectors on each of Windows, Linux and macOS in the [central interoperability run](https://github.com/sxl-lang/sxl/actions/runs/48467958246), including numeric boundaries, seeded binary64 values and structured documents with reordered keys. Across .NET and the PowerShell adapter, the run recorded 68,988 exact UTF-8 comparisons. These finite tests are evidence of interoperability, not proof of correctness for all values. PowerShell is not an independent implementation.
