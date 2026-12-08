# SXL for .NET

[![CI](https://github.com/sxl-lang/sxl-dotnet/actions/workflows/ci.yml/badge.svg)](https://github.com/sxl-lang/sxl-dotnet/actions/workflows/ci.yml)

Independent .NET implementation of [Structured Exchange Language](https://github.com/sxl-lang/sxl). Sxl.Core 0.1.0 targets .NET 8 and implements [SXL core 0.2](https://github.com/sxl-lang/sxl/blob/b02fdf9427463d3bdab18a4e2949e82ad5b361a6/spec/core.md). Package publication is pending.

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
