# Phase 0 Research: Amazon Rekognition Provider

**Feature**: `003-rekognition-provider` | **Date**: 2026-07-15

Feature 002 had to build a pipeline because AuraFace ships models. This one has a vendor SDK that does the
work, so almost every decision here is about **seams and honesty**: where to cut so the client can be faked,
what to do when the service disagrees with our contract, and how to be truthful about what is not tested.

---

## D1: Depend on `IAmazonRekognition`, never on the concrete client

**Decision**: The provider takes `IAmazonRekognition`. A convenience constructor builds an
`AmazonRekognitionClient` from options; a second constructor accepts a client the consumer already has.

**Rationale**: This is the seam that makes the whole feature testable, and without it the user's decision to
fake the client (Q3) would be impossible. The AWS SDK ships `IAmazonRekognition` as a public interface for
exactly this reason.

It also serves real consumers: anyone with a configured client — custom retry policy, VPC endpoint, assumed
role, request signing — injects it rather than fighting our options bag.

**Ownership**, which must be got right: `AmazonRekognitionClient` is `IDisposable`. If **we** construct it, we
dispose it. If the **consumer** hands us one, we must not — disposing a client they still use would be a bug
we caused. The provider therefore tracks whether it owns the client.

**Alternatives considered**:
- Take `AmazonRekognitionClient` concrete — rejected: unfakeable, so Q3 could not be honoured and no test
  could exist at all.
- Wrap the SDK in our own interface and adapt — rejected: an extra indirection whose only job is to re-declare
  an interface the SDK already publishes.

---

## D2: `SimilarityThreshold = 0`, always

**Decision**: Send `SimilarityThreshold = 0` on every request.

**Rationale**: **This is the single most consequential line in the feature.** The service defaults to 80,
which means only matches at 80% or better appear in `FaceMatches` — everything else lands in
`UnmatchedFaces`. Leave the default and a genuine 45% similarity comes back as an empty match list, and the
provider would report "no match" for what is actually a low-but-real score. The contract promises a
percentage; a percentage filtered to only the high ones is not one.

With the threshold at 0, every detected target face appears in `FaceMatches` with its true score, and
`UnmatchedFaces` should be empty.

**Trap for the next reader**: this looks like a tuning knob and is not. It is what makes the provider report
similarity rather than matches. Do not "helpfully" raise it to the recommended default.

---

## D3: Highest similarity via explicit `Max`, not by trusting the order

**Decision**: Take the maximum `Similarity` across `FaceMatches` explicitly, rather than reading the first
element.

**Rationale**: The documentation says matches come back ordered by similarity descending, and taking `[0]`
would work today. `Max` costs nothing, cannot be wrong, and does not silently break if the service's ordering
guarantee ever softens. Per FR-005a this is the answer when several faces match.

**Empty `FaceMatches` with threshold 0**: should not happen — a detected face has *some* similarity ≥ 0 — but
if it does, it is an unmodelled service behaviour, not a similarity of zero. Reporting `0%` would be inventing
a measurement. It maps to provider failure.

---

## D4: Buffer the stream, and reject oversized images before paying for them

**Decision**: Copy each stream into a `MemoryStream` (the SDK's `Image.Bytes` requires one) and reject
anything over 5 MB **locally**, without calling the service.

**Rationale**: 5 MB is the service's hard cap for inline bytes. Sending 40 MB to be told "too large" wastes a
round trip and — depending on where AWS counts the request — possibly a billed call. Checking locally is free,
faster, and gives a better message.

**Consequence**: the contract accepts any stream; this provider accepts 5 MB. An oversized image is reported
as `InvalidImage` (spec Assumptions) because no "too large" code exists and inventing one would be a core
change, which FR-011 forbids. The message carries the real reason.

---

## D5: Error mapping

**Decision**:

| Service outcome | Contract result | Note |
|---|---|---|
| Success with matches | Success, `Max(Similarity)` | D3 |
| `InvalidParameterException` (no face) | `NoFaceDetectedInFirstImage` | **Possibly wrong — see below** |
| `InvalidImageFormatException` | `InvalidImage` | |
| `ImageTooLargeException` | `InvalidImage` | Should be pre-empted by D4 |
| Local size check fails | `InvalidImage` | No call made |
| `ThrottlingException`, `ProvisionedThroughputExceededException` | `ProviderFailure` | Transient; message says so |
| `InternalServerErrorException` | `ProviderFailure` | Transient |
| `AccessDeniedException` | `ProviderFailure` | Message names the IAM action |
| Credential resolution failure | `ProviderFailure` | Message says how credentials are looked up |
| `OperationCanceledException` | rethrown | Never a result |

**The `InvalidParameterException` row is the ugly one.** The service raises it for "no face in source *or*
target" and does not say which. Per FR-006a we report the first-image code always, so for a second-image
failure it is **wrong**. The message says the service did not specify. This is documented in the spec's
Provider Divergence section and in the provider README.

**Why `AccessDeniedException` is a result rather than an exception**: it is misconfiguration, and the contract
says misconfiguration throws. But it arrives *during* a comparison — unlike AuraFace, where a bad model path
fails at startup, credentials cannot be checked without a billed call. Throwing mid-comparison would break
Principle II's promise that expected outcomes are results. `ProviderFailure` with a message naming the missing
IAM action is the honest compromise, and the asymmetry with AuraFace is documented rather than hidden.

---

## D6: A hand-written fake, not a mocking library

**Decision**: `FakeAmazonRekognition : IAmazonRekognition`, programmed per test with a response or an
exception. No Moq, no NSubstitute.

**Rationale**: The project already fakes by hand — `StandInFaceComparisonProvider`, `CapturingLogger` — and
they read well. `IAmazonRekognition` is wide, but only `CompareFacesAsync` matters; the rest throws
`NotSupportedException`, which is a better failure than a mock's silent default if the provider ever calls
something unexpected. No new dependency.

**What this buys and what it does not**: it verifies our mapping exhaustively and for free, on every build.
It verifies nothing about Rekognition. If the real service behaves differently from this feature's reading of
the API documentation, no test here will notice. That is the accepted cost of Q3 → B, and SC-010 exists to
say so out loud.

---

## D7: Rekognition sits in the simulation's test tier, not AuraFace's

**Decision**: `RekognitionContractTests` inherits `FaceComparisonProviderContractTests` (the universal layer).
It does **not** inherit `RealRecognitionContractTests`.

**Rationale**: This follows inescapably from Q3 → B, and it is worth stating plainly because it is not
obvious. `RealRecognitionContractTests` asks "do two photographs of the same person score higher than two of
different people?" Against a fake, that question has no meaning — the fake returns whatever the test told it
to. Inheriting the suite would produce a green tick that proves nothing, which is worse than an honest gap.

So: **with a faked client, Rekognition is tested at the same tier as the simulation.** AuraFace is the only
provider whose recognition is actually verified. Feature 002 built the real-recognition suite specifically so
the next backend would inherit it; the next backend cannot, because it is never really called.

This is a Principle III deviation and is recorded in the plan's Complexity Tracking rather than glossed.

**Alternatives considered**:
- Inherit anyway and program the fake to return "correct" answers — rejected: manufacturing a green tick.
  The suite would assert that our fake returns what our test told it to.
- LocalStack or a Rekognition emulator — rejected: face recognition is the part LocalStack does not emulate.
  We would be testing an emulator's stub.

---

## D8: A separate sample project, and the existing one untouched

**Decision**: New `samples/Demarco.FaceRecognize.RekognitionSample`, copying the existing harness's shape.
`samples/Demarco.FaceRecognize.WebSample` gets **zero** changes.

**Rationale**: Q2. SC-005 verifies "byte-identical" by diff, so this is a deliverable rather than an
intention.

**What is knowingly duplicated**: the upload page, the page model, the failure-message mapping. Roughly 150
lines, cloned rather than shared. Extracting a shared harness library would be the tidy answer and would also
mean touching the existing sample, which FR-021 forbids and SC-005 checks. Duplication in two demo apps is
cheap; the alternative breaks a stated requirement to save it.

**What is lost**: side-by-side comparison. The divergences in FR-005b and FR-006a are exactly what a
side-by-side view would have made visible to a stakeholder — a crowd photograph failing in one window and
succeeding in the other. Seeing it now requires running both apps and knowing to look. Recorded, not argued.

---

## D9: A third divergence the spec did not anticipate — image formats

**Finding, not a decision**: Rekognition accepts **PNG and JPEG only**, with a minimum of 80×80 pixels.
AuraFace, through SkiaSharp, decodes WebP, BMP, GIF and more.

So a WebP photograph is a valid image for AuraFace and `InvalidImage` for Rekognition. The two providers
disagree about what an image *is*.

This is smaller than the multiple-faces divergence and lands on the same code (`InvalidImage`), so the outcome
shape is at least consistent — the caller is told the file is unusable, which is true for that provider. But
it belongs in the divergence table with the others, and the plan adds it there.

**No action beyond documenting it.** Converting formats on the consumer's behalf would mean re-encoding their
image before sending it to a third party, which is more surprising than a clear error.

---

## D10: The AWS SDK is the one new dependency

**Decision**: `AWSSDK.Rekognition` in the provider package only. Nothing else.

**Rationale**: It brings `AWSSDK.Core` transitively, which carries the credential resolution chain — the thing
FR-013 requires us to defer to rather than reinvent. Apache 2.0, so the licensing care taken in feature 002
over ImageSharp does not recur here.

**No image library.** Unlike AuraFace, this provider never decodes an image; it forwards bytes and lets the
service decide. That is why the 5 MB check is on byte count rather than dimensions — we deliberately do not
look inside.

---

## Carried into implementation

**The mapping is the product.** There is no algorithm here to get subtly wrong the way feature 002's
un-letterboxing was. The risk has moved: it is now that our *reading of the API documentation* is wrong, and
no test in this repository can tell us. The fake will faithfully confirm whatever we believed while writing
it.

The one manual check worth doing before trusting this provider in production is a single real comparison
against a real account, with a crowd photograph and a photograph with no face, to confirm the service behaves
as D5's table claims. SC-010 requires the README to say that.
