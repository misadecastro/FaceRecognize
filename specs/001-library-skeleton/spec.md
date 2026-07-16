# Feature Specification: Initial Library Skeleton with Simulated Results

**Feature Branch**: `001-library-skeleton`
**Created**: 2026-07-15
**Status**: Draft
**Input**: User description: "vamos realizar a implementação a estrutura inicial da biblioteca, essa primeira implementação vamos fazer somente uma casca dos metodos simulando um retorno, vamos criar também um projeto web simples para testar a biblioteca"

## User Scenarios & Testing *(mandatory)*

### User Story 1 - Compare two images and receive a result (Priority: P1)

An application developer references the library, hands it two images, and receives back a
single result that states whether the analysis succeeded and, when it did, the similarity
percentage between the faces detected. No real recognition happens yet — the simulation always
reports a successful analysis with a fixed similarity percentage — but the shape, the
vocabulary, and the behavior of that result are final.

**Why this priority**: This is the contract every future provider and every consumer will be
built against. Until it exists and is agreed upon, nothing else can be built. It is a viable
MVP on its own: a consumer can integrate against it and be confident their integration
survives the arrival of real recognition.

**Independent Test**: Call the comparison entry point with a pair of images and assert the
returned result reports success and the documented fixed similarity percentage, and identifies
the provider. Fully testable without any web project and without a real recognition engine.

**Acceptance Scenarios**:

1. **Given** any two images, **When** the consumer requests a comparison, **Then** the result
   reports success and carries the documented fixed similarity percentage, which is between 0
   and 100.
2. **Given** any two images, **When** the consumer requests a comparison twice, **Then** both
   results are identical.
3. **Given** a null image argument, **When** the consumer requests a comparison, **Then** the
   caller is signalled a programmer error rather than receiving a normal unsuccessful result.
4. **Given** a comparison in progress, **When** the caller cancels the operation, **Then** the
   operation stops and surfaces cancellation to the caller.
5. **Given** any comparison, **When** it completes, **Then** the result identifies which
   provider produced it, and that identity marks it as a simulation.

---

### User Story 2 - Exercise the library from a web page (Priority: P2)

A developer or stakeholder opens a simple web page, supplies two images, submits them, and sees
what the library returned — the outcome, the similarity percentage, and which provider answered.

**Why this priority**: It turns the library from something only a test can see into something a
person can demonstrate and poke at. It also proves the library is genuinely consumable from a
real host application rather than only from a test project. It depends on User Story 1's
contract existing, but adds value independently of it.

**Independent Test**: Start the web application, submit two images through the page, and confirm
the displayed outcome matches what the library returned for that input. Testable without any
real recognition engine.

**Acceptance Scenarios**:

1. **Given** the web application is running, **When** the developer submits two images, **Then**
   the page displays the outcome, the similarity percentage, and the provider that answered.
2. **Given** the web application is running, **When** the developer submits only one image or no
   images, **Then** the page reports what is missing without invoking the library.
3. **Given** the web application is running, **When** the library reports an unsuccessful result
   or raises an error, **Then** the page displays it in readable form rather than an error page
   or a stack trace. (Not reachable through the simulation — see Assumptions — but required so
   the harness does not need rework when a real backend arrives.)

---

### User Story 3 - Swap the provider without touching consumer code (Priority: P3)

A developer changes which recognition backend answers comparisons by changing only
registration/configuration in their own application. The code that requests comparisons is
untouched, recompiles unchanged, and keeps working.

**Why this priority**: This is the core business requirement of the whole library (Constitution
Principle I), and the skeleton is the cheapest possible place to prove it — before any real
backend exists to bias the design. It ranks below the others only because it delivers no
user-visible behavior on its own.

**Independent Test**: In the test project, register a stand-in provider that implements the same
abstraction, run the same comparison-requesting code unchanged, and confirm the stand-in answers
and is identified as the source. This proves swappability without shipping a second provider
package.

**Acceptance Scenarios**:

1. **Given** the shipped simulated provider is registered, **When** a test instead registers a
   stand-in provider implementing the same abstraction, **Then** comparisons are answered by the
   stand-in and the result identifies it as the source.
2. **Given** a consumer requesting comparisons, **When** the provider is swapped, **Then** no
   file containing comparison-requesting code requires modification.
3. **Given** the library's core, **When** the stand-in provider is introduced, **Then** no file
   in the core requires modification.

---

### Edge Cases

- What happens when no provider is registered but a comparison is requested? The consumer MUST be
  told at configuration/resolution time, not with an unsuccessful comparison result.
- What happens when a very large image is submitted through the web page? The page MUST report
  the limit rather than failing silently or hanging.
- What happens when two comparisons run concurrently? Results MUST NOT interfere with each other.
- What happens when the simulated provider is registered in a non-development environment? The
  provider's identity MUST make the simulation obvious in logs and in the result, so it cannot be
  mistaken for real recognition.
- What happens when a consumer switches on the failure reason code? Unknown future codes MUST be
  handleable, because the simulation produces none of them today but real backends will.

## Requirements *(mandatory)*

### Functional Requirements

**The comparison contract**

- **FR-001**: The library MUST expose a single, provider-independent way to request a comparison
  of two images, and MUST accept those images without requiring them to exist as files on disk.
- **FR-002**: A comparison MUST return a result that states whether the analysis succeeded.
- **FR-003**: A successful result MUST carry a similarity percentage on a 0–100 scale.
- **FR-004**: An unsuccessful result MUST carry a machine-readable failure reason code and a
  human-readable message, and MUST NOT carry a similarity value — including not carrying a default
  such as 0.
- **FR-005**: Every result MUST identify the provider that produced it.
- **FR-006**: The library MUST define, at minimum, failure reason codes for: no face detected in
  the first image, no face detected in the second image, more than one face detected where one was
  required, invalid or unreadable image input, and provider/backend failure. These codes are part
  of the public contract from day one even though the simulation never produces them.
- **FR-007**: The library MUST NOT report a match/no-match verdict. It reports the percentage only;
  threshold decisions belong to the caller.
- **FR-008**: Expected analytical failures MUST NOT be signalled by throwing. Exceptions MUST be
  reserved for programmer error and misconfiguration.
- **FR-009**: The comparison entry point MUST be asynchronous and MUST accept a cancellation signal.
- **FR-010**: Consumers MUST be able to handle unknown future failure reason codes without breaking,
  and this expectation MUST be documented.

**The simulation**

- **FR-011**: The initial provider MUST simulate results rather than perform real recognition.
- **FR-012**: The simulated provider MUST always return a successful result carrying a single fixed,
  documented similarity percentage, regardless of input. It does not inspect, decode, or interpret
  the images.
- **FR-013**: The fixed similarity percentage MUST be documented and MUST be identical across
  repeated calls, process restarts, and inputs.
- **FR-014**: The simulated provider MUST be clearly identifiable as a simulation through its
  reported provider identity, so that it can never be mistaken for a real recognition result in a
  deployed system.
- **FR-015**: The library MUST log, per comparison, the provider, the outcome, the failure reason
  code when unsuccessful, and the elapsed duration; and MUST work normally when the consumer
  supplies no logger.
- **FR-016**: The library MUST NOT write image bytes, face data, or credentials to logs or to disk.

**Provider swappability**

- **FR-017**: Provider selection MUST happen through the consumer's registration or explicit
  construction, and MUST NOT require the consumer to modify comparison-requesting code.
- **FR-018**: The library MUST be usable both through dependency-injection registration and through
  direct construction, so consumers without a container are not blocked.
- **FR-019**: The core MUST NOT expose any type originating from a specific recognition backend.
- **FR-020**: This feature MUST ship exactly one provider — the simulated one. Swappability MUST be
  demonstrated by a stand-in provider living in the test project, not by a second shipped provider
  package.

**The web test application**

- **FR-021**: The web application MUST let a developer supply two images and submit them for
  comparison.
- **FR-022**: The web application MUST display the outcome, the similarity percentage when
  successful, the failure reason in readable form when unsuccessful, and the provider that answered.
- **FR-023**: The web application MUST reject a submission that is missing an image without invoking
  the library, and MUST tell the developer what is missing.
- **FR-024**: The web application MUST consume the library exactly as an external consumer would,
  through the public entry points only — it MUST NOT reach into internals.
- **FR-025**: The web application MUST NOT persist submitted images.
- **FR-026**: The web application MUST surface library failures as readable messages rather than
  unhandled error pages.

### Key Entities

- **Comparison request**: The two images to be compared, plus the cancellation signal. Images are
  transient and are never stored.
- **Comparison result**: Whether the analysis succeeded; the similarity percentage (present only on
  success); the failure reason code and message (present only on failure); the identity of the
  responding provider; the elapsed duration.
- **Failure reason code**: A stable, machine-readable identifier for why an analysis could not
  produce a similarity — distinct from an exception, and part of the public contract. Defined now,
  produced only by real backends later.
- **Provider**: A named source of comparison answers. Interchangeable. The consumer chooses which
  one answers; the requesting code does not know which one it is.

## Success Criteria *(mandatory)*

### Measurable Outcomes

- **SC-001**: A developer who has never seen the library can go from a fresh checkout to a
  comparison result displayed in the browser in under 10 minutes, following the written
  instructions only.
- **SC-002**: Every failure reason code in FR-006 is defined in the public contract and covered by
  a test asserting that a result carrying it reports failure and carries no similarity value.
- **SC-003**: Swapping which provider answers comparisons requires changing configuration only —
  zero lines of comparison-requesting code, verified by the User Story 3 test and by inspection of
  the diff.
- **SC-004**: Introducing a provider requires zero changes to the core, verified by inspection of
  the diff.
- **SC-005**: Requesting a comparison never throws for any non-null image input, verified by
  automated tests.
- **SC-006**: No image bytes, face data, or credentials appear anywhere in log output, verified by
  automated tests.
- **SC-007**: The simulated provider returns the identical documented percentage across repeated
  runs, differing inputs, and process restarts.
- **SC-008**: A consumer integrating against this skeleton needs no changes to their calling code
  when the simulation is later replaced by a real backend.

## Assumptions

- The simulation is a temporary stand-in. The result contract it establishes is not temporary — it
  is the contract real backends will be held to, which is why this spec constrains the contract
  tightly and the simulation loosely.
- **The simulation never fails.** By decision, it always reports success with a fixed percentage.
  Consequently the failure reason codes of FR-006 exist in the contract but are not reachable
  through the shipped provider in this feature; they are exercised at the result-contract level
  only. Proving that a provider can *produce* each failure is deferred to the first real backend.
- **Only one provider ships.** Swappability is proven by a stand-in provider in the test project.
  The risk accepted is that an abstraction leak may go undetected until the first real backend is
  integrated; the User Story 3 test is the mitigation.
- Real recognition, real accuracy, and real performance are explicitly out of scope. No performance
  target is set for the simulated provider, because measuring a stub's speed would say nothing about
  the eventual system.
- Amazon Rekognition is out of scope as a working backend for this feature. Its relevance here is
  only as proof that the abstraction can accommodate it later.
- The web application is a development and demonstration harness, not a product. It is assumed to
  run locally, to need no authentication, to serve a single developer at a time, and to have no
  availability, scale, or accessibility requirements.
- Face detection semantics follow the comparison use case: the caller submits one face per image,
  and multiple faces is an error condition rather than a best-match search.
- Batch comparison, face enrolment, face search, and liveness detection are out of scope.
- Image format support is deferred: the simulation does not decode images, so format validation is a
  real-backend concern. The contract only needs the invalid-input reason code to exist now.

## Constitution Deviations

Recorded here so the `/speckit.plan` Constitution Check has them in view rather than discovering
them late. Both are **accepted as temporary** for this skeleton feature — no constitution amendment
is sought, and both expire on their own when the first real backend lands.

- **Principle III — shared provider contract suite.** The principle requires every provider to pass a
  suite covering no-face, corrupted-input, and empty-input cases. The simulated provider cannot pass
  it: by decision (FR-012) it always succeeds and never inspects its input. The suite is therefore
  deferred to the first real backend; this feature covers the result contract directly instead
  (SC-002, SC-005).
- **Principle III — committed image fixtures.** The simulation does not decode images, so fixtures
  would assert nothing here. Deferred to the first real backend.

**Expiry condition**: the first feature that introduces a provider performing real recognition MUST
build the shared contract suite and its fixtures, and MUST pass them in full. Principle III is not
weakened — its enforcement simply has nothing to bite on until there is real recognition to test.
