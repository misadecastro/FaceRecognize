# Implementation Plan: Real Face Recognition via AuraFace

**Branch**: `002-auraface-provider` | **Date**: 2026-07-15 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `/specs/002-auraface-provider/spec.md`

## Summary

Build a provider that performs real face recognition against the AuraFace ONNX models, behind the contract
feature 001 established, changing nothing in the core.

Because AuraFace ships models rather than a library and has no .NET binding, this means implementing the
pipeline InsightFace would otherwise give a Python caller: SCRFD detection with anchor decoding and NMS,
5-point Umeyama alignment onto ArcFace's canonical reference, `glintr100` embedding, and clamped cosine
similarity. The models are located by explicit configuration and validated at startup; they are never
downloaded, never packaged, never committed.

This feature also discharges the Principle III deviation from feature 001: the shared provider contract suite
and its fixtures are built here, and AuraFace passes them in full.

## Technical Context

**Language/Version**: C# 12 on .NET 8 (`net8.0`, pinned by Constitution v1.0.1)
**Primary Dependencies**: `Microsoft.ML.OnnxRuntime` (MIT) for inference; `SkiaSharp` (MIT) for decode and
warp. Both native-backed. Deliberately **not** ImageSharp — see D1.
**Storage**: N/A. Images and embeddings are transient; the model files are read-only inputs the consumer owns.
**Testing**: xUnit. Shared provider contract suite as an abstract base class. Model-dependent tests
trait-gated and skipped by default.
**Target Platform**: Cross-platform .NET 8, CPU inference. Requires ~278 MB of model files on disk.
**Project Type**: Library — a new provider package alongside the existing core and simulation
**Performance Goals**: None set. First real backend; measure before promising. Model load happens once at
startup, which is the decision that matters (D6), not per-call microseconds.
**Constraints**: No network at any point. No Python. No image bytes, embeddings, landmarks, or crops in logs
or on disk. Core package unchanged. Nullable enabled, warnings-as-errors.
**Scale/Scope**: ~10 new types in one package, plus the shared contract suite and 6 fixture images

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

Gates derived from Constitution v1.0.1.

| # | Gate | Initial | Post-Design | Notes |
|---|------|---------|-------------|-------|
| I | Core exposes no backend type; provider in its own package; adding a provider needs zero core edits; selection via DI or explicit construction | PASS | PASS | New sibling package under `src/`. **First honest test of this principle** — everything before was stub-versus-stub. SC-004 verifies by diff; if the core must change, stop and fix the abstraction (spec FR-029). |
| II | Result states success + similarity; expected failures are results not exceptions; 0–100 scale; no similarity on failure; no match verdict | PASS | PASS | All five reason codes become reachable for the first time. Clamped cosine stays inside 0–100 by construction. A dissimilar pair is `IsSuccess == true` at 0 — not a failure (FR-004b). |
| III | Test-first; every provider passes the shared contract suite; committed fixtures; no network in default build | **PASS — deviation discharged** | **PASS** | The suite and fixtures land here (D10, D8). The 001 deviation row is **deleted, not carried forward**. Model-dependent tests are trait-gated so the default build stays offline (D9). |
| IV | No ASP.NET/host/logging-implementation dependency; no static mutable state; DI **and** `new`; async + `CancellationToken`; documented lifetime | PASS | PASS | Provider owns native sessions → `IDisposable`, singleton, documented (D6). This is the "future provider holding a loaded model" that 001's lifetime table anticipated. |
| V | Logging via abstractions, payload-free; SemVer; provider documents backend version verified against | PASS | PASS | Logging stays in the core; this provider adds none. FR-017 makes the backend-version rule real for the first time — 001 honestly recorded "none". |

**Initial gate result**: PASS. No deviations. Feature 001's only deviation expires here rather than being
extended.

**Post-design gate result**: PASS. Re-checked after `data-model.md` and `contracts/public-api.md`. The design
adds no public core surface: `AuraFaceOptions`, the provider, and its registration extension all live in the
new package. Two points were reviewed specifically:

- **Principle I** — the provider needs a *disposable* lifetime, which the core's `IFaceComparisonProvider`
  does not express. Resolved without touching the core: the provider implements `IDisposable` itself and the
  container disposes it. The abstraction held. This is the first real evidence for SC-008 of feature 001.
- **Principle II** — clamping at zero is where a plausible implementation would return a failure. The contract
  suite asserts success-at-zero explicitly so the boundary is defended by a test rather than by a comment.

## Project Structure

### Documentation (this feature)

```text
specs/002-auraface-provider/
├── plan.md              # This file
├── research.md          # Phase 0 — decisions D1–D10 and the silent-failure risk
├── data-model.md        # Phase 1 — pipeline stages, options, invariants
├── quickstart.md        # Phase 1 — obtaining models, first real comparison
├── contracts/
│   └── public-api.md    # Phase 1 — the new package's public surface
├── checklists/
│   └── requirements.md  # /speckit.specify output
└── tasks.md             # Phase 2 (/speckit.tasks — NOT created here)
```

### Source Code (repository root)

```text
src/
├── Demarco.FaceRecognize/                    # CORE — UNCHANGED. Zero edits (SC-004).
├── Demarco.FaceRecognize.Simulation/         # UNCHANGED. Still ships, still the offline path.
│
└── Demarco.FaceRecognize.AuraFace/           # NEW — the name reserved since feature 001
    ├── AuraFaceComparisonProvider.cs         # IFaceComparisonProvider + IDisposable
    ├── AuraFaceOptions.cs                    # ModelDirectory, detection threshold
    ├── AuraFaceModelFiles.cs                 # required filenames + startup validation
    ├── Detection/
    │   ├── ScrfdFaceDetector.cs              # preprocess, run, decode, NMS, un-letterbox
    │   ├── ScrfdAnchors.cs                   # anchor centre generation + cache
    │   └── DetectedFace.cs                   # box, score, 5 landmarks
    ├── Alignment/
    │   ├── FaceAligner.cs                    # warp to 112×112 via similarity transform
    │   └── UmeyamaSimilarityTransform.cs     # the 5-point solve
    ├── Recognition/
    │   └── ArcFaceEmbedder.cs                # glintr100 → 512-d, L2-normalised
    ├── Imaging/
    │   └── SkiaImageLoader.cs                # decode, letterbox; InvalidImage boundary
    └── DependencyInjection/
        └── AuraFaceServiceCollectionExtensions.cs

tests/
└── Demarco.FaceRecognize.Tests/
    ├── Contract/
    │   ├── FaceComparisonProviderContractTests.cs   # NEW — abstract, provider-agnostic (D10)
    │   ├── SimulationContractTests.cs               # simulation runs the subset it can answer
    │   └── AuraFaceContractTests.cs                 # [Trait] gated — runs all of it
    ├── AuraFace/
    │   ├── UmeyamaSimilarityTransformTests.cs       # pure maths — no models, always runs
    │   ├── ScrfdDecodingTests.cs                    # anchors, distance2bbox, NMS — no models
    │   └── AuraFaceOptionsValidationTests.cs        # the four startup failure modes
    └── Fixtures/
        └── Images/                                  # NASA public-domain (D8) + negatives

samples/
└── Demarco.FaceRecognize.WebSample/                 # registration line changes; nothing else (SC-003)
```

**Structure Decision**: `Demarco.FaceRecognize.AuraFace` finally takes the name feature 001 reserved and
deliberately left empty. The internal split — Detection, Alignment, Recognition, Imaging — is not decoration:
it is where the pipeline's independently-testable seams are. `UmeyamaSimilarityTransformTests` and
`ScrfdDecodingTests` need no model files and run on every build, which is the only reason any of this feature's
substance is covered by the default test run (D9).

Everything under `src/Demarco.FaceRecognize/` stays byte-identical. That is a deliverable, not an aspiration.

## Complexity Tracking

> **Fill ONLY if Constitution Check has violations that must be justified**

No violations. Recorded instead: **feature 001's Principle III deviation is discharged by this feature and its
row is deleted** — the shared contract suite (FR-023, D10) and committed fixtures (FR-025, D8) now exist, and
AuraFace passes the suite in full (FR-024). The deviation expired exactly as its trigger specified.

Two design choices are worth naming even though neither is a violation, because both cost more than the
obvious alternative:

| Choice | Cheaper alternative rejected | Why |
|--------|------------------------------|-----|
| SkiaSharp over ImageSharp (D1) | ImageSharp is pure-managed and the .NET default | ImageSharp's licence is revenue-gated above 1M USD for direct dependencies. AuraFace was chosen *because* it is Apache 2.0 where ArcFace is not; adopting a revenue-gated image library would reinstate one layer down the exact constraint the model choice removed. |
| Building the SCRFD pipeline (D2) | FaceONNX / ViewFaceCore ship working detectors | Both are coupled to their own bundled models. We need these weights specifically, and adopting one means fighting it to inject foreign models while inheriting an abstraction on top of ours. |

**Carried risk, stated here so it is not discovered late**: the decode and alignment steps degrade *silently*
when subtly wrong — faces are still found, numbers are still returned, and only the separation between
same-person and different-person pairs reveals it. SC-001 and SC-008a are the detector for the most likely
defect in this feature, so fixtures must be exercised early rather than at the end.
