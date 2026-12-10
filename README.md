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

## Build and verify

Requires .NET 8 SDK or newer. Run from the repository root using PowerShell 7 (also available on Linux):

```powershell
Invoke-WebRequest -Uri "https://raw.githubusercontent.com/sxl-lang/sxl/b02fdf9427463d3bdab18a4e2949e82ad5b361a6/conformance/core-0.2.json" -OutFile core-0.2.json
Invoke-WebRequest -Uri "https://raw.githubusercontent.com/sxl-lang/sxl/2b853e92dbc6d73b286938827b3cdde097874c41/conformance/core-0.3.json" -OutFile core-0.3.json
dotnet build Sxl.Core.Tests/Sxl.Core.Tests.csproj --configuration Release
dotnet run --project Sxl.Core.Tests/Sxl.Core.Tests.csproj --configuration Release --no-build -- core-0.2.json core-0.3.json
dotnet pack Sxl.Core/Sxl.Core.csproj --configuration Release --no-build --output artifacts/nuget
```

CI checks the same immutable upstream corpus revision on Windows and Linux. The central specification takes precedence over the fixtures. Package and specification versions are independent. Update the pinned revision in CI and documentation together when adopting a new corpus.

Migrated from [central repository PR #16](https://github.com/sxl-lang/sxl/pull/16). Apache-2.0 license.

## Releases

Version 0.2.0 was published through [GitHub Actions](https://github.com/sxl-lang/sxl-dotnet/actions/runs/48484298197). The public-package smoke workflow independently installs the published package. The first release, 0.1.0, was published through [GitHub Actions](https://github.com/sxl-lang/sxl-dotnet/actions/runs/48151971655).

Maintainers: configure a NuGet trusted publishing policy for owner `sxl-lang`, repository `sxl-dotnet`, workflow `publish.yml`, environment `release`, package pattern `Sxl.Core`, with new-package and new-version scopes. Create the GitHub release environment and set `NUGET_USER` to the NuGet profile username in Actions secrets. Restrict the environment to version tags and protect release tags against unauthorized creation or modification. Require reviewer approval where practical.

Update the project Version, merge through CI, then tag the reviewed main commit (e.g. `git tag vNEXT && git push origin vNEXT`). Replace vNEXT with the approved unpublished version tag. The tag must match the project version. Both Windows and Linux must pass conformance and packaging before the release job requests a temporary NuGet credential and pushes the Linux-built package and associated symbols. Pull requests and manual runs verify only; they cannot publish. A failed or partially successful upload requires inspecting NuGet before retrying; never overwrite or reuse an already published version.

When updating the conformance pin, update both CI and publish workflows and documentation together.

