---

description: "Task list for 003-rekognition-provider"
---

# Tasks: Amazon Rekognition Provider, and a Separate Harness

**Input**: Design documents from `/specs/003-rekognition-provider/`
**Prerequisites**: [plan.md](./plan.md), [spec.md](./spec.md), [research.md](./research.md), [data-model.md](./data-model.md), [contracts/public-api.md](./contracts/public-api.md)

**Tests**: Required. FR-028–FR-031 mandate them, SC-002/006/007/008 each say "verified by test", and
Constitution Principle III is test-first. Every test here runs on every build — none call the real service.

**Organization**: Grouped by user story. US1 and US2 are both P1; US2 depends on US1.

## Format: `[ID] [P?] [Story] Description`

- **[P]**: Can run in parallel (different files, no dependencies)
- **[Story]**: Which user story this task belongs to (US1, US2, US3)

## Path Conventions

New package at `src/Demarco.FaceRecognize.Rekognition/`. New harness at
`samples/Demarco.FaceRecognize.RekognitionSample/`.

**Two directories must not be touched**, and both are verified by diff:

- `src/Demarco.FaceRecognize/` — SC-004
- `samples/Demarco.FaceRecognize.WebSample/` — SC-005

## Read this before starting

**The risk has moved.** Feature 002 could fail silently in its maths — wrong un-letterboxing produced
plausible detections and useless embeddings. There is no maths here. The risk now is that **our reading of
the AWS API documentation is wrong**, and the fake will faithfully confirm whatever we believed while writing
it. No test in this repository can contradict it.

That makes two things load-bearing: the mapping table in [data-model.md](./data-model.md), which every test
here encodes, and the manual check documented in T038, which is the only thing that ever touches the real
service.

---

## Phase 1: Setup

- [X] T001 Create `src/Demarco.FaceRecognize.Rekognition/Demarco.FaceRecognize.Rekognition.csproj` referencing the core project only — no reference to the Simulation or AuraFace packages
- [X] T002 Add the `AWSSDK.Rekognition` package reference to `src/Demarco.FaceRecognize.Rekognition/Demarco.FaceRecognize.Rekognition.csproj`. It is the only new dependency — no image library, because this provider never decodes an image (D10)
- [X] T003 Add `InternalsVisibleTo` for `Demarco.FaceRecognize.Tests` to `src/Demarco.FaceRecognize.Rekognition/Demarco.FaceRecognize.Rekognition.csproj`, so `RekognitionErrorMapper` can be tested directly rather than only through outcomes
- [X] T004 Add the project to `Demarco.FaceRecognize.slnx` and add a project reference from `tests/Demarco.FaceRecognize.Tests/Demarco.FaceRecognize.Tests.csproj`
- [X] T005 Verify `dotnet build` succeeds with warnings-as-errors still active

**Checkpoint**: New package builds and is wired in

---

## Phase 2: Foundational (Blocking Prerequisites)

**Purpose**: The fake. Every test in this feature depends on it, because nothing calls the real service.

**⚠️ CRITICAL**: No user story work can begin until this phase is complete

- [X] T006 Create `tests/Demarco.FaceRecognize.Tests/Doubles/FakeAmazonRekognition.cs` implementing `IAmazonRekognition` (D6): `CompareFacesAsync` returns a programmed response or throws a programmed exception, records the request it received, and every other member throws `NotSupportedException` — a better failure than a mock's silent default if the provider ever calls something unexpected. **Note**: `IAmazonRekognition` is wide (~60 members), so this is a large but mechanical file. If it proves unwieldy, the fallback is subclassing `AmazonRekognitionClient`, whose methods are virtual
- [X] T007 [P] Create `tests/Demarco.FaceRecognize.Tests/Doubles/RekognitionResponses.cs` — builders for realistic `CompareFacesResponse` shapes: a single match at a given similarity, several matches, an empty match list. Realistic responses are what FR-029 requires; a fake fed unrealistic data tests nothing
- [X] T008 Verify `dotnet test` still passes offline

**Checkpoint**: The fake exists and can drive every case in the mapping table

---

## Phase 3: User Story 1 - Compare two photographs using Rekognition (Priority: P1) 🎯 MVP

**Goal**: The third provider, behind the unchanged contract.

**Independent Test**: Drive the fake through every row of the mapping table and assert the contract result.

### Tests for User Story 1

> **Write these FIRST, ensure they FAIL on assertions before implementing**

- [X] T009 [P] [US1] Write `tests/Demarco.FaceRecognize.Tests/Rekognition/RekognitionRequestTests.cs`: **`SimilarityThreshold` is sent as `0`** — the single most consequential line in the feature (D2); leave the service default of 80 and a genuine 45% match returns an empty list, which we would report as "no match" for a real low score. Also assert `QualityFilter` is `NONE`, and that both images are attached as bytes
- [X] T010 [P] [US1] Write `tests/Demarco.FaceRecognize.Tests/Rekognition/RekognitionMappingTests.cs` covering **every row** of the table in [data-model.md](./data-model.md): success with one match; success with several matches taking the **maximum** (FR-005a); `InvalidParameterException` → `NoFaceDetectedInFirstImage`; `InvalidImageFormatException` and `ImageTooLargeException` → `InvalidImage`; throttling, quota, internal-server and access-denied → `ProviderFailure`; cancellation rethrown, never a result
- [X] T011 [P] [US1] Write `tests/Demarco.FaceRecognize.Tests/Rekognition/RekognitionSizeLimitTests.cs`: an image over `MaxImageBytes` returns `InvalidImage` **without the fake ever being called** — rejecting locally saves a round trip and possibly a billed call (D4)
- [X] T012 [P] [US1] Write `tests/Demarco.FaceRecognize.Tests/Rekognition/RekognitionOwnershipTests.cs`: a provider given a client does **not** dispose it; a provider that built its own client does. Disposing a client the consumer still uses would be a bug we caused (D1)
- [X] T013 [P] [US1] Write `tests/Demarco.FaceRecognize.Tests/Rekognition/RekognitionEmptyMatchTests.cs`: a response with an empty `FaceMatches` at threshold 0 returns `ProviderFailure`, **not `0%`** — reporting zero would invent a measurement we never received, the same reasoning that makes a failure carry `null` rather than `0` in the core
- [X] T014 [P] [US1] Write `tests/Demarco.FaceRecognize.Tests/Contract/RekognitionContractTests.cs`, inheriting **`FaceComparisonProviderContractTests`** (the universal layer) and **not** `RealRecognitionContractTests`. Document in the class why: against a fake, "does the same person score higher?" asserts only that the fake returned what the test told it to. **With a faked client, Rekognition sits in the simulation's test tier, not AuraFace's** (Complexity Tracking)

### Implementation for User Story 1

- [X] T015 [US1] Create `src/Demarco.FaceRecognize.Rekognition/RekognitionOptions.cs` per the contract: `Region` (required) and `MaxImageBytes` (default 5 MB). **No credentials property** — one would invite secrets into `appsettings.json`; the SDK's own chain resolves them (FR-013)
- [X] T016 [US1] Implement `src/Demarco.FaceRecognize.Rekognition/RekognitionErrorMapper.cs` — every row of the mapping table. This type is the product of the feature, which is why it is named and tested directly rather than buried in a private method. Makes T010 green
- [X] T017 [US1] Implement `src/Demarco.FaceRecognize.Rekognition/RekognitionComparisonProvider.cs`: two constructors (owns a client it builds; borrows one it is given), `ProviderName` is `"rekognition"`, buffer streams to `MemoryStream`, enforce the size cap locally, send `SimilarityThreshold = 0`, take `Max(Similarity)` explicitly rather than trusting the documented ordering (D3), and map failures through T016. Makes T009, T011, T012, T013 green
- [X] T018 [US1] Implement `src/Demarco.FaceRecognize.Rekognition/DependencyInjection/RekognitionServiceCollectionExtensions.cs`: `AddRekognitionProvider(Action<RekognitionOptions>)` and an overload taking a consumer-supplied `IAmazonRekognition`. Singleton; the container disposes it

### The divergences, asserted rather than hidden

- [X] T019 [US1] Write and pass `tests/Demarco.FaceRecognize.Tests/Rekognition/RekognitionDivergenceTests.cs` (SC-003): a response with several matches yields **success**, explicitly **not** `MultipleFacesDetected` — the opposite of AuraFace for the same input; and `InvalidParameterException` yields `NoFaceDetectedInFirstImage` **regardless of which image actually lacked a face**. These tests exist to pin the divergence in place so a future change to it is a deliberate act, not an accident
- [X] T020 [US1] Assert in `RekognitionDivergenceTests.cs` that the failure **message** for the no-face case states the service did not say which image (FR-006b). The code is a guess; the message must not be
- [X] T021 [P] [US1] Extend `tests/Demarco.FaceRecognize.Tests/LoggingTests.cs`: no image bytes and **no credentials** reach the log through this provider (FR-017, FR-019, SC-007). Pay attention to the access-denied path — a careless `ex.ToString()` on an AWS exception is exactly where an ARN leaks
- [X] T022 [US1] **Gate**: run `git diff` and confirm `src/Demarco.FaceRecognize/` is byte-identical (SC-004). Three backends now, none of which moved the core. If this one did, the abstraction leaked and the fix is the abstraction

**Checkpoint**: MVP. The third provider works and its divergences are pinned by tests.

---

## Phase 4: User Story 2 - A separate harness for Rekognition (Priority: P1)

**Goal**: A second web app, wired to Rekognition. The existing one untouched.

**Independent Test**: Run the new harness, submit two photographs, see a result naming Rekognition. Run the
old harness, confirm it is unchanged.

**Depends on**: US1.

- [X] T023 [US2] Create `samples/Demarco.FaceRecognize.RekognitionSample/Demarco.FaceRecognize.RekognitionSample.csproj` — an ASP.NET Core Razor Pages project referencing core + Rekognition, `IsPackable=false`
- [X] T024 [US2] Create `samples/Demarco.FaceRecognize.RekognitionSample/Program.cs` registering `AddFaceRecognize().AddRekognitionProvider(...)` reading the region from configuration, plus the multipart size limit
- [X] T025 [US2] Create `samples/Demarco.FaceRecognize.RekognitionSample/Pages/Index.cshtml.cs` — cloned in shape from the existing harness (D8). ~150 duplicated lines is deliberate: sharing them would mean editing the existing sample, which FR-021 forbids and SC-005 verifies
- [X] T026 [US2] Create `samples/Demarco.FaceRecognize.RekognitionSample/Pages/Index.cshtml` with a banner that says, where a person actually reads it, that **submitted images are sent to Amazon** (FR-026, SC-011), and that this provider does not behave identically to AuraFace
- [X] T027 [US2] Add `appsettings.json` to `samples/Demarco.FaceRecognize.RekognitionSample/` with the `Rekognition:Region` key documented and empty by default, so the setting is discoverable rather than hidden in a comment. When unset, the page must say what is missing rather than fail opaquely (FR-023)
- [X] T028 [US2] **Gate**: run `git diff` and confirm `samples/Demarco.FaceRecognize.WebSample/` is byte-identical to feature 002 (SC-005)

**Checkpoint**: Rekognition is runnable by a person.

---

## Phase 5: User Story 3 - Be told what a misconfigured setup is missing (Priority: P2)

**Goal**: Three misconfigurations, three actionable messages.

**Independent Test**: Drive the fake with each failure; assert each message names its own problem.

**Depends on**: US1.

- [X] T029 [US3] Write `tests/Demarco.FaceRecognize.Tests/Rekognition/RekognitionMisconfigurationTests.cs` (SC-008): absent credentials names how credentials are looked up; `AccessDeniedException` names the `rekognition:CompareFaces` action rather than saying "access denied"; an unusable region names the region. Assert none of them leak a credential
- [X] T030 [US3] Extend `src/Demarco.FaceRecognize.Rekognition/RekognitionErrorMapper.cs` with those three messages. Makes T029 green
- [X] T031 [US3] Add an empty-`Region` guard to `src/Demarco.FaceRecognize.Rekognition/RekognitionOptions.cs` validation, thrown from the provider constructor — the **only** thing checkable without a billed call, and the reason startup validation cannot do more here (data-model Lifetimes)

**Checkpoint**: Misconfiguration is diagnosable without a debugger — as far as it can be, without spending money.

---

## Phase 6: Polish & Cross-Cutting Concerns

- [X] T032 [P] Create `src/Demarco.FaceRecognize.Rekognition/README.md`: the **divergence table** (several faces, second-image no-face, formats, size, failure timing), that images are **sent to Amazon**, the cost per comparison, AWS's own human-review guidance (FR-020), and the backend version verified against — which per FR-031 must say the uncomfortable part: **verified against the API documentation, not against the service**
- [X] T033 [P] Update the root `README.md`: three providers now, a comparison table of what each costs and where the images go, and a pointer to the divergence table. The "Amazon Rekognition — not implemented" row goes
- [X] T034 [P] Copy `specs/003-rekognition-provider/quickstart.md` to `docs/rekognition-quickstart.md`, or link it from the README
- [X] T035 Review every public type in `src/Demarco.FaceRecognize.Rekognition/` for XML docs; confirm the build is clean under warnings-as-errors
- [X] T036 Run `dotnet test` (offline, green, includes every Rekognition test) and `dotnet test --settings tests/Demarco.FaceRecognize.Tests/with-models.runsettings` (AuraFace still green); confirm both in the PR description
- [X] T037 Run both harnesses and confirm each names its provider; confirm the AuraFace harness still falls back to the simulation with nothing configured
- [X] T038 Document the **manual verification** in `src/Demarco.FaceRecognize.Rekognition/README.md`: one real comparison against a real AWS account covering same-person, different-people, no-face, and several-faces. **This is the only thing that ever touches the real service** — everything else in this repository confirms our reading of the documentation back to us
- [X] T039 Confirm the Principle III deviation row in [plan.md](./plan.md) carries its expiry condition, and that nothing in the repository implies Rekognition's recognition is verified
- [X] T040 Re-read the Complexity Tracking divergence table against what was actually built, and correct it if the implementation revealed a fourth disagreement

---

## Dependencies & Execution Order

### Phase Dependencies

- **Setup (Phase 1)**: No dependencies
- **Foundational (Phase 2)**: Depends on Setup — BLOCKS everything, because nothing can be tested without the fake
- **User Story 1 (Phase 3)**: Depends on Foundational
- **User Story 2 (Phase 4)**: Depends on US1
- **User Story 3 (Phase 5)**: Depends on US1 — refines the mapper US1 created
- **Polish (Phase 6)**: Depends on all stories

### Two P1 stories

US1 and US2 are both P1 and US2 depends on US1, so they are not parallel. US2 earns P1 because a provider
nobody can run is a provider nobody checks — and with the real service untested, being able to point a browser
at it is more than a demo.

### Within Each User Story

- Tests before implementation, failing on assertions
- The mapper before the provider; the provider before registration; registration before the harness

### Parallel Opportunities

- Foundational: T007 is `[P]`
- US1 tests: T009–T014 are all `[P]` — six different files, one shared fake
- US1: T021 is `[P]` with the implementation tasks
- Polish: T032, T033, T034 are `[P]`

## Parallel Example: User Story 1 tests

```bash
# All six drive the same fake through different cases:
Task: "Write RekognitionRequestTests.cs in tests/Demarco.FaceRecognize.Tests/Rekognition/"
Task: "Write RekognitionMappingTests.cs in tests/Demarco.FaceRecognize.Tests/Rekognition/"
Task: "Write RekognitionSizeLimitTests.cs in tests/Demarco.FaceRecognize.Tests/Rekognition/"
Task: "Write RekognitionOwnershipTests.cs in tests/Demarco.FaceRecognize.Tests/Rekognition/"
Task: "Write RekognitionEmptyMatchTests.cs in tests/Demarco.FaceRecognize.Tests/Rekognition/"
Task: "Write RekognitionContractTests.cs in tests/Demarco.FaceRecognize.Tests/Contract/"
```

## Implementation Strategy

### MVP First (User Story 1)

1. Phase 1: Setup
2. Phase 2: Foundational — the fake
3. Phase 3: User Story 1
4. **STOP and VALIDATE**: the mapping table is fully covered and the core is byte-identical
5. A consumer could use it — with the caveats in the divergence table

### Incremental Delivery

1. Setup + Foundational → the fake exists
2. US1 → the provider works and its divergences are pinned (MVP)
3. US2 → a person can run it
4. US3 → misconfiguration is diagnosable
5. Polish → the documentation says what is not tested

---

## Notes

- **T009 is the sleeper.** `SimilarityThreshold = 0` looks like a tuning knob. It is what makes this provider
  report *similarity* rather than *matches*. Someone will "helpfully" raise it to the recommended 80 one day,
  and no test that only checks high-similarity pairs would catch it. T009 would.
- **T019 and T020 assert things that are wrong.** That is intentional. The divergences are decisions, and a
  test that pins a decision turns a future change into a deliberate act instead of an accident.
- **T038 is not documentation polish.** It is the only verification this provider will ever get against the
  real service. If one task here gets cut, do not let it be that one.
- **T022 and T028 are real gates**, not formalities — the core and the existing harness are deliverables that
  must not move.
- Total: 40 tasks. Setup: 5 · Foundational: 3 · US1: 14 · US2: 6 · US3: 3 · Polish: 9.
