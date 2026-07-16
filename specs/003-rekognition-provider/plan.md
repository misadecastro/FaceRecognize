# Implementation Plan: Amazon Rekognition Provider, and a Separate Harness

**Branch**: `003-rekognition-provider` | **Date**: 2026-07-15 | **Spec**: [spec.md](./spec.md)
**Input**: Feature specification from `/specs/003-rekognition-provider/spec.md`

## Summary

A third provider, backed by Amazon Rekognition, plus a second web harness wired to it. The existing harness is
untouched.

There is no pipeline to build this time — the vendor SDK does the recognition. The work is the **mapping**:
translating one service's semantics onto a contract shaped by a local backend, and being honest in three
places where they do not fit. Rekognition silently picks the largest face where AuraFace refuses to choose; it
will not say which image lacked a face; and it accepts fewer image formats. Per the spec's decisions, v1
accepts all three divergences rather than paying to close them.

The vendor client is faked in tests, so this provider's real behaviour is never exercised. That is a
deliberate choice with a consequence recorded below.

## Technical Context

**Language/Version**: C# 12 on .NET 8 (`net8.0`, pinned by Constitution v1.0.1)
**Primary Dependencies**: `AWSSDK.Rekognition` (Apache 2.0) in the provider package only. No image library —
this provider never decodes an image (D10).
**Storage**: N/A. Images are transient and forwarded to a third party; nothing is persisted locally.
**Testing**: xUnit, hand-written `IAmazonRekognition` fake (D6). No test calls the real service; every test
runs on every build.
**Target Platform**: Cross-platform .NET 8. Requires network access and AWS credentials at runtime.
**Project Type**: Library — a third provider package, plus a second sample harness
**Performance Goals**: None set. Latency is a network round trip and belongs to AWS, not to us.
**Constraints**: 5 MB per image (service cap, enforced locally before billing); PNG/JPEG only; core package
unchanged; existing harness unchanged; no credentials or image bytes in logs
**Scale/Scope**: ~6 new types in one package, one cloned harness, one fake

## Constitution Check

*GATE: Must pass before Phase 0 research. Re-check after Phase 1 design.*

Gates derived from Constitution v1.0.1.

| # | Gate | Initial | Post-Design | Notes |
|---|------|---------|-------------|-------|
| I | Core exposes no backend type; provider in its own package; adding a provider needs zero core edits; selection via DI or explicit construction | PASS | PASS | New sibling package; core untouched (SC-004). The three divergences are resolved **inside the provider**, not by changing the contract — the abstraction doing its job, even while the answers it permits are imperfect. |
| II | Result states success + similarity; expected failures are results not exceptions; 0–100 scale; no similarity on failure; no match verdict | PASS | PASS | Similarity is natively 0–100; no mapping needed. `AccessDenied` becomes a `ProviderFailure` result rather than a mid-comparison throw (D5) — an asymmetry with AuraFace the contract permits and the docs must explain. |
| III | Test-first; **every provider passes the shared contract suite**; committed fixtures; no network in default build | **DEVIATION** | **DEVIATION** | The client is faked (spec Q3), so the real-recognition layer cannot be run honestly. Rekognition passes the universal layer only. See Complexity Tracking. No network in the default build — trivially, since nothing calls out. |
| IV | No ASP.NET/host/logging-implementation dependency; no static mutable state; DI **and** `new`; async + `CancellationToken`; documented lifetime | PASS | PASS | Genuinely async I/O for the first time — the contract has been `async` since feature 001 for a backend that did not yet exist. Client ownership is tracked so an injected client is not disposed by us (D1). |
| V | Logging via abstractions, payload-free; SemVer; provider documents backend version verified against | PASS | PASS | FR-017 adds credentials to the never-log list. FR-031 makes the backend-version note say the uncomfortable part: verified against the API *documentation*, not against the service. |

**Initial gate result**: PASS with one deviation (Principle III), accepted and recorded below.

**Post-design gate result**: PASS, deviation unchanged. Re-checked after `data-model.md` and
`contracts/public-api.md`. Two points were reviewed specifically:

- **Principle I held under pressure.** This backend disagrees with the contract in three places and none of
  them required a core change. The divergences are resolved by choosing which existing reason code to
  report — imperfectly, and documented — rather than by adding a code or altering the abstraction. A backend
  that *forced* a core change would have been the finding. This one did not, which is the strongest evidence
  yet that the abstraction is real.
- **Principle II's line moved.** For AuraFace, misconfiguration throws at startup. Here it cannot, so it
  becomes a result. The contract permits both — arguably evidence it is well-shaped — but it means
  "misconfiguration is an exception" is a **provider-local truth, not a library-wide one**. Worth saying out
  loud before a consumer relies on the stronger reading.

## Project Structure

### Documentation (this feature)

```text
specs/003-rekognition-provider/
├── plan.md              # This file
├── research.md          # Phase 0 — D1–D10, including a divergence the spec did not anticipate
├── data-model.md        # Phase 1 — options, mapping, lifetimes
├── quickstart.md        # Phase 1 — AWS setup, first comparison, what is not tested
├── contracts/
│   └── public-api.md    # Phase 1 — the new package's public surface
├── checklists/
│   └── requirements.md  # /speckit.specify output
└── tasks.md             # Phase 2 (/speckit.tasks — NOT created here)
```

### Source Code (repository root)

```text
src/
├── Demarco.FaceRecognize/                       # CORE — UNCHANGED. Zero edits (SC-004).
├── Demarco.FaceRecognize.Simulation/            # UNCHANGED
├── Demarco.FaceRecognize.AuraFace/              # UNCHANGED
│
└── Demarco.FaceRecognize.Rekognition/           # NEW
    ├── RekognitionComparisonProvider.cs         # IFaceComparisonProvider + IDisposable
    ├── RekognitionOptions.cs                    # region, credentials, max image bytes
    ├── RekognitionErrorMapper.cs                # the service's vocabulary → ours (D5)
    └── DependencyInjection/
        └── RekognitionServiceCollectionExtensions.cs

tests/
└── Demarco.FaceRecognize.Tests/
    ├── Contract/
    │   └── RekognitionContractTests.cs          # universal layer ONLY — see Complexity Tracking
    ├── Rekognition/
    │   ├── RekognitionMappingTests.cs           # every row of D5's table, driven by the fake
    │   ├── RekognitionDivergenceTests.cs        # asserts the divergences deliberately (SC-003)
    │   └── RekognitionOptionsTests.cs           # size cap, threshold, client ownership
    └── Doubles/
        └── FakeAmazonRekognition.cs             # hand-written (D6)

samples/
├── Demarco.FaceRecognize.WebSample/             # UNCHANGED — byte-identical (SC-005)
└── Demarco.FaceRecognize.RekognitionSample/     # NEW — cloned shape, one provider
```

**Structure Decision**: A third sibling provider package, following the shape feature 002 established. The
sample is cloned rather than shared: extracting a common harness library would be tidier and would require
editing the existing sample, which FR-021 forbids and SC-005 verifies by diff. ~150 duplicated lines across
two demo apps is the cheaper mistake.

`RekognitionErrorMapper` is a separate type rather than a private method because it *is* the product of this
feature. It deserves to be tested directly and named after what it does.

## Complexity Tracking

> **Fill ONLY if Constitution Check has violations that must be justified**

| Violation | Why Needed | Simpler Alternative Rejected Because |
|-----------|------------|--------------------------------------|
| **Principle III** — Rekognition does not pass the shared provider contract suite. It runs the universal layer (`FaceComparisonProviderContractTests`) and **not** the real-recognition layer (`RealRecognitionContractTests`) that feature 002 built for exactly this moment. | The vendor client is faked (spec Q3 → B), so no test calls the real service. "Do two photographs of the same person score higher than two of different people?" has no meaning against a fake — it returns whatever the test told it to. **With a faked client, Rekognition sits in the simulation's test tier, not AuraFace's.** AuraFace remains the only provider whose recognition is actually verified. | Inheriting the suite anyway and programming the fake to return "correct" answers was rejected: it manufactures a green tick asserting that our fake returns what our test told it to. That is worse than an honest gap, because it *looks* like coverage. Real integration tests (Q3 → A/C) would close it, at the cost of an AWS account and money per run; the user chose otherwise for v1. |

**Expiry condition**: this deviation ends when a test calls the real service — a gated integration suite, a CI
job with an AWS account, or a documented manual check a maintainer signs off. Until then, **this provider's
fidelity rests on this feature's reading of the API documentation**, and nothing in the repository can
contradict that reading.

### Divergences accepted — debts, not violations

Recorded here as well as in the spec, because Complexity Tracking is where the next feature will look.

| # | Divergence | Fix, when it hurts |
|---|-----------|--------------------|
| 1 | Several faces: AuraFace fails, Rekognition succeeds on the largest | Upfront face count (triple cost, and **no lazy version** — the service succeeds silently, so there is no failure to react to), or make both providers report the best match (MAJOR change) |
| 2 | No face in the second image: reported as first-image | **Lazy second call**, only on the failure path. ~5% average cost at a 5% no-face rate, not 100%. Declined for v1 on simplicity, not price — a distinction the record should keep |
| 3 | Formats: WebP is valid for AuraFace, `InvalidImage` for Rekognition (D9 — found in research, not anticipated by the spec) | Nothing planned. Re-encoding a consumer's image before sending it to a third party is more surprising than a clear error |

**How these compound**: the provider diverges deliberately (1, 2), the divergence is hard to observe because
the harnesses are separate (spec Q2), and the real behaviour is never tested (the Principle III deviation).
Each is defensible alone. Together they mean this provider's correctness is a documentation-reading exercise.
The README must say so, and a green build must not be allowed to imply otherwise.
