---

description: "Task list for 002-auraface-provider"
---

# Tasks: Real Face Recognition via AuraFace

**Input**: Design documents from `/specs/002-auraface-provider/`
**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/public-api.md](./contracts/public-api.md)

**Tests**: Required. The spec mandates the shared contract suite (FR-023–FR-027), SC-002/005/006/009 each say
"verified by test", and Constitution Principle III is test-first and non-negotiable. **This feature discharges
the Principle III deviation feature 001 recorded** — the suite and fixtures land here.

**Organization**: Grouped by user story. Setup and Foundational first, because the shared contract suite is
what verifies everything after it.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (US1, US2, US3)

## Path Conventions

New provider package at `src/Demarco.FaceRecognize.AuraFace/`. **`src/Demarco.FaceRecognize/` must not be
touched** — that is SC-004 and a deliverable, not an aspiration.

## Read this before starting

**This pipeline fails silently.** Wrong un-letterboxing or swapped landmark order still detects faces, still
produces embeddings, still returns percentages. Nothing throws. The only signal is same-person and
different-person pairs failing to separate. That is why T024 — the fixture separation test — comes the moment
the provider first works, not at the end. If you defer it, you will debug it against a week of accumulated
changes instead of one.

---

## Phase 1: Setup

**Purpose**: The new package and its dependencies

- [X] T001 Create `src/Demarco.FaceRecognize.AuraFace/Demarco.FaceRecognize.AuraFace.csproj` referencing the core project only — no reference to `Demarco.FaceRecognize.Simulation`
- [X] T002 Add `Microsoft.ML.OnnxRuntime` and `SkiaSharp` package references to `src/Demarco.FaceRecognize.AuraFace/Demarco.FaceRecognize.AuraFace.csproj`. **Not ImageSharp** — see D1; its licence is revenue-gated and would reinstate the constraint AuraFace was chosen to avoid
- [X] T003 Add the project to `Demarco.FaceRecognize.slnx` and add a project reference from `tests/Demarco.FaceRecognize.Tests/Demarco.FaceRecognize.Tests.csproj`
- [X] T004 [P] Add a local model directory pattern (e.g. `models/`) to `.gitignore` — the 261 MB recognition model must never be committed (FR-018), and GitHub would reject it anyway
- [X] T005 Verify `dotnet build` succeeds with warnings-as-errors still active

**Checkpoint**: New package builds and is wired in

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: The shared contract suite and fixtures. This is where feature 001's Principle III deviation is
discharged, and it is what verifies every story after it.

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

- [X] T006 Acquire fixture images and commit them to `tests/Demarco.FaceRecognize.Tests/Fixtures/Images/`: two photographs of astronaut A, one of astronaut B, a landscape with no face, a group/crew photo with multiple faces. Source from NASA public-domain imagery (D8) — high-resolution, frontal, and the same person photographed across years. **Never team or customer photos** (Constitution, Principle III)
- [X] T007 [P] Create `tests/Demarco.FaceRecognize.Tests/Fixtures/Images/PROVENANCE.md` recording each image's source URL and public-domain basis. A biometric fixture set with unexplained faces in it is a liability
- [X] T008 [P] Generate two negative fixtures in `tests/Demarco.FaceRecognize.Tests/Fixtures/Images/`: a truncated JPEG (`corrupt.jpg`) and a zero-byte file (`empty.jpg`)
- [X] T009 Create the abstract shared suite `tests/Demarco.FaceRecognize.Tests/Contract/FaceComparisonProviderContractTests.cs` per D10: written against `IFaceComparisonProvider`, covering same person, different people, no face in first, no face in second, multiple faces, corrupt input, empty input. Subclasses supply the provider. **This is FR-023 and FR-027 — the next backend inherits it by subclassing**
- [X] T010 Create `tests/Demarco.FaceRecognize.Tests/Contract/SimulationContractTests.cs` running the simulation through the subset it can honestly answer, with the excluded cases explicitly marked and explained. The simulation always succeeds and never inspects input — this is the stub being honestly excluded from cases it was designed not to have, not the suite bending to accommodate it
- [X] T011 [P] Define the `RequiresModels` trait constant in `tests/Demarco.FaceRecognize.Tests/Contract/RequiresModelsTrait.cs`, and document the filter command in the test project so gated tests are trivially runnable (D9)
- [X] T012 Verify `dotnet test` passes offline with no model files present (SC-005)

**Checkpoint**: The suite exists and the simulation passes its subset. Principle III's deferred obligation is discharged.

---

## Phase 3: User Story 1 - Compare two photographs and get a real answer (Priority: P1) 🎯 MVP

**Goal**: Two photographs in, a similarity percentage out that actually reflects the faces.

**Independent Test**: Same-person fixtures score materially higher than different-person fixtures, with clean
separation and stable ordering across runs.

### Tests for User Story 1 — these need no model files and run on every build

> **Write these FIRST, ensure they FAIL on assertions before implementing**

- [X] T013 [P] [US1] Write `tests/Demarco.FaceRecognize.Tests/AuraFace/UmeyamaSimilarityTransformTests.cs`: a known point set maps to a known transform; a pure rotation recovers the rotation; a pure scale recovers the scale; the result is a **similarity** transform (no shear) — verified by asserting the transform preserves angles, since an affine solve would fit landmarks better and shear the face
- [X] T014 [P] [US1] Write `tests/Demarco.FaceRecognize.Tests/AuraFace/ScrfdDecodingTests.cs`: anchor centres for strides 8/16/32 at 640×640 land where expected and the cache returns identical results; `distance2bbox` and `distance2kps` decode known distances correctly **including the stride multiplication**; NMS at IoU 0.4 suppresses overlaps and keeps the highest score; letterbox → un-letterbox round-trips coordinates back to original image space
- [X] T015 [P] [US1] Write `tests/Demarco.FaceRecognize.Tests/AuraFace/SkiaImageLoaderTests.cs`: a valid image decodes; a truncated JPEG and a zero-byte stream are reported as decode failures rather than throwing — this is the `InvalidImage` boundary (FR-007)

### Implementation for User Story 1

- [X] T016 [US1] Create `src/Demarco.FaceRecognize.AuraFace/AuraFaceOptions.cs` and `src/Demarco.FaceRecognize.AuraFace/AuraFaceModelFiles.cs` per the contract. **Comment the `glintr100.onnx` constant**: it holds AuraFace weights, and fal.ai kept `antelopev2`'s filenames for drop-in compatibility (D4). Without that comment the next auditor concludes we shipped the wrong model
- [X] T017 [US1] Implement `src/Demarco.FaceRecognize.AuraFace/Imaging/SkiaImageLoader.cs`: decode a stream to `SKBitmap`, letterbox to 640×640 preserving aspect, produce the NCHW tensor with `(pixel - 127.5) / 128.0`, and expose the un-letterbox mapping. Makes T015 green
- [X] T018 [P] [US1] Implement `src/Demarco.FaceRecognize.AuraFace/Detection/ScrfdAnchors.cs`: 2 anchors per location per stride, centres cached per input size
- [X] T019 [P] [US1] Implement `src/Demarco.FaceRecognize.AuraFace/Detection/DetectedFace.cs`: box, score, and exactly 5 landmarks in the order left eye, right eye, nose, left mouth, right mouth — **in original image coordinates**. Document the order; a swapped pair rotates the alignment and degrades embeddings without erroring
- [X] T020 [US1] Implement `src/Demarco.FaceRecognize.AuraFace/Detection/ScrfdFaceDetector.cs`: run the detector, decode 9 outputs (`[score, bbox, kps]` × strides 8/16/32), apply the score threshold, NMS at IoU 0.4, and **un-letterbox back to original coordinates**. Makes T014 green. This and T022 are where silent failure lives
- [X] T021 [US1] Implement `src/Demarco.FaceRecognize.AuraFace/Alignment/UmeyamaSimilarityTransform.cs`: the 5-point similarity solve — rotation, uniform scale, translation only. Makes T013 green
- [X] T022 [US1] Implement `src/Demarco.FaceRecognize.AuraFace/Alignment/FaceAligner.cs`: warp to 112×112 onto ArcFace's canonical reference points `(38.2946,51.6963) (73.5318,51.5014) (56.0252,71.7366) (41.5493,92.3655) (70.7299,92.2041)` via `SKCanvas.SetMatrix`
- [X] T023 [US1] Implement `src/Demarco.FaceRecognize.AuraFace/Recognition/ArcFaceEmbedder.cs`: 112×112 RGB, `(pixel - 127.5) / 127.5` — **note the constant differs from the detector's 128.0; that asymmetry is real, from two training pipelines, and looks like a typo** — run `glintr100`, return the 512-d output L2-normalised
- [X] T024 [US1] Implement `src/Demarco.FaceRecognize.AuraFace/AuraFaceComparisonProvider.cs`: load both sessions once at construction, implement `IDisposable`, detect in both images, map face counts onto `NoFaceDetectedInFirstImage` / `NoFaceDetectedInSecondImage` / `MultipleFacesDetected` (never silently pick the largest face), align, embed, and return `max(cosine, 0) * 100`. `ProviderName` is `"auraface"`
- [X] T025 [US1] Implement `src/Demarco.FaceRecognize.AuraFace/DependencyInjection/AuraFaceServiceCollectionExtensions.cs`: `AddAuraFaceProvider(Action<AuraFaceOptions>)` registering the provider as a singleton so the container owns disposal of 278 MB of sessions

### Verification for User Story 1 — run these the moment T024 compiles

- [X] T026 [US1] Write and run `tests/Demarco.FaceRecognize.Tests/Contract/AuraFaceContractTests.cs`, subclassing T009's suite with the `RequiresModels` trait. AuraFace must pass **all** cases (FR-024) — the first time every failure reason is reachable
- [X] T027 [US1] Write and run the separation test in `tests/Demarco.FaceRecognize.Tests/AuraFace/AuraFaceSeparationTests.cs` (trait-gated): every same-person pair scores above every different-person pair (SC-001) with at least a 25-point margin (SC-008a); the identical image against itself scores near 100; the same pair compared twice is identical (SC-007). **This is the only detector for a silently-wrong pipeline. If it fails, the bug is in T020 or T022 — un-letterboxing or landmark order — not here**
- [X] T028 [P] [US1] Write `tests/Demarco.FaceRecognize.Tests/AuraFace/ClampBoundaryTests.cs`: a negative cosine reports exactly 0 **and `IsSuccess == true`** (FR-004b). "These faces are dissimilar" is a successful analysis — returning a failure here is the most natural mistake in this feature and would break Principle II
- [X] T029 [P] [US1] Extend `tests/Demarco.FaceRecognize.Tests/LoggingTests.cs` to assert no image bytes, embeddings, landmarks, or face crops reach the log through this provider (FR-019, SC-006)

**Checkpoint**: MVP. Real recognition works and is proven to separate same-person from different-person.

---

## Phase 4: User Story 2 - Be told plainly when the models cannot be found (Priority: P2)

**Goal**: Four distinct startup failures, each naming its own fix.

**Independent Test**: Each of the four misconfigurations produces a message naming the problem and the remedy.

**Depends on**: US1 (the provider and options exist; this makes their failure modes precise).

- [X] T030 [US2] Create `src/Demarco.FaceRecognize.AuraFace/AuraFaceModelException.cs` — an exception rather than a `FaceComparisonFailureReason`, deliberately: a missing file is the operator's problem, and surfacing it as a failure result would make "you forgot to configure me" indistinguishable from "no face found"
- [X] T031 [US2] Write `tests/Demarco.FaceRecognize.Tests/AuraFace/AuraFaceOptionsValidationTests.cs` covering all four cases (SC-009): `ModelDirectory` unset names the setting; a missing directory names the path; a missing file names the file **and where to obtain it**; a present-but-unloadable file says corrupt or wrong file, **distinctly from missing**. Collapsing these into "it didn't work" is exactly what FR-015 forbids
- [X] T032 [US2] Implement the four-case validation in `src/Demarco.FaceRecognize.AuraFace/AuraFaceModelFiles.cs`, invoked from the provider constructor. Loadability is proven by loading — we load at startup anyway (D6), so validation is the load. Validate **only** the two files we use; a consumer who downloaded exactly what we documented must not be told something is missing (D5)

**Checkpoint**: Misconfiguration is diagnosable without a debugger.

---

## Phase 5: User Story 3 - Swap the harness to real recognition (Priority: P3)

**Goal**: Prove the library's central claim against a real backend rather than another stub.

**Independent Test**: Change registration only; upload two photos; a real percentage appears and the page names AuraFace.

**Depends on**: US1, US2.

- [X] T033 [US3] Add a project reference from `samples/Demarco.FaceRecognize.WebSample/Demarco.FaceRecognize.WebSample.csproj` to the AuraFace package, and change **only** the provider registration line in `samples/Demarco.FaceRecognize.WebSample/Program.cs` to `AddAuraFaceProvider(...)` reading the model directory from configuration
- [X] T034 [US3] Update the banner in `samples/Demarco.FaceRecognize.WebSample/Pages/Index.cshtml` so it no longer claims results are simulated when they are not, and state the ethnicity-related accuracy limitation where a person actually reads it (FR-021)
- [X] T035 [US3] **Gate**: run `git diff` and confirm `samples/Demarco.FaceRecognize.WebSample/Pages/Index.cshtml.cs` — the only comparison-requesting code in the harness — is **unmodified** (SC-003), and that `src/Demarco.FaceRecognize/` is byte-identical (SC-004). If either changed, the abstraction leaked: stop and fix the abstraction, not the caller (FR-029)
- [X] T036 [US3] Run the harness against real models and verify end to end: two photos of the same person score high, two of different people score low, a landscape returns the readable no-face message that has sat unexercised since feature 001 (US3 scenario 4)

**Checkpoint**: The core claim of the library is now evidence rather than assertion.

---

## Phase 6: Polish & Cross-Cutting Concerns

- [X] T037 [P] Create `src/Demarco.FaceRecognize.AuraFace/README.md` recording the **AuraFace model version verified against** (FR-017, Principle V — feature 001 honestly recorded "none"; this must record a real version), the two required files and sizes, where to obtain them, and the ethnicity-related accuracy limitation
- [X] T038 [P] Update the root `README.md`: AuraFace is now real, the simulation remains the offline path, and the model download is a prerequisite. Replace the "Real face recognition — not implemented" row
- [X] T039 [P] Update `docs/quickstart.md` from [quickstart.md](./quickstart.md), including that `0%` is a **successful** result and that consumers who treated `0` as an error against the simulation are now wrong
- [X] T040 **Delete** the Principle III deviation row from the Complexity Tracking table in `specs/001-library-skeleton/plan.md`. Its expiry condition — "the first feature that introduces a provider performing real recognition" — has been met. It expires; it is not carried forward
- [X] T041 Review every public type in `src/Demarco.FaceRecognize.AuraFace/` for XML docs and confirm the build is clean under warnings-as-errors
- [X] T042 Run `dotnet test` (offline, green) and `dotnet test --filter Category=RequiresModels` (green with models present), and confirm both in the PR description
- [X] T043 Walk [quickstart.md](./quickstart.md) on a clean clone including the model download, and fix any step that cannot be followed blind (SC-008)

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies
- **Foundational (Phase 2)**: Depends on Setup — BLOCKS all user stories
- **User Story 1 (Phase 3)**: Depends on Foundational
- **User Story 2 (Phase 4)**: Depends on US1 — refines the failure taxonomy of options US1 created
- **User Story 3 (Phase 5)**: Depends on US1 and US2
- **Polish (Phase 6)**: Depends on all stories

### An honest note on US1 vs US2

US1 needs to load models, so it necessarily creates `AuraFaceOptions` and a basic load. US2 is not "add
configuration" — it is "make the four failure modes distinct and actionable". That split is slightly
artificial, and the alternative (folding US2 into US1) would make the P1 story enormous and delay the
separation test that catches this feature's most likely defect. The split is deliberate.

### Within Each User Story

- Tests before implementation, failing on assertions (see feature 001's note on test-first in C#)
- Pure maths (T013, T014) before pipeline assembly — these run without models and are the only substance covered by the default build
- **T027 immediately after T024.** Not at the end.

### Parallel Opportunities

- Setup: T004 is `[P]`
- Foundational: T007, T008, T011 are `[P]`
- US1 tests: T013, T014, T015 are all `[P]` — different files, no models
- US1 impl: T018 and T019 are `[P]`; T028 and T029 are `[P]`
- Polish: T037, T038, T039 are `[P]`

## Parallel Example: User Story 1 tests

```bash
# All three need no model files and can be written together:
Task: "Write UmeyamaSimilarityTransformTests.cs in tests/Demarco.FaceRecognize.Tests/AuraFace/"
Task: "Write ScrfdDecodingTests.cs in tests/Demarco.FaceRecognize.Tests/AuraFace/"
Task: "Write SkiaImageLoaderTests.cs in tests/Demarco.FaceRecognize.Tests/AuraFace/"
```

## Implementation Strategy

### MVP First (User Story 1)

1. Phase 1: Setup
2. Phase 2: Foundational — the contract suite and fixtures
3. Phase 3: User Story 1, stopping at T027
4. **STOP and VALIDATE**: if same-person and different-person pairs do not separate, nothing after this
   matters. Fix it before building anything else
5. Real recognition works — a consumer could use it

### Incremental Delivery

1. Setup + Foundational → the suite exists, simulation passes its subset
2. US1 → real recognition, proven to separate (MVP)
3. US2 → misconfiguration is diagnosable
4. US3 → the swap is evidence
5. Polish → docs, and the 001 deviation formally expires

---

## Notes

- **The riskiest tasks are T020 and T022**, and neither will announce a problem. Wrong un-letterboxing or
  swapped landmarks produce detections that look right and embeddings that are quietly useless. T027 is the
  only thing that catches it.
- **T035 is a real gate, not a formality.** It is the first honest test of Principle I — every check before
  this was one stub against another. If the core had to change, that is the finding, and it is worth more than
  shipping on time.
- **T040 closes a loop opened in feature 001.** A deviation that never expires is just a rule nobody follows.
- Total: 43 tasks. Setup: 5 · Foundational: 7 · US1: 17 · US2: 3 · US3: 4 · Polish: 7.
