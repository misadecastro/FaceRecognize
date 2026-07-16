# Implementation Plan: Initial Library Skeleton with Simulated Results

**Branch**: `001-library-skeleton` | **Date**: 2026-07-15 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `/specs/001-library-skeleton/spec.md`

## Summary

Establish the public contract for face comparison and the project skeleton around it: a core package
holding the abstraction, the result type, and one small `FaceComparer` that owns guards, timing, and
logging; one shipped provider that simulates a result (always success, fixed 87.5%); a test project that
proves the contract and proves provider swappability via a stand-in; and a Razor Pages harness that
exercises the library as a real external consumer would.

No real recognition is implemented. The point of the feature is that the contract established here is the
one real backends will be held to — so the contract is specified tightly and the simulation loosely.

## Technical Context

**Language/Version**: C# 12 on .NET 8 (`net8.0`, pinned by Constitution v1.0.1)
**Primary Dependencies**: Core — `Microsoft.Extensions.Logging.Abstractions`,
`Microsoft.Extensions.DependencyInjection.Abstractions` (abstractions only, no implementations).
Simulation provider — none beyond core. Web harness — ASP.NET Core (Razor Pages).
**Storage**: N/A — images are transient and never persisted (FR-025, Constitution data-handling rule)
**Testing**: xUnit, one test project
**Target Platform**: Cross-platform .NET 8 (library); local development host (web harness)
**Project Type**: Library (multi-package) + web demonstration harness
**Performance Goals**: N/A — deliberately unset; measuring a stub says nothing about the real system
**Constraints**: Core MUST NOT reference any recognition backend SDK; nullable enabled;
warnings-as-errors on core, provider, and web projects; no static mutable state; async end-to-end with
`CancellationToken`; no image bytes or credentials in logs or on disk
**Scale/Scope**: 4 projects, ~10 public types, single-developer local harness

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

Gates derived from Constitution v1.0.1.

| # | Gate | Initial | Post-Design | Notes |
|---|------|---------|-------------|-------|
| I | Core exposes no backend-specific type; provider in its own package; adding a provider needs zero core edits; selection via DI or explicit construction | PASS | PASS | Core references no provider. `Simulation` is a separate package depending on core. US3 test proves the zero-core-edit claim. |
| II | Result states success + similarity; expected failures are results, not exceptions; 0–100 scale; no similarity on failure; no match verdict | PASS | PASS | `SimilarityPercentage` is `double?`, null unless success. Reason codes defined (FR-006). No threshold logic anywhere. |
| III | Test-first; every provider passes the shared contract suite; committed fixtures; no network in default build | **DEVIATION** | **DEVIATION** | Accepted and time-boxed — see Complexity Tracking. Test-first, no-network, and result-contract coverage all hold; only the provider-level failure suite and fixtures are deferred. |
| IV | No ASP.NET/host/logging-implementation dependency in core; no static mutable state; DI **and** `new`; async + `CancellationToken`; documented lifetime | PASS | PASS | Web harness depends on core, never the reverse. `FaceComparer` is stateless and safe as a singleton. |
| V | Logging via abstractions, works with no logger; structured, payload-free; SemVer | PASS | PASS | `NullLogger` default (D8). Logs carry provider/outcome/reason/duration only — never bytes. Feature ships as `0.1.0`: pre-1.0, contract not yet frozen. |

**Initial gate result**: PASS with one accepted, documented deviation (Principle III).
**Post-design gate result**: PASS — the Phase 1 design introduced no new deviation. Re-checked after
`data-model.md` and `contracts/public-api.md` were written; the `IFaceComparer` / `IFaceComparisonProvider`
split (D2) was reviewed specifically against Principle I and strengthens it, since providers cannot reach
the consumer-facing surface at all.

## Project Structure

### Documentation (this feature)

```text
specs/001-library-skeleton/
├── plan.md              # This file (/speckit.plan command output)
├── research.md          # Phase 0 output — design decisions D1–D8
├── data-model.md        # Phase 1 output — entities, validation rules, invariants
├── quickstart.md        # Phase 1 output — checkout to browser result
├── contracts/
│   └── public-api.md    # Phase 1 output — the public API surface, which IS this library's contract
├── checklists/
│   └── requirements.md  # /speckit.specify output
└── tasks.md             # Phase 2 output (/speckit.tasks — NOT created by /speckit.plan)
```

### Source Code (repository root)

```text
Demarco.FaceRecognize.sln
Directory.Build.props                              # net8.0, nullable, warnings-as-errors, shared metadata

src/
├── Demarco.FaceRecognize/                         # CORE — references no backend
│   ├── IFaceComparer.cs                           # consumer-facing entry point
│   ├── IFaceComparisonProvider.cs                 # backend-facing abstraction
│   ├── FaceComparer.cs                            # guards + timing + provider stamp + logging
│   ├── FaceComparisonResult.cs                    # the result contract
│   ├── FaceComparisonFailureReason.cs             # failure reason codes
│   └── DependencyInjection/
│       └── FaceRecognizeServiceCollectionExtensions.cs
│
└── Demarco.FaceRecognize.Simulation/              # SHIPPED PROVIDER — always success, 87.5%
    ├── SimulationFaceComparisonProvider.cs
    └── DependencyInjection/
        └── SimulationServiceCollectionExtensions.cs

tests/
└── Demarco.FaceRecognize.Tests/
    ├── FaceComparisonResultTests.cs               # SC-002, SC-005 — result contract invariants
    ├── FaceComparerTests.cs                       # guards, cancellation, provider stamping, duration
    ├── SimulationProviderTests.cs                 # SC-007 — fixed value, determinism
    ├── LoggingTests.cs                            # SC-006 — no payload in logs
    ├── ProviderSwapTests.cs                       # US3 / SC-003 — stand-in provider answers instead
    └── Doubles/
        └── StandInFaceComparisonProvider.cs       # test-only second provider (not shipped, per FR-020)

samples/
└── Demarco.FaceRecognize.WebSample/               # HARNESS — consumes public API only
    ├── Program.cs
    └── Pages/
        ├── Index.cshtml
        └── Index.cshtml.cs
```

**Structure Decision**: Multi-package library layout, driven directly by Principle I. The core
(`src/Demarco.FaceRecognize/`) holds the contract and the cross-cutting `FaceComparer`; every backend is a
sibling package under `src/` that depends on core and is depended on by nothing. The `Simulation` provider
is deliberately **not** named `AuraFace` (D1) — that name is reserved for the package that performs real
recognition, so a stub can never be mistaken for it in a `csproj`.

`samples/` rather than a second `src/` entry, because the web project is a demonstration harness and must
never become a dependency of anything shipped. It consumes the library exactly as an external consumer
would (FR-024). The dependency direction is one-way and enforced by project references: `samples/` and
`tests/` → `src/`, never the reverse.

## Complexity Tracking

> **Fill ONLY if Constitution Check has violations that must be justified**

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|--------------------------------------|
| **Principle III** — the shipped provider does not pass the shared provider contract suite (no-face, corrupted-input, empty-input cases), and no image fixtures are committed | User decision (Q1 → C): the simulation always succeeds with a fixed percentage and never inspects its input. There is consequently nothing for a failure suite to exercise, and fixtures would assert nothing against a provider that does not decode images. Accepted as temporary and time-boxed: the deviation expires when the first real backend lands, at which point the suite and fixtures become mandatory and are built in full. | A simulation that *can* fail (spec Q1 option A/B) would satisfy the suite today, but was rejected by the user as scope beyond a skeleton. Retaining the gate anyway would mean writing a suite with no meaningful assertions — ceremony that reports green while proving nothing, which is worse than an honest, recorded gap. |
| **Two interfaces** (`IFaceComparer` + `IFaceComparisonProvider`) instead of one | Centralises FR-015 logging, FR-016 payload exclusion, timing, and argument guards in the core so no provider author can get them wrong, and gives the core substance beyond bare contracts. See D2. | A single interface implemented directly by providers is simpler today and was seriously weighed against the skeleton-only scope. Rejected because it duplicates cross-cutting concerns into every future provider and makes FR-016 a matter of per-provider discipline; retrofitting the split later is a breaking change to every provider, whereas adding it now costs one class. |

**Deviation review trigger**: the first feature introducing real recognition MUST revisit this table. The
Principle III row is expected to be deleted at that point, not carried forward.
