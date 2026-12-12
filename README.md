# SXL for .NET — Core 0.3

Independent .NET 8 implementation of [Core 0.3](https://github.com/sxl-lang/sxl/blob/9d9ffb9158f37a75793d0b58e81ef356cbae946d/spec/core-0.3.md). Package version 0.3.0 targets Core 0.3. The previous 0.2.0 package has a different API. Install the [published 0.3.0 package](https://www.nuget.org/packages/Sxl.Core/0.3.0): `dotnet add package Sxl.Core --version 0.3.0`.

For other implementations, the language roadmap and research, see the [central SXL repository](https://github.com/sxl-lang/sxl). This repository maintains the independent .NET SDK and NuGet package.

## Unified API (breaking change)

```csharp
using Sxl;
var value = SxlCodec.Parse("{id:@int(9007199254740993)}");
var sxl = SxlCodec.Stringify(value);
var canonical = SxlCodec.Canonicalize(value, SxlCodec.NativeCanonicalProfile);
var bytes = SxlCodec.CanonicalizeBytes(value, SxlCodec.NativeCanonicalProfile);
var json = SxlCodec.ToJson(value, SxlNativeJsonMode.String);
var imported = SxlCodec.FromJson(json); // id is now a string, not a native integer
```

All decoded values use immutable SxlValue, including explicit SxlValue.Null. No JsonNode codec or compatibility aliases remain. FromJson returns a value, ToJson accepts a value. JSON export rejects native values by default; explicit string projection loses native identity. JSON import never infers native types. Historical syntax and canonical profile remain supported; the historical canonical profile is the default and rejects native values. Structural and table options are independent. Resource limits are configurable within the supported depth ceiling; they are not a CPU or memory sandbox. Parsing never executes operations.


## API reference

The examples target the published 0.3.0 API. Expanded XML API documentation was added to main after publication in [PR #13](https://github.com/sxl-lang/sxl-dotnet/pull/13); source-built package inclusion was verified on Windows and Linux. The existing public NuGet artifact has not been replaced.

| Method | Result |
| --- | --- |
| `Parse(string, SxlParseLimits? = null)` | Immutable SxlValue tree |
| `Stringify(SxlValue, SxlWriteOptions? = null)` | SXL text |
| `Canonicalize(SxlValue, string profile = HistoricalCanonicalProfile, SxlParseLimits? limits = null, int maxOutputBytes = 16777216)` | Canonical text |
| `CanonicalizeBytes(...)` | Canonical UTF-8 bytes without BOM |
| `FromJson(string, SxlParseLimits? = null)` | Ordinary SxlValue tree |
| `ToJson(SxlValue, SxlNativeJsonMode native = Reject, SxlParseLimits? limits = null, int maxOutputBytes = 16777216)` | JSON text |

### Value model

SxlValueKind distinguishes Null, Boolean, Number (finite binary64), String, Array, Object, Date, Timestamp, Integer and Decimal. Construct values with SxlValue.Null, Boolean, Number, String, Array, Object and Native. Collections are immutable snapshots; objects retain insertion order and reject duplicate ordinal keys. Use AsBoolean, AsNumber, AsString, AsArray, AsObject, AsNative and TryGetMember to inspect values. SemanticEquals compares object members independently of order and distinguishes signed binary64 zero and native types.

```csharp
var exact = SxlValue.Native(SxlNativeScalar.Parse("decimal", "123.4500"));
var scalar = exact.AsNative();
Console.WriteLine(scalar.Payload); // 123.45
Console.WriteLine(scalar.Coefficient); // 12345 (BigInteger)
Console.WriteLine(scalar.Scale); // 2
```

Native scalar kinds are date, timestamp, int and decimal. Temporal payloads are normalized strings; timestamps normalize to UTC and preserve up to nine fractional digits. Integer and decimal coefficients are arbitrary precision within the configured digit budget.

### Encoding and canonical profiles

SxlWriteOptions defaults to Tables=true and Structural=true. Disable both for ordinary arrays/objects and inline native tags. Structural declarations are selected only when they reduce encoded size. Canonical output expands tables and typed arrays, sorts object keys ordinally and emits inline native tags under the explicit native profile.

- HistoricalCanonicalProfile: sxl-core-0.2-canonical-1 (default; rejects native values).
- NativeCanonicalProfile: sxl-core-0.3-canonical-1.

Do not substitute ordinary Stringify output for canonical bytes in signatures or hashes.

### Resource policy

| Limit | Default |
| --- | ---: |
| MaxInputBytes | 16777216 |
| MaxOutputBytes (writer/export option) | 16777216 |
| MaxDepth | 128 |
| MaxNodes | 1000000 |
| MaxStringLength (UTF-16 code units) | 1048576 |
| MaxArrayElements | 100000 |
| MaxObjectMembers | 10000 |
| MaxTableRows | 100000 |
| MaxTableColumns | 1024 |
| MaxExactNumberDigits | 4096 |

Root depth is zero; table rows and cells count as expanded nodes. Exact-number input counts lexical digits, while output counts normalized digits. Limits must be nonnegative; the current recursive implementation caps configured depth at 128. JSON import uses incremental token traversal over a bounded UTF-8 buffer. Limits are not a hard CPU or memory sandbox.

### Errors and JSON boundaries

SxlParseException reports invalid SXL syntax; SxlResourceLimitException exposes the exceeded Limit; SxlExactNumberLimitException reports the exact-number digit limit during native parsing. Invalid options throw argument exceptions. SxlCanonicalProfileException reports unsupported profile use. SxlNativeJsonException exposes Pointer (JSON Pointer) and Kind when strict JSON export encounters a native value. Invalid JSON raises System.Text.Json.JsonException, including duplicate keys and malformed Unicode. Strict JSON import rejects isolated Unicode surrogates in keys and values under the shared TypeScript/.NET policy; historical SXL escaped surrogate semantics remain unchanged.

### Migration from 0.2

Replace JsonNode access with SxlValue accessors and explicit SxlValue.Null. Replace JsonNode.DeepEquals with SemanticEquals. FromJson now returns a tree rather than SXL text; call Stringify explicitly when needed. ToJson now accepts a tree rather than SXL text; call Parse explicitly when needed. No compatibility aliases are provided. Historical grammar and canonical profile remain supported.

## Build and verify

Requires .NET 8 SDK or newer. Run from the repository root using PowerShell 7 (also available on Linux):

```powershell
Invoke-WebRequest -Uri "https://raw.githubusercontent.com/sxl-lang/sxl/b02fdf9427463d3bdab18a4e2949e82ad5b361a6/conformance/core-0.2.json" -OutFile core-0.2.json
Invoke-WebRequest -Uri "https://raw.githubusercontent.com/sxl-lang/sxl/2b853e92dbc6d73b286938827b3cdde097874c41/conformance/core-0.3.json" -OutFile core-0.3.json
dotnet build Sxl.Core.Tests/Sxl.Core.Tests.csproj --configuration Release
dotnet run --project Sxl.Core.Tests/Sxl.Core.Tests.csproj --configuration Release --no-build -- core-0.2.json core-0.3.json
dotnet pack Sxl.Core/Sxl.Core.csproj --configuration Release --no-build --output artifacts/nuget
```

CI checks the immutable historical and native corpus revisions shown above on Windows and Linux. The specification link above includes the later PR41 Unicode policy; the fixture pins intentionally remain unchanged. Release verification additionally fetches shared JSON Unicode vectors at `d04b46c33c1745a4ee38c62b5f4cfcc538cb0037` and exercises them in a clean candidate-package consumer. The central specification takes precedence over the fixtures. Package and specification versions are independent. Update the pinned revision in CI and documentation together when adopting a new corpus.

Migrated from [central repository PR #16](https://github.com/sxl-lang/sxl/pull/16). Apache-2.0 license.

## Releases

Version 0.3.0 was published through [GitHub Actions](https://github.com/sxl-lang/sxl-dotnet/actions/runs/48650347085). The [public-package smoke workflow](https://github.com/sxl-lang/sxl-dotnet/actions/runs/48658255109) passed clean-project installation on Windows and Linux.

Version 0.2.0 was published through [GitHub Actions](https://github.com/sxl-lang/sxl-dotnet/actions/runs/48484298197). The public-package smoke workflow independently installs the published package. The first release, 0.1.0, was published through [GitHub Actions](https://github.com/sxl-lang/sxl-dotnet/actions/runs/48151971655).

Maintainers: configure a NuGet trusted publishing policy for owner `sxl-lang`, repository `sxl-dotnet`, workflow `publish.yml`, environment `release`, package pattern `Sxl.Core`, with new-package and new-version scopes. Create the GitHub release environment and set `NUGET_USER` to the NuGet profile username in Actions secrets. Restrict the environment to version tags and protect release tags against unauthorized creation or modification. Require reviewer approval where practical.

After explicit owner approval of a new release, update the project Version, merge through CI, then tag the reviewed main commit (e.g. `git tag vNEXT && git push origin vNEXT`). Replace vNEXT with the approved unpublished version tag. The tag must match the project version. Both Windows and Linux must pass conformance and packaging before the release job requests a temporary NuGet credential and pushes the Linux-built package and associated symbols. Pull requests and manual runs verify only; they cannot publish. A failed or partially successful upload requires inspecting NuGet before retrying; never overwrite or reuse an already published version.

When updating the conformance pin, update both CI and publish workflows and documentation together.

