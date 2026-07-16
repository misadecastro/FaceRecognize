# Feature Specification: Amazon Rekognition Provider, and Switching Between Providers

**Feature Branch**: `003-rekognition-provider`
**Created**: 2026-07-15
**Status**: Draft
**Input**: User description: "agora vamos implementar o provedor que utiliza o aws rekognition, ajuste também o projeto samples web, para que seja possivel chavear entre os dois provedores para testar"

## Where Rekognition disagrees with our contract

Feature 002's contract document ended by saying that one backend is one data point, that it was a *local*
one, and that "Amazon Rekognition — remote, paid, quota-limited, with its own scale — may still have
something to say about a contract shaped entirely by local inference."

It has three things to say. They are the substance of this feature, and two of them cost money to resolve.

**1. Rekognition silently picks the largest face in the source image.** From its own documentation: *"If the
source image contains multiple faces, the service detects the largest face and compares it with each face
detected in the target image."* Our contract requires `MultipleFacesDetected` and explicitly forbids
"silently pick the biggest" — AuraFace refuses, by design, because choosing is inventing an intent the caller
never expressed. Rekognition chooses. Left alone, the two providers would give **different answers to the
same two images**, which is precisely what the library exists to prevent.

**2. When no face is found, Rekognition does not say which image.** It raises one generic error for "no faces
in the source *or* target". Our contract distinguishes `NoFaceDetectedInFirstImage` from
`NoFaceDetectedInSecondImage`, and that distinction is the whole value of those codes — it tells the caller
which photograph to retake.

Both disagreements have the same fix and the same price: ask Rekognition to detect faces in each image
*first*, then compare. That turns one billed call into three. Question 1 is whether we pay it.

**3. Misconfiguration cannot be caught at startup.** AuraFace validates by loading model files off a disk, so
a bad path fails at boot. Credentials and permissions cannot be checked without making a billed API call. A
wrong IAM policy will surface during a comparison, not at startup — so the contract's line between
"misconfiguration is an exception" and "analytical failure is a result" lands differently here than it did
for AuraFace.

**What agrees, and is worth noting**: Rekognition already reports similarity on a 0–100 scale, so no mapping
is needed. Its threshold parameter accepts 0, which is what lets us read the raw score instead of only
matches above 80%. And `CompareFaces` is genuinely asynchronous I/O — the contract has been `async` with a
`CancellationToken` since feature 001, written for a backend that did not yet exist. That part fits.

**AWS's own warning, quoted because it belongs in this repository too**: *"If you plan to use CompareFaces to
make a decision that impacts an individual's rights, privacy, or access to services, we recommend that you
pass the result to a human for review and further validation before taking action."*

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Compare two photographs using Rekognition (Priority: P1)

An application developer configures Rekognition instead of AuraFace and gets back the same shape of answer:
success with a similarity percentage, or a failure with a reason. The code that requests the comparison is
the same code it has been since feature 001.

**Why this priority**: It is the feature. Everything else here supports or tests it.

**Independent Test**: Run a comparison over the committed fixtures against a real AWS account: two photos of
the same person score substantially higher than two photos of different people, and every failure reason in
the contract is reachable.

**Acceptance Scenarios**:

1. **Given** two photographs of the same person, **When** a comparison is requested, **Then** the result
   reports success with a similarity percentage materially higher than the same-run score for two different
   people.
2. **Given** photographs of two different people, **When** a comparison is requested, **Then** the result
   reports success with a materially lower percentage — not a failure. "Not the same person" is an answer.
3. **Given** a photograph with no face, **When** a comparison is requested, **Then** the result identifies
   **which** image lacked a face.
4. **Given** a photograph containing several faces, **When** a comparison is requested, **Then** the result
   reports the multiple-faces reason rather than silently comparing one of them.
5. **Given** a file that is not a readable image, **When** a comparison is requested, **Then** the result
   reports the invalid-image reason and no exception is thrown.
6. **Given** the backend is throttled or unavailable, **When** a comparison is requested, **Then** the result
   reports provider failure rather than leaking a vendor exception to the caller.
7. **Given** any comparison, **When** it completes, **Then** the result identifies the provider as
   Rekognition.
8. **Given** a comparison in flight, **When** the caller cancels, **Then** the in-flight request is abandoned
   and cancellation surfaces.

---

### User Story 2 - A separate harness for Rekognition (Priority: P1)

A developer runs a second, standalone web harness wired to Rekognition, uploads two photographs, and sees its
result. The existing AuraFace harness is untouched and keeps working. Comparing the two providers means
running both apps and looking at both screens.

**Why this priority**: It is how anyone sees Rekognition work at all. It ranks P1 alongside US1 because a
provider nobody can run is a provider nobody can check.

**Independent Test**: Start the Rekognition harness, submit two photographs, confirm the result names
Rekognition. Start the existing harness, confirm it is unchanged and still works.

**Acceptance Scenarios**:

1. **Given** Rekognition is configured, **When** the developer submits two photographs, **Then** the result is
   produced by Rekognition and the page says so.
2. **Given** Rekognition is not configured, **When** the page loads, **Then** it says what is missing rather
   than failing opaquely.
3. **Given** the Rekognition harness, **When** the page loads, **Then** it warns that submitted images are
   sent to a third party.
4. **Given** a comparison fails, **When** the page renders, **Then** the failure is readable and names the
   provider.
5. **Given** the existing AuraFace harness, **When** this feature is complete, **Then** it is byte-identical
   to how it shipped in feature 002.

---

### User Story 3 - Be told what a misconfigured Rekognition setup is missing (Priority: P2)

A developer with absent credentials, a wrong region, or an IAM policy lacking the required permission is told
what is wrong in terms they can act on — not a raw vendor stack trace.

**Why this priority**: Rekognition has more ways to be misconfigured than AuraFace, and unlike AuraFace none
of them can be caught at startup. It ranks below the others because a developer with a working AWS setup
never sees it — but the one without it sees nothing else.

**Independent Test**: Run with no credentials, with a bad region, and with a permission-less IAM role;
confirm each produces a message naming the problem.

**Acceptance Scenarios**:

1. **Given** no credentials are resolvable, **When** a comparison is attempted, **Then** the developer is told
   credentials are missing and how the library expects to find them.
2. **Given** credentials without the required permission, **When** a comparison is attempted, **Then** the
   message names the missing permission rather than saying "access denied".
3. **Given** a region where the service is unavailable, **When** a comparison is attempted, **Then** the
   message names the region.

---

### Edge Cases

- What happens when an image exceeds the size Rekognition accepts? The contract has no "too large" reason
  code, and adding one would be a core change — see Assumptions.
- What happens when an image is a format the library can read but Rekognition rejects? The two providers have
  different format support, so the same file can be valid for one and invalid for the other.
- What happens when the service throttles under concurrent comparisons? A throttle is transient; a caller
  re-submitting is reasonable, and the result must not look like a permanent failure.
- What happens when the network drops mid-request? The caller must not hang indefinitely.
- What happens when the caller cancels? An in-flight billed request may already have been charged; cancelling
  does not un-bill it.
- What happens when the same image is submitted as both inputs? Expected near-100%, and it costs the same as
  any other comparison.
- What happens to images in transit? They leave the machine. That is a material privacy difference from
  AuraFace that no amount of contract symmetry hides.

## Requirements *(mandatory)*

### Functional Requirements

**Recognition**

- **FR-001**: The library MUST provide a provider that performs face comparison using Amazon Rekognition, and
  MUST NOT alter the existing public contract to do so.
- **FR-002**: The provider MUST report similarity on the contract's 0–100 scale.
- **FR-003**: The provider MUST return the raw similarity score, not only scores above the service's default
  match threshold. A library that reports a percentage must report it, not a filtered subset.
- **FR-004**: The provider MUST NOT report a match verdict. Threshold selection stays with the caller.
- **FR-005**: The provider MUST make a single billed call per comparison and MUST accept the service's native
  face-selection behaviour. It MUST NOT spend extra calls to enforce the contract's one-face rule.
- **FR-005a**: When the service returns several matching faces, the provider MUST report the **highest**
  similarity among them.
- **FR-005b**: The provider therefore **does not report** `MultipleFacesDetected`. Where AuraFace refuses to
  choose, Rekognition chooses — the largest face in the first image, and the best match in the second. This is
  a deliberate, documented divergence between providers; see Assumptions and Provider Divergence.
- **FR-006**: The provider MUST map service errors onto the contract's existing reason codes and MUST NOT
  leak vendor exception types to the caller.
- **FR-006a**: When the service reports that no face was found, the provider MUST report
  `NoFaceDetectedInFirstImage`, because a single call cannot determine which image was at fault and no code
  for "one of them" exists.
- **FR-006b**: The failure **message** MUST state plainly that the service did not say which image lacked a
  face, so the human-readable half of the result is honest even though the machine-readable half is a guess.
  A consumer must not build "retake your first photograph" on this code for this provider.
- **FR-006c**: This imprecision MUST be documented in the provider README and in the divergence table below.
  It is the failure a real user hits most often — an unusable photograph — so it is the least comfortable
  place to be approximate, and therefore the most important one to write down.
- **FR-007**: Transient failures — throttling, quota, service errors — MUST be reported as provider failure
  results, not as exceptions.
- **FR-008**: The provider MUST identify itself as Rekognition, distinctly from AuraFace and the simulation.
- **FR-009**: The provider MUST honour cancellation and MUST NOT block the caller indefinitely on a stalled
  request.
- **FR-010**: The provider MUST be safe for concurrent use.
- **FR-011**: Adding this provider MUST require zero changes to the core package.
- **FR-012**: The provider MUST pass the shared contract suite feature 002 established, unmodified.

**Configuration and diagnosis**

- **FR-013**: Credentials MUST be supplied by the consumer through the vendor's own credential resolution or
  explicit configuration. The library MUST NOT read credentials from hardcoded paths and MUST NOT persist
  them.
- **FR-014**: The region MUST be configurable.
- **FR-015**: Missing credentials, insufficient permissions, and an unusable region MUST each produce a
  message naming that specific problem.
- **FR-016**: The library MUST document that, unlike the local provider, misconfiguration surfaces on first
  use rather than at startup — and why.
- **FR-017**: Credentials MUST NOT appear in logs, messages, or exceptions.

**Privacy — this provider sends images off the machine**

- **FR-018**: The library MUST document, prominently, that this provider transmits images to a third party,
  and that this is a material difference from the local provider.
- **FR-019**: The provider MUST NOT log, cache, or persist image bytes or the service's face data.
- **FR-020**: The library MUST surface the vendor's own guidance that decisions affecting a person's rights,
  privacy, or access to services should be reviewed by a human before action.

**The harness**

- **FR-021**: A **new, separate** harness project MUST be created for Rekognition. The existing harness MUST
  be left exactly as it is — zero changes.
- **FR-022**: Multi-provider support belongs to neither the library nor a harness. Each harness registers one
  provider, as consumers do today. No named- or keyed-provider capability is added to the core.
- **FR-023**: The Rekognition harness MUST say what is missing when it is not configured, rather than failing
  opaquely.
- **FR-024**: Each harness MUST name the provider that produced each result.
- **FR-025**: Each harness MUST consume the library through its public entry points only.
- **FR-026**: The Rekognition harness MUST NOT persist submitted images, and MUST warn, where a person reads
  it, that submissions are sent to a third party.
- **FR-027**: The existing harness MUST keep working exactly as it does today, including its simulation
  fallback.

**Testing**

- **FR-028**: The vendor client MUST be faked in tests. No test calls the real service, so no test costs money
  or needs an AWS account, and every Rekognition test runs on every build.
- **FR-029**: The fake MUST be driven by realistic service responses and error types, so the tests exercise
  the mapping the provider actually performs.
- **FR-030**: The default test run MUST remain green offline, with no credentials and no models.
- **FR-031**: The library MUST document that this provider's behaviour against the real service is
  **unverified by automated tests**, and MUST say what a maintainer should run manually before trusting a
  change to it.

### Key Entities

- **Provider selection**: Which backend answers a given comparison. Today a startup decision; the harness now
  needs it per submission.
- **Credentials and region**: Supplied by the consumer, resolved by the vendor's chain, never persisted,
  never logged. Unverifiable until first use.
- **Comparison result**: Unchanged from feature 001. That it is unchanged is the point.
- **Billed call**: A comparison now costs money. The number of calls per comparison is a design decision with
  a price, not an implementation detail (see Question 1).

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: Against faked service responses, a high similarity maps to a high percentage and a low one to a
  low percentage, on the 0–100 scale, without rescaling.
- **SC-002**: Rekognition passes every case of the shared contract suite that it is capable of answering, and
  the cases it cannot answer are explicitly and visibly excluded — not quietly skipped.
- **SC-003**: **The two providers agree on the outcome for every case except multiple faces and second-image
  no-face**, where the divergences are deliberate (FR-005b, FR-006a), documented, and covered by tests that
  assert the divergence rather than hiding it. *(Weakened twice from its original form — see Provider
  Divergence for what was given up and why.)*
- **SC-004**: Adding this provider changes zero lines in the core package, verified by diff.
- **SC-005**: The existing AuraFace harness is byte-identical to feature 002, verified by diff.
- **SC-006**: The default test run passes offline, with no AWS credentials and no model files present, and
  includes every Rekognition test.
- **SC-007**: No credentials, image bytes, or vendor face data appear in any log output, verified by test.
- **SC-008**: Each misconfiguration — absent credentials, insufficient permission, unusable region — produces
  a message naming that problem, verified against faked failures.
- **SC-009**: A developer can run the Rekognition harness, submit two photographs, and see a result naming
  Rekognition.
- **SC-010**: The documentation states, where a developer will read it, that this provider's real-service
  behaviour is not covered by automated tests, and what to run by hand before trusting a change.
- **SC-011**: The documentation states that this provider transmits images to a third party — in the harness
  where a person sees it, and in the package README where a developer does.

## Assumptions

- **This is the contract's real test.** Feature 002 proved the abstraction survives a second *local* backend.
  A remote, paid, quota-limited service with different face-counting semantics is the case the design was
  actually written for. SC-003 is the sharp end: if two providers disagree about *what happened* for the same
  input, the abstraction has failed regardless of what the percentages say.
- **Percentages will differ between providers, and that is correct.** Different models, different training
  data. The library promises the same *contract*, never the same number. Any expectation otherwise is a
  misreading the documentation must prevent.
- **Images leave the machine.** No API design hides this. A consumer switching from AuraFace to Rekognition
  is making a privacy decision, not a configuration change, and the documentation must say so plainly rather
  than presenting the swap as purely technical.
- **Image size limits are the service's, not ours.** The contract has no "too large" reason code. An
  oversized image is reported as invalid input rather than inventing a code — adding one would be a core
  change, and FR-011 forbids that. This is a small, deliberate loss of fidelity, recorded rather than hidden.
- **Misconfiguration surfaces on first use.** Validating credentials at startup would mean a billed call at
  every boot. Permission and credential failures are therefore reported as provider failures with actionable
  messages, not as startup exceptions. This is an asymmetry with AuraFace that the contract permits and the
  documentation must explain.
- **Cancellation does not un-bill.** A cancelled in-flight request may already have been charged.
- **S3-hosted images are out of scope.** The contract takes streams; supporting S3 references would be a new
  capability, not this feature.
- **Face search, enrolment, collections, and liveness remain out of scope.** This library compares two images.
- **The simulation stays.** It is the only provider that costs nothing and needs nothing.

## Provider Divergence

Recorded here because it is the first time the library's central promise is knowingly bent, and a decision
like this must be findable later by someone who did not attend the conversation.

**The promise, from feature 001 onward**: the code that requests a comparison never changes when the backend
changes, and the *contract* — not the number — is identical across providers.

**What FR-005 gives up**: for an image containing several faces, the two providers now answer differently.

| Input | AuraFace | Rekognition |
|-------|----------|-------------|
| One face in each image | Success, percentage | Success, percentage (a different number — expected and correct) |
| Several faces in an image | `MultipleFacesDetected` — refuses to choose | **Success**, comparing the largest face and reporting the best match |
| No face in the **second** image | `NoFaceDetectedInSecondImage` | **`NoFaceDetectedInFirstImage`** — wrong, and knowingly so |

Two separate approximations, from the same decision to make one billed call.

**Multiple faces.** A consumer who switches provider does not get a different *number* for that input. They
get a different *outcome*: a failure becomes a success. Code with a `switch` on `FailureReason` that handled
`MultipleFacesDetected` simply stops seeing it, and a crowd photograph is silently compared as though it were
a portrait. Honouring the rule requires an upfront face count — there is no lazy version, because the service
succeeds silently and gives us no failure to react to.

**No-face attribution.** The service reports "no face found" without saying which image. The provider reports
the first-image code always, so for a second-image failure it is wrong. The message says so; the code cannot.
This one **does** have a cheap fix, deliberately declined for v1: call the face-detection API on the first
image *only when the comparison has already failed* — the happy path stays one call, and only the failure path
pays a second. At a 5% no-face rate that is roughly 5% more cost, not 100%. It is written here because the
next person to weigh it should get the real number, not the one this feature was first quoted.

**Why both were accepted**: v1 is meant to be simple. The alternative to the first is triple cost on every
comparison forever; the alternative to the second is a small amount of conditional code that v1 does not want.

**What makes them survivable**: they are documented here, in the provider README, and asserted by tests that
prove the divergence deliberately rather than hiding it.

**What would resolve them properly**, when this becomes painful:

- *Multiple faces*: pay for an upfront face count, or change the contract so **both** providers report the
  best match rather than refusing — symmetric again, and a MAJOR change under Principle V.
- *No-face attribution*: the lazy second call described above. Small, cheap, and reversible.

**Not resolved by**: hoping nobody sends a crowd photograph, or a photograph of their thumb.

## Constitution Alignment

- **Principle I faces its real test.** Feature 002 was a local backend and the abstraction held. This one has
  different semantics, network failure modes, and per-call cost. FR-011 and SC-004 hold the line: if the core
  must change, the abstraction is wrong and gets fixed rather than worked around.
- **Principle III's paid-backend rule becomes live** (FR-029). It has been in the constitution since
  ratification and has never applied to anything. Question 3 decides how.
- **Principle V's backend-version rule** applies: the provider documents the service and API version verified
  against.
- **The 1.0.0 question.** Feature 002 met the stated condition for freezing the contract, and the decision was
  deferred precisely because Rekognition had not been tried. This feature produces the missing evidence —
  in either direction.
