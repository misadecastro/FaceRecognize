---

description: "Task list for 001-library-skeleton"
---

# Tasks: Initial Library Skeleton with Simulated Results

**Input**: Design documents from `/specs/001-library-skeleton/`
**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/public-api.md](./contracts/public-api.md)

**Tests**: Test tasks ARE included. The spec requires them explicitly — SC-002, SC-005, SC-006 and SC-007
each say "verified by automated tests" — and Constitution Principle III makes test-first non-negotiable.

**Organization**: Tasks are grouped by user story. Setup and Foundational come first because this feature's
deliverable *is* a contract, and every story consumes it.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (US1, US2, US3)

## Path Conventions

Multi-package library layout per [plan.md](./plan.md): `src/` (core + provider), `tests/`, `samples/` (web
harness). Dependency direction is one-way: `tests/` and `samples/` → `src/`, never the reverse.

## A note on test-first in C#

A test referencing a type that does not exist fails to *compile*, which blocks the whole test project rather
than showing one red test. So within each pair below: write the test, add the minimal type shell needed to
compile (members throwing `NotImplementedException`), confirm the test fails on its **assertion**, then
implement. "Red" means a failing assertion, not a build error.

---

## Phase 1: Setup (Shared Infrastructure)

**Purpose**: Solution skeleton and the build rules the constitution mandates

- [X] T001 Create solution file `Demarco.FaceRecognize.sln` at repository root
- [X] T002 Create `Directory.Build.props` at repository root setting `net8.0`, `LangVersion=12`, `Nullable=enable`, `TreatWarningsAsErrors=true`, `GenerateDocumentationFile=true`, and shared package metadata with `Version=0.1.0`
- [X] T003 [P] Create core library project `src/Demarco.FaceRecognize/Demarco.FaceRecognize.csproj` referencing only `Microsoft.Extensions.Logging.Abstractions` and `Microsoft.Extensions.DependencyInjection.Abstractions`
- [X] T004 [P] Create provider project `src/Demarco.FaceRecognize.Simulation/Demarco.FaceRecognize.Simulation.csproj` with no dependencies beyond the core project
- [X] T005 [P] Create xUnit test project `tests/Demarco.FaceRecognize.Tests/Demarco.FaceRecognize.Tests.csproj`
- [X] T006 [P] Create ASP.NET Core Razor Pages project `samples/Demarco.FaceRecognize.WebSample/Demarco.FaceRecognize.WebSample.csproj` with `IsPackable=false`
- [X] T007 Add all four projects to the solution and wire project references: Simulation → core; Tests → core + Simulation; WebSample → core + Simulation. Verify the core references nothing from `src/Demarco.FaceRecognize.Simulation/` (Principle I)
- [X] T008 [P] Create `.gitignore` at repository root for .NET (bin, obj, user files)
- [X] T009 Verify `dotnet build` succeeds on the empty solution with warnings-as-errors active

**Checkpoint**: Solution builds clean; the constitution's build rules are enforced by the compiler, not by habit

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: The contract types. Every user story consumes these, so nothing else can start.

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

- [X] T010 [P] Create `FaceComparisonFailureReason` enum in `src/Demarco.FaceRecognize/FaceComparisonFailureReason.cs` with explicit values 1–5 per [contracts/public-api.md](./contracts/public-api.md) (`NoFaceDetectedInFirstImage`, `NoFaceDetectedInSecondImage`, `MultipleFacesDetected`, `InvalidImage`, `ProviderFailure`). No `0` member — leave a defaulted value meaningless and therefore obvious. XML docs MUST state that new members arrive in MINOR releases and consumers must handle unrecognised values (FR-010)
- [X] T011 Write `tests/Demarco.FaceRecognize.Tests/FaceComparisonResultTests.cs` covering all five invariants in [data-model.md](./data-model.md) — most importantly that a failure result's `SimilarityPercentage` is `null` and **not** `0` (FR-004, SC-002), and that every `FaceComparisonFailureReason` value produces a failure result carrying no similarity (SC-002). Confirm assertions fail before T012
- [X] T012 Implement `FaceComparisonResult` in `src/Demarco.FaceRecognize/FaceComparisonResult.cs` — sealed, immutable, no public constructor, only the `Success` and `Failure` factories, enforcing the range check on `similarityPercentage` and rejecting empty `providerName`. Make T011 green
- [X] T013 [P] Create `IFaceComparisonProvider` in `src/Demarco.FaceRecognize/IFaceComparisonProvider.cs` per the contract, with XML docs stating the three implementer obligations: never throw for expected outcomes, never log or persist image bytes, never set `Duration`
- [X] T014 [P] Create `IFaceComparer` in `src/Demarco.FaceRecognize/IFaceComparer.cs` per the contract, documenting `ArgumentNullException` and `OperationCanceledException` as the only exceptions consumers should expect

**Checkpoint**: The contract exists and its invariants are proven. User stories can now proceed.

---

## Phase 3: User Story 1 - Compare two images and receive a result (Priority: P1) 🎯 MVP

**Goal**: A consumer calls `CompareAsync` with two images and gets back a stamped, timed, logged result
reporting success at the fixed simulated percentage.

**Independent Test**: Call the comparison entry point with a pair of images; assert success, the documented
fixed percentage, and the provider identity. No web project, no real engine.

### Tests for User Story 1

> **NOTE: Write these FIRST, ensure they FAIL on assertions before implementing**

- [X] T015 [P] [US1] Write `tests/Demarco.FaceRecognize.Tests/FaceComparerTests.cs`: null first stream and null second stream each throw `ArgumentNullException` (FR-008, US1 scenario 3); an already-cancelled token surfaces `OperationCanceledException` (US1 scenario 4); the result carries the provider's name (FR-005, US1 scenario 5); `Duration` is stamped by the core and is greater than zero (FR-015); a non-null but unreadable stream does **not** throw (SC-005)
- [X] T016 [P] [US1] Write `tests/Demarco.FaceRecognize.Tests/SimulationProviderTests.cs`: always returns success carrying exactly `SimulationFaceComparisonProvider.FixedSimilarityPercentage`; the value is identical across differing inputs and repeated calls (FR-012, FR-013, SC-007, US1 scenarios 1–2); `ProviderName` is `"simulation"` and never mentions AuraFace (FR-014, D1); the provider honours an already-cancelled token even though it ignores the streams
- [X] T017 [P] [US1] Write `tests/Demarco.FaceRecognize.Tests/LoggingTests.cs` using a capturing `ILogger`: a comparison logs provider, outcome, and duration (FR-015); no captured log entry contains image bytes or stream content (FR-016, SC-006); `FaceComparer` constructed with no logger works normally and does not throw (Principle V, D8)
- [X] T018 [P] [US1] Write `tests/Demarco.FaceRecognize.Tests/RegistrationTests.cs`: `AddFaceRecognize()` + `AddSimulationProvider()` resolves a working `IFaceComparer` (FR-017); `AddFaceRecognize()` alone fails at **resolution** time with a message naming the missing provider — not with a failure result at comparison time (spec Edge Cases, FR-008); direct construction via `new FaceComparer(new SimulationFaceComparisonProvider())` works with no container (FR-018)

### Implementation for User Story 1

- [X] T019 [US1] Implement `FaceComparer` in `src/Demarco.FaceRecognize/FaceComparer.cs`: null guards before any provider call; `Stopwatch` around the provider call; stamp `Duration`; log one structured entry carrying provider, outcome, failure reason when unsuccessful, and elapsed ms — and nothing derived from the streams; default the logger to `NullLogger<FaceComparer>.Instance`. Sealed and stateless (singleton-safe per [data-model.md](./data-model.md)). Makes T015 and T017 green
- [X] T020 [US1] Implement `SimulationFaceComparisonProvider` in `src/Demarco.FaceRecognize.Simulation/SimulationFaceComparisonProvider.cs`: public `const double FixedSimilarityPercentage = 87.5`; `ProviderName => "simulation"`; returns `FaceComparisonResult.Success(FixedSimilarityPercentage, ProviderName)` without reading the streams; calls `cancellationToken.ThrowIfCancellationRequested()`. XML docs MUST carry the "SIMULATION ONLY — never register where results are trusted" warning (FR-014). Makes T016 green
- [X] T021 [P] [US1] Implement `AddFaceRecognize` in `src/Demarco.FaceRecognize/DependencyInjection/FaceRecognizeServiceCollectionExtensions.cs`, registering `IFaceComparer` → `FaceComparer` as a singleton and resolving `IFaceComparisonProvider` from the container
- [X] T022 [P] [US1] Implement `AddSimulationProvider` in `src/Demarco.FaceRecognize.Simulation/DependencyInjection/SimulationServiceCollectionExtensions.cs`, registering `IFaceComparisonProvider` → `SimulationFaceComparisonProvider` as a singleton, with the simulation warning in its XML docs. Together with T021, makes T018 green

**Checkpoint**: MVP. The library is usable and fully testable on its own — the contract is real and proven.

---

## Phase 4: User Story 2 - Exercise the library from a web page (Priority: P2)

**Goal**: A person uploads two images in a browser and sees the outcome, percentage, and provider.

**Independent Test**: `dotnet run` the sample, submit two images, confirm the page shows what the library
returned.

**Depends on**: US1 (needs a resolvable `IFaceComparer`).

- [X] T023 [US2] Configure `samples/Demarco.FaceRecognize.WebSample/Program.cs`: Razor Pages, `AddFaceRecognize().AddSimulationProvider()`, and a multipart upload size limit low enough to be demonstrable (spec Edge Cases). Register nothing from the library's internals (FR-024)
- [X] T024 [US2] Implement the page model in `samples/Demarco.FaceRecognize.WebSample/Pages/Index.cshtml.cs`: two `IFormFile` properties marked `[Required]`; on invalid model state return the page **without** calling the library (FR-023, US2 scenario 2); otherwise call `CompareAsync` with `OpenReadStream()` and the request abort token; map both success and failure onto view state, with a `switch` over `FaceComparisonFailureReason` that includes a discard arm (FR-010, FR-022, US2 scenario 3); never persist the uploads (FR-025)
- [X] T025 [US2] Implement `samples/Demarco.FaceRecognize.WebSample/Pages/Index.cshtml`: a two-file `multipart/form-data` form; render outcome, percentage formatted to one decimal place (D5 — proves non-integer percentages display correctly), provider name, and validation/failure messages as readable text (FR-022, FR-026, US2 scenario 1)
- [X] T026 [US2] Add a visible banner to `Index.cshtml` stating results are simulated and not real recognition (FR-014) — the page is what a stakeholder sees, so the warning belongs where they are looking
- [X] T027 [US2] Verify end-to-end by running the sample and submitting two images per [quickstart.md](./quickstart.md); confirm a library failure surfaces as readable text rather than an error page (FR-026)

**Checkpoint**: The library is demonstrable to a person, not just to a test runner.

---

## Phase 5: User Story 3 - Swap the provider without touching consumer code (Priority: P3)

**Goal**: Prove the central promise of the library — changing the backend is a registration change.

**Independent Test**: Register a stand-in provider instead of the simulation; the same calling code, byte
for byte, is answered by the stand-in.

**Depends on**: US1 (needs the abstraction and a registration path).

- [X] T028 [US3] Create `tests/Demarco.FaceRecognize.Tests/Doubles/StandInFaceComparisonProvider.cs` — a test-only `IFaceComparisonProvider` with a distinct `ProviderName` and a configurable result, so it can return failures the simulation cannot. Test project only; it is **not** shipped (FR-020)
- [X] T029 [US3] Write `tests/Demarco.FaceRecognize.Tests/ProviderSwapTests.cs`: shared calling code, invoked once against the simulation and once against the stand-in, differing only in registration, produces results identified by the respective provider (US3 scenarios 1–2, SC-003); the stand-in returning each `FaceComparisonFailureReason` flows through `FaceComparer` unchanged and is logged with its reason code — the only place failure *behaviour* is exercised in this feature, since the simulation cannot fail
- [X] T030 [US3] Confirm by inspection that T028 required zero changes under `src/Demarco.FaceRecognize/` and record the result in the PR description (SC-004, US3 scenario 3, Principle I). If any core change was needed, the abstraction is wrong — stop and fix it before merging

**Checkpoint**: Swappability is enforced by a test that fails when someone breaks it, rather than asserted in a document.

---

## Phase 6: Polish & Cross-Cutting Concerns

- [X] T031 [P] Create `README.md` at repository root: what the library does, the simulation warning, install, DI and direct-construction usage, and the "we report a percentage, you choose the threshold" rule (FR-007)
- [X] T032 [P] Add `docs/quickstart.md` from [quickstart.md](./quickstart.md), or link it from the README, so SC-001's "written instructions only" path exists in the repo
- [X] T033 [P] Document in `src/Demarco.FaceRecognize.Simulation/README.md` that no real backend version was verified against, because none is used (Principle V's backend-version rule, honoured honestly rather than skipped)
- [X] T034 Review every public type for XML docs (constitution definition of done); confirm `GenerateDocumentationFile` produces no warnings under warnings-as-errors
- [X] T035 Run `dotnet test` and confirm all tests pass offline with no network access (Principle III)
- [X] T036 Walk [quickstart.md](./quickstart.md) start to finish on a clean clone and time it against SC-001's 10-minute budget; fix the instructions if it overruns
- [X] T037 Confirm the Complexity Tracking table in [plan.md](./plan.md) still matches reality, and that the Principle III deviation row carries its expiry condition for the first real-backend feature

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies — start immediately
- **Foundational (Phase 2)**: Depends on Setup — BLOCKS all user stories
- **User Story 1 (Phase 3)**: Depends on Foundational — no dependency on other stories
- **User Story 2 (Phase 4)**: Depends on US1 — needs a resolvable `IFaceComparer`
- **User Story 3 (Phase 5)**: Depends on US1 — needs the abstraction and a registration path
- **Polish (Phase 6)**: Depends on all desired stories

### A deliberate departure from the template

The template's ideal is user stories that are independent of each other. Here US2 and US3 genuinely depend
on US1, and pretending otherwise would be dishonest: this feature's deliverable *is* a contract, and a web
page and a swap test are both things you can only do to a contract that exists. US1 remains a complete MVP
on its own, and US2 and US3 are independent **of each other** — they can be built in parallel by different
people once US1 lands.

### Within Each User Story

- Tests written and failing on assertions before implementation (Principle III, and see the C# note above)
- Contract types before behaviour; behaviour before registration; registration before the web harness

### Parallel Opportunities

- Setup: T003–T006 and T008 are all `[P]`
- Foundational: T010, T013, T014 are `[P]` — different files, no shared state
- US1: all four test files (T015–T018) are `[P]`; the two DI extension files (T021, T022) are `[P]`
- Polish: T031, T032, T033 are `[P]`
- Across stories: once US1 completes, US2 and US3 can proceed simultaneously

## Parallel Example: User Story 1

```bash
# Launch all four US1 test files together:
Task: "Write FaceComparerTests.cs in tests/Demarco.FaceRecognize.Tests/"
Task: "Write SimulationProviderTests.cs in tests/Demarco.FaceRecognize.Tests/"
Task: "Write LoggingTests.cs in tests/Demarco.FaceRecognize.Tests/"
Task: "Write RegistrationTests.cs in tests/Demarco.FaceRecognize.Tests/"
```

## Implementation Strategy

### MVP First (User Story 1 only)

1. Phase 1: Setup
2. Phase 2: Foundational — the contract
3. Phase 3: User Story 1
4. **STOP and VALIDATE**: the library is usable and its contract is proven by tests
5. This is a legitimate stopping point — a consumer could integrate against it today

### Incremental Delivery

1. Setup + Foundational → contract exists
2. US1 → library works (MVP)
3. US2 → demonstrable in a browser
4. US3 → swappability enforced by a test
5. Polish → documentation and the SC-001 timing check

### Parallel Team Strategy

US1 is on the critical path and cannot be parallelised away. Once it lands, one developer takes US2 (web)
and another takes US3 (swap test) with no overlap in files.

---

## Notes

- **Where the risk actually sits**: the simulation can never fail, so T029 — the stand-in provider driving
  each failure reason through `FaceComparer` — is the *only* task in this feature that exercises failure
  behaviour end to end. If you cut one thing, do not cut that one.
- T030 is a genuine gate, not a formality. Needing to touch the core to add the stand-in means Principle I is
  already broken, and the cheapest moment to discover that is now, before a real backend exists.
- Commit after each task or logical group.
- Total: 37 tasks. US1: 8 · US2: 5 · US3: 3 · Setup: 9 · Foundational: 5 · Polish: 7.
