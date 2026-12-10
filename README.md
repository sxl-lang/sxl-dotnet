# SXL for .NET

[![CI](https://github.com/sxl-lang/sxl-dotnet/actions/workflows/ci.yml/badge.svg)](https://github.com/sxl-lang/sxl-dotnet/actions/workflows/ci.yml)

Independent .NET implementation of [Structured Exchange Language](https://github.com/sxl-lang/sxl). Sxl.Core targets .NET 8 and implements [SXL core 0.2](https://github.com/sxl-lang/sxl/blob/b02fdf9427463d3bdab18a4e2949e82ad5b361a6/spec/core.md). [Available on NuGet](https://www.nuget.org/packages/Sxl.Core/0.2.0).

[![NuGet](https://img.shields.io/nuget/v/Sxl.Core)](https://www.nuget.org/packages/Sxl.Core) [![Downloads](https://img.shields.io/nuget/dt/Sxl.Core)](https://www.nuget.org/packages/Sxl.Core)

## Installation

Install the published 0.2.0 release:

```sh
dotnet add package Sxl.Core --version 0.2.0
```

## Usage

```csharp
using Sxl;
var value = SxlCodec.Parse("{name:Alice,active:true}");
var sxl = SxlCodec.Stringify(value);
var json = SxlCodec.ToJson(sxl);
var fromJson = SxlCodec.FromJson(json);
```

Values use System.Text.Json.Nodes. Parsing never executes operations.

## Build and verify

Requires .NET 8 SDK or newer. Run from the repository root using PowerShell 7 (also available on Linux):

```powershell
Invoke-WebRequest -Uri "https://raw.githubusercontent.com/sxl-lang/sxl/b02fdf9427463d3bdab18a4e2949e82ad5b361a6/conformance/core-0.2.json" -OutFile core-0.2.json
dotnet build Sxl.Core.Tests/Sxl.Core.Tests.csproj --configuration Release
dotnet run --project Sxl.Core.Tests/Sxl.Core.Tests.csproj --configuration Release --no-build -- core-0.2.json
dotnet pack Sxl.Core/Sxl.Core.csproj --configuration Release --no-build --output artifacts/nuget
```

CI checks the same immutable upstream corpus revision on Windows and Linux. The central specification takes precedence over the fixtures. Package and specification versions are independent. Update the pinned revision in CI and documentation together when adopting a new corpus.

Migrated from [central repository PR #16](https://github.com/sxl-lang/sxl/pull/16). Apache-2.0 license.

## Releases

Version 0.2.0 was published through [GitHub Actions](https://github.com/sxl-lang/sxl-dotnet/actions/runs/48484298197). The public-package smoke workflow independently installs the published package. The first release, 0.1.0, was published through [GitHub Actions](https://github.com/sxl-lang/sxl-dotnet/actions/runs/48151971655).

Maintainers: configure a NuGet trusted publishing policy for owner `sxl-lang`, repository `sxl-dotnet`, workflow `publish.yml`, environment `release`, package pattern `Sxl.Core`, with new-package and new-version scopes. Create the GitHub release environment and set `NUGET_USER` to the NuGet profile username in Actions secrets. Restrict the environment to version tags and protect release tags against unauthorized creation or modification. Require reviewer approval where practical.

Update the project Version, merge through CI, then tag the reviewed main commit (e.g. `git tag vNEXT && git push origin vNEXT`). Replace vNEXT with the approved unpublished version tag. The tag must match the project version. Both Windows and Linux must pass conformance and packaging before the release job requests a temporary NuGet credential and pushes the Linux-built package and associated symbols. Pull requests and manual runs verify only; they cannot publish. A failed or partially successful upload requires inspecting NuGet before retrying; never overwrite or reuse an already published version.

When updating the conformance pin, update both CI and publish workflows and documentation together.

## Canonical encoding (0.2.0)

Version 0.2.0 introduces support for the optional [SXL Canonical Encoding Profile 1](https://github.com/sxl-lang/sxl/blob/f0fe1a8d3b02c7f3c71e6a8e2a00e351c31cea99/spec/canonical-1.md), identified as `sxl-core-0.2-canonical-1`. This is a separate profile of Core 0.2, not a new core grammar. Version 0.1.0 does not expose this API. Install the published 0.2.0 package.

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
