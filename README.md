# SXL for .NET

[![CI](https://github.com/sxl-lang/sxl-dotnet/actions/workflows/ci.yml/badge.svg)](https://github.com/sxl-lang/sxl-dotnet/actions/workflows/ci.yml)

Independent .NET implementation of [Structured Exchange Language](https://github.com/sxl-lang/sxl). Sxl.Core 0.1.0 targets .NET 8 and implements [SXL core 0.2](https://github.com/sxl-lang/sxl/blob/b02fdf9427463d3bdab18a4e2949e82ad5b361a6/spec/core.md). [Available on NuGet](https://www.nuget.org/packages/Sxl.Core/0.1.0).

[![NuGet](https://img.shields.io/nuget/v/Sxl.Core)](https://www.nuget.org/packages/Sxl.Core) [![Downloads](https://img.shields.io/nuget/dt/Sxl.Core)](https://www.nuget.org/packages/Sxl.Core)

## Installation

```sh
dotnet add package Sxl.Core --version 0.1.0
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

The first release, 0.1.0, was published through [GitHub Actions](https://github.com/sxl-lang/sxl-dotnet/actions/runs/48151971655).

Maintainers: configure a NuGet trusted publishing policy for owner `sxl-lang`, repository `sxl-dotnet`, workflow `publish.yml`, environment `release`, package pattern `Sxl.Core`, with new-package and new-version scopes. Create the GitHub release environment and set `NUGET_USER` to the NuGet profile username in Actions secrets. Restrict the environment to version tags and protect release tags against unauthorized creation or modification. Require reviewer approval where practical.

Update the project Version, merge through CI, then tag the reviewed main commit (e.g. `git tag v0.1.0 && git push origin v0.1.0`). The tag must match the project version. Both Windows and Linux must pass conformance and packaging before the release job requests a temporary NuGet credential and pushes the Linux-built package and associated symbols. Pull requests and manual runs verify only; they cannot publish. A failed or partially successful upload requires inspecting NuGet before retrying; never overwrite or reuse an already published version.

When updating the conformance pin, update both CI and publish workflows and documentation together.
