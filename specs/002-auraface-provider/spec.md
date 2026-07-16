# Feature Specification: Real Face Recognition via AuraFace

**Feature Branch**: `002-auraface-provider`
**Created**: 2026-07-15
**Status**: Draft
**Input**: User description: "Agora vamos implementar o reconhecimento facial com a biblioteca AuraFace"

## What AuraFace actually is

Establishing this up front, because it reshapes the feature and contradicts the phrase "a biblioteca
AuraFace" in the request.

AuraFace is **not a library**, and there is **no .NET binding for it**. It is a set of ONNX model files
published by fal.ai on Hugging Face under Apache 2.0 — an ArcFace-style recognition model trained on
commercially usable data, offered as a drop-in replacement for InsightFace's non-commercially-licensed
`antelopev2`. Its official tooling is the InsightFace Python library.

Consequences that drive this whole specification:

- Consuming it from .NET means **running the ONNX models directly and implementing the surrounding
  pipeline ourselves**: face detection, landmark-based alignment, embedding, and comparison. None of that
  comes for free the way `FaceAnalysis(name="auraface")` gives it to a Python caller.
- The model set is **428 MB** across seven files. This feature needs two of them: the detector
  (`scrfd_10g_bnkps.onnx`, 16.9 MB) and the recognition model (`glintr100.onnx`, **261 MB**).
- **261 MB is larger than both hard limits that would let us ship it conveniently**: NuGet.org caps a
  package at 250 MB, and GitHub rejects files over 100 MB without LFS. The model cannot be bundled in the
  package and cannot be committed to this repository. That is not a preference — it forecloses options,
  and it is why Question 1 below exists.
- The model card discloses that **efficacy varies by ethnicity**. For a biometric library this is a
  material fact about the product, not a footnote.

The Apache 2.0 licence is the good news: unlike the original ArcFace weights, AuraFace is usable
commercially without a separate licence.

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Compare two photographs and get a real answer (Priority: P1)

An application developer hands the library two photographs of faces and gets back a similarity percentage
that actually reflects whether the faces resemble each other — high for two photos of the same person, low
for two photos of different people. The same calling code they wrote against the simulation, unchanged.

**Why this priority**: This is the entire point of the library, and the first time it does the thing its
name promises. Everything else here supports it.

**Independent Test**: Run a comparison over committed fixture images: two photos of the same person score
substantially higher than two photos of different people, and the ordering is stable across runs.

**Acceptance Scenarios**:

1. **Given** two different photographs of the same person, **When** a comparison is requested, **Then** the
   result reports success with a similarity percentage materially higher than the same-run score for two
   different people.
2. **Given** photographs of two different people, **When** a comparison is requested, **Then** the result
   reports success with a materially lower similarity percentage.
3. **Given** the identical image supplied as both inputs, **When** a comparison is requested, **Then** the
   result reports success at or near the top of the scale.
4. **Given** a photograph containing no face, **When** a comparison is requested, **Then** the result
   reports failure identifying *which* image lacked a face, and carries no similarity value.
5. **Given** a photograph containing more than one face, **When** a comparison is requested, **Then** the
   result reports failure with the multiple-faces reason.
6. **Given** a file that is not a readable image, **When** a comparison is requested, **Then** the result
   reports failure with the invalid-image reason, and no exception is thrown.
7. **Given** any comparison, **When** it completes, **Then** the result identifies the provider as AuraFace
   and never as a simulation.
8. **Given** the same pair of images, **When** compared repeatedly, **Then** the percentage is identical
   every time.

---

### User Story 2 - Point the library at the models and be told plainly when it cannot find them (Priority: P2)

An application developer configures where the AuraFace model files live. If they are absent, unreadable, or
not the expected models, the developer is told at startup, in terms that say what to do about it.

**Why this priority**: A 261 MB dependency that cannot ship inside the package is the single most likely
thing to go wrong for a first-time user, and the failure lands during setup rather than during analysis. A
comparison that fails at runtime because a file is missing would be an analysis outcome, which it is not —
it is misconfiguration, and the contract already draws that line.

**Independent Test**: Start an application with a valid model location and confirm comparisons work; start
one with a missing, empty, or wrong location and confirm it fails at startup with a message naming the
problem and the fix.

**Acceptance Scenarios**:

1. **Given** a correctly populated model location, **When** the application starts, **Then** the provider is
   usable and comparisons succeed.
2. **Given** a model location that does not exist, **When** the application starts, **Then** it fails with a
   message naming the missing path and how to obtain the models — not with a failure result at comparison
   time.
3. **Given** a model location missing one required file, **When** the application starts, **Then** the error
   names the specific missing file.
4. **Given** a model file that exists but is not a loadable model, **When** the application starts, **Then**
   the error distinguishes "corrupt or wrong file" from "file not found".
5. **Given** no model location configured at all, **When** the application starts, **Then** the error says
   which setting is required.

---

### User Story 3 - Swap the web harness from simulation to real recognition (Priority: P3)

A developer changes the harness from the simulated provider to AuraFace by changing registration only. The
page, the page model, and every line that requests a comparison are untouched.

**Why this priority**: This is the moment the library's central claim gets tested against reality rather
than against another stub. Feature 001 asserted that swapping providers costs nothing; a real backend with
model files, disk paths, native inference, and startup validation is the first honest test of that claim.
If the abstraction leaks, it leaks here — and finding that out is worth more than the harness change itself.

**Independent Test**: Change only the provider registration in the harness, restart, upload two photos, and
confirm a real percentage appears and the page reports AuraFace as the provider — with `git diff` showing no
change to any comparison-requesting file.

**Acceptance Scenarios**:

1. **Given** the harness running on the simulation, **When** the registration is changed to AuraFace and the
   application restarted, **Then** uploads produce real similarity percentages and the page names AuraFace
   as the provider.
2. **Given** the swap, **When** the diff is inspected, **Then** no file containing comparison-requesting code
   was modified.
3. **Given** the AuraFace provider was added, **When** the diff is inspected, **Then** no file in the core
   package was modified.
4. **Given** a real failure the simulation could never produce — a photo with no face — **When** it is
   uploaded, **Then** the page displays the readable failure message it has carried, unexercised, since
   feature 001.

---

### Edge Cases

- What happens when a face is present but very small, heavily rotated, or in profile? The provider must
  either detect it or report no-face — never crash, and never silently compare something that is not a face.
- What happens when an image is enormous (e.g. 8000×6000)? The comparison must complete or fail cleanly, not
  exhaust memory.
- What happens with a greyscale image, or one with an alpha channel, or an animated format's first frame?
- What happens when two comparisons run concurrently? Results must not interfere. Native inference sessions
  have thread-affinity constraints that a naive implementation will get wrong under load.
- What happens when cancellation is requested mid-inference? Native work is not always interruptible; the
  caller must still be released and no state corrupted.
- What happens when the same provider instance is used for thousands of comparisons? Memory must not grow
  without bound.
- What happens when a face is detected but the detector's confidence is marginal? The threshold between "a
  face" and "not a face" is a real decision with false-positive consequences.
- What happens if a caller supplies two photos of the *same* person taken decades apart, or one with heavy
  occlusion? A low score is a correct answer, not a bug — but this must be documented so it is not read as one.

## Requirements *(mandatory)*

### Functional Requirements

**Recognition**

- **FR-001**: The library MUST provide a provider that performs real face recognition using the AuraFace
  models, and MUST NOT alter the existing public contract to do so.
- **FR-002**: The provider MUST detect a face in each image, align it, produce an embedding, and report the
  similarity between the two embeddings on the existing 0–100 scale.
- **FR-003**: The similarity mapping from the model's native metric onto 0–100 MUST be documented, MUST be
  monotonic (a more similar pair never scores lower), and MUST be covered by tests.
- **FR-004**: The similarity percentage MUST be the cosine similarity between the two normalised embeddings,
  with negative values clamped to zero, expressed on the 0–100 scale. A cosine of 0 or below reports 0; a
  cosine of 1 reports 100.
- **FR-004a**: The documentation MUST state plainly that this percentage is **not** a probability that the
  two faces belong to the same person, and MUST NOT be presented as a confidence level. Clamping makes the
  number readable, not calibrated: it is a monotonic restatement of the model's metric and nothing more.
- **FR-004b**: The clamping boundary MUST be covered by tests — a negative cosine reports exactly 0 and
  still reports success, because "these faces are dissimilar" is a successful analysis, not a failure.
- **FR-005**: The provider MUST report `NoFaceDetectedInFirstImage` or `NoFaceDetectedInSecondImage`
  identifying which image was at fault, rather than a generic failure.
- **FR-006**: The provider MUST report `MultipleFacesDetected` when an image contains more than one face,
  rather than silently picking one. Picking the largest face would be a guess about intent the caller never
  authorised.
- **FR-007**: The provider MUST report `InvalidImage` for unreadable, corrupt, or unsupported input, and
  MUST NOT throw for it.
- **FR-008**: The provider MUST report `ProviderFailure` when inference itself fails.
- **FR-009**: The provider MUST identify itself as AuraFace, distinctly from the simulation.
- **FR-010**: The same pair of images MUST always produce the same percentage, within a documented tolerance.
- **FR-011**: The provider MUST honour cancellation and MUST NOT block the caller indefinitely.
- **FR-012**: The provider MUST be safe for concurrent use, or MUST document and enforce a lifetime that
  makes concurrent misuse impossible.

**Model files**

- **FR-013**: The consumer MUST supply the location of the model files through configuration. The library
  MUST NOT download them, MUST NOT reach the network at any point, and MUST NOT search the filesystem for
  them. Where the models live is the consumer's decision, stated explicitly, never inferred.
- **FR-013a**: The documentation MUST state where to obtain the models, which specific files are required,
  and their sizes — so that the 261 MB is a known cost before the first run rather than a surprise during it.
- **FR-013b**: The library MUST NOT redistribute the model files. Consumers obtain them under Apache 2.0
  themselves.
- **FR-014**: The provider MUST validate the model location at startup and MUST fail there — not at
  comparison time — when models are missing, unreadable, or unloadable. A missing model is misconfiguration,
  not an analysis outcome.
- **FR-015**: Startup errors MUST name the specific problem (which path, which file) and state how to obtain
  the models.
- **FR-016**: The provider MUST NOT require the consumer to install Python, InsightFace, or any non-.NET
  toolchain.
- **FR-017**: The library MUST document the AuraFace model version it was verified against.
- **FR-018**: The library MUST NOT bundle the model files in its package, and MUST NOT commit them to this
  repository. Both are foreclosed by size limits.

**Privacy and honesty**

- **FR-019**: The provider MUST NOT write image bytes, face crops, embeddings, or landmarks to logs or to
  disk. Embeddings are biometric data and MUST be treated as such.
- **FR-020**: Images and embeddings MUST be transient — never cached, never persisted, never transmitted.
- **FR-021**: The library MUST disclose, in its documentation, that AuraFace's accuracy varies by ethnicity,
  as the model's own card states. A biometric library that hides its known failure modes is a liability to
  the people it is used on.
- **FR-022**: The library MUST NOT report a match verdict, and MUST NOT publish a recommended threshold as
  though it were universally correct. Threshold selection stays with the caller.

**Testing (Principle III deviation expires here)**

- **FR-023**: This feature MUST build the shared provider contract test suite deferred by feature 001,
  covering at minimum: same person, different people, no face in the first image, no face in the second
  image, multiple faces, corrupt input, and empty input.
- **FR-024**: The AuraFace provider MUST pass that suite in full.
- **FR-025**: Fixture images MUST be committed and MUST be cleared for redistribution — public-domain or
  synthetic. Real customer or employee photographs MUST NOT be used.
- **FR-026**: Tests requiring the model files MUST be isolated behind an explicit trait and skipped by
  default, so that the default build stays offline and green on a machine that has never downloaded 261 MB.
- **FR-027**: The suite MUST be executable against any provider, so the next backend inherits it.

**Continuity**

- **FR-028**: The simulation provider MUST continue to exist and pass everything it passes today. It remains
  the way to run tests and demos without the models.
- **FR-029**: Adding this provider MUST require zero changes to the core package.

### Key Entities

- **Model set**: The AuraFace ONNX files on disk — a detector and a recognition model. Located by
  configuration, validated at startup, loaded once, shared across comparisons.
- **Face detection**: Locating exactly one face in an image, with the landmarks needed to align it. The step
  that decides no-face and multiple-faces outcomes.
- **Embedding**: The numeric representation of an aligned face. **Biometric data** — transient, never logged,
  never stored.
- **Similarity**: The comparison of two embeddings, mapped onto the contract's 0–100 scale by a documented,
  monotonic rule.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Across the committed fixtures, every same-person pair scores higher than every different-person
  pair — a clean separation with no overlap.
- **SC-002**: Every outcome in the shared contract suite is reachable and covered, including each failure
  reason the simulation could never produce.
- **SC-003**: Switching the harness from simulation to AuraFace changes only registration — zero lines of
  comparison-requesting code, verified by diff.
- **SC-004**: Adding this provider changes zero lines in the core package, verified by diff.
- **SC-005**: The default `dotnet test` run passes offline on a machine with no model files present.
- **SC-006**: No image bytes, embeddings, landmarks, or crops appear in log output, verified by test.
- **SC-007**: Repeated comparison of the same pair yields an identical percentage across runs and restarts.
- **SC-008**: A developer with no prior context can go from a clean clone to a real comparison in the browser
  by following written instructions only, including obtaining the models. The download itself is excluded
  from any time budget — it depends on their connection, not on us — but every step they must *decide* is
  written down.
- **SC-008a**: A same-person pair scores at least 25 percentage points above a different-person pair across
  the committed fixtures, so the clamped scale demonstrably separates the two cases rather than merely
  ordering them.
- **SC-009**: Every startup failure mode (missing path, missing file, corrupt file, unconfigured) produces a
  message that names the problem and the fix, verified by test.
- **SC-010**: A thousand sequential comparisons on one provider instance complete without unbounded memory
  growth.
- **SC-011**: The published documentation states the model version verified against and the ethnicity-related
  accuracy limitation.

## Assumptions

- **AuraFace is a model set, not a library, and has no .NET binding.** This feature therefore implements the
  inference pipeline — detection, alignment, embedding, comparison — in .NET over the ONNX models. The
  request's phrase "a biblioteca AuraFace" does not correspond to a thing that exists.
- Only the detector and the recognition model are needed. The 3D landmark, dense landmark, and gender/age
  models in the AuraFace release are out of scope — this library compares two faces and does nothing else.
- Recognition runs locally on CPU. No network call is made at comparison time. GPU acceleration is out of
  scope for this feature.
- Exactly one face per image is the contract. Multiple faces is an error, not a best-match search. Face
  search, enrolment, batch comparison, and liveness detection remain out of scope.
- Accuracy is bounded by AuraFace itself, which its authors state does not match the original ArcFace and
  varies by ethnicity. This feature does not attempt to improve on the model; it exposes it honestly.
- The percentage is not a probability that two faces are the same person. Clamping the cosine at zero
  (FR-004) makes the number read sensibly — strangers land low instead of near 50% — but it calibrates
  nothing. Callers still pick their own threshold, and the documentation must not let the friendlier number
  imply otherwise.
- Consumers are trusted to place the model files somewhere sensible and to keep them intact. The library
  validates that the files are present and loadable (FR-014), not that they are the *right* models — a
  substituted ArcFace variant of the same shape would load and silently produce different scores. Guarding
  against that would mean checksumming 261 MB at startup, which costs more than it protects here.
- Amazon Rekognition remains out of scope. This feature's value to that eventual work is the evidence it
  produces about whether the abstraction survives a real backend.
- Model files are obtained by the consumer under Apache 2.0. The library does not redistribute them.

## Constitution Alignment

- **Principle III's deferred contract suite and fixtures expire with this feature.** FR-023 through FR-027
  discharge the deviation recorded in `specs/001-library-skeleton/plan.md`. That Complexity Tracking row is
  to be deleted, not carried forward.
- **Principle V's backend-version rule becomes real here** (FR-017). Feature 001 honoured it by recording
  "none"; this feature must record an actual version.
- **Principle I faces its first genuine test.** Everything before this was one stub checked against another.
  If the core needs to change to accommodate a real backend, that is the finding — and the spec says to stop
  and fix the abstraction rather than work around it (FR-029, SC-004).
