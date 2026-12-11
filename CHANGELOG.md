# Changelog

## Unreleased

- Complete public API XML documentation and verify its inclusion in source-built NuGet packages (PR #13). The published 0.3.0 artifact is unchanged.

## 0.3.0 — Core 0.3 (published)

- Breaking: consolidate all codec methods on SxlValue; remove JsonNode codec and temporary Value-suffixed APIs.
- Native scalars, structural encoding, explicit canonical profiles and strict JSON projection.

- Bounded native parsing and structural candidate inspection, incremental JSON import, adversarial regression tests and seeded round trips.
- Independent TypeScript/.NET differential verification: 26,334 checks across Windows and Linux at eb2464c; macOS not required for that historical checkpoint. Subsequent native differential verification passed on all three platforms (see [PR #13 workflow](https://github.com/sxl-lang/sxl-dotnet/actions/runs/48706915026)); this later source verification is not a new package release. Finite tests are not a universal conformance or security guarantee.

## 0.2.0

- Add `SxlCodec.Canonicalize(JsonNode?)` for optional SXL Canonical Encoding Profile 1 (`sxl-core-0.2-canonical-1`).
- Preserve ordinary serialization and Core 0.2 syntax; canonical output sorts keys, expands tables and preserves signed zero.
- Document UTF-8 encoding, host conversion and resource boundaries.
- Candidate package smoke checks verify canonical API and bytes on Windows and Linux.
- Cross-platform interoperability evidence: [central run](https://github.com/sxl-lang/sxl/actions/runs/48467958246), 11,498 vectors per platform; finite tests do not prove universal conformance.

## 0.1.0

Initial independent .NET 8 parser, serializer and JSON adapters for SXL Core 0.2.

