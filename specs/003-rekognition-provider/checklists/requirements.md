# Specification Quality Checklist: Amazon Rekognition Provider, and Switching Between Providers

**Purpose**: Validate specification completeness and quality before proceeding to planning
**Created**: 2026-07-15
**Feature**: [spec.md](../spec.md)

## Content Quality

- [x] No implementation details (languages, frameworks, APIs)
- [x] Focused on user value and business needs
- [x] Written for non-technical stakeholders
- [x] All mandatory sections completed

## Requirement Completeness

- [x] No [NEEDS CLARIFICATION] markers remain
- [x] Requirements are testable and unambiguous
- [x] Success criteria are measurable
- [x] Success criteria are technology-agnostic (no implementation details)
- [x] All acceptance scenarios are defined
- [x] Edge cases are identified
- [x] Scope is clearly bounded
- [x] Dependencies and assumptions identified

## Feature Readiness

- [x] All functional requirements have clear acceptance criteria
- [x] User scenarios cover primary flows
- [x] Feature meets measurable outcomes defined in Success Criteria
- [x] No implementation details leak into specification

## Notes

- Iteration 1 (2026-07-15): Three [NEEDS CLARIFICATION] markers raised — FR-005, FR-022, FR-028.
- Iteration 2 (2026-07-15): All three resolved by user decision, and **one new gap surfaced** (FR-006a).
  - **Q1 → single call, report the highest similarity.** No extra billed calls; `MultipleFacesDetected` is
    not reported by this provider (FR-005, FR-005a, FR-005b).
  - **Q2 → a new, separate Rekognition harness.** The existing harness is left untouched; no
    multi-provider capability is added anywhere (FR-021, FR-022).
  - **Q3 → faked vendor client.** No test calls the real service; every Rekognition test runs on every
    build (FR-028, FR-029).
  - **New: FR-006a** — Q1's answer covers multiple faces but not the *other* disagreement. The service
    reports "no face" with one generic error that does not say which image, and a single call cannot
    determine it. Surfaced as Question 4 rather than defaulted, because every available default is actively
    misleading.
- Iteration 3 (2026-07-15): Q4 resolved. The user reaffirmed "simple, one call, return the highest similarity
  AWS gives back", which forecloses the extra call. Between the two remaining options, the assistant chose
  `NoFaceDetectedInFirstImage` with an honest message (FR-006a, FR-006b) rather than `InvalidImage`: the code
  is at least semantically adjacent ("a face was not detected") where `InvalidImage` would send the user
  hunting a format problem that does not exist. **Both are approximations; this one is the smaller lie.**
  All checklist items now pass.

### Pricing, researched rather than estimated

The assistant initially framed Question 1 as "1 call vs 3 calls, triple the cost". That framing was wrong in
two ways, and the correction is recorded here so the next person weighing it starts from facts:

- `CompareFaces` is Group 1, `DetectFaces` is Group 2, both **US$0.0010 per image** for the first 1M/month.
  The delta between one and two calls is **one tenth of a US cent per comparison**.
- The two APIs are in **separate billing groups with separate free tiers** (1,000 images/month each, 12
  months, new accounts). Below 1,000 comparisons/month, two calls cost exactly the same as one: zero.
- **No-face attribution has a lazy fix.** Call the comparison first; call face-detection only if it fails with
  "no face". The happy path stays one call. At a 5% no-face rate the average cost rises ~5%, not 100%. This
  was declined for v1 on simplicity grounds, not cost grounds — a distinction worth preserving in the record.
- **Multiple-face detection has no lazy fix.** The service succeeds silently, so there is no failure to react
  to; enforcing the one-face rule requires an upfront count on every comparison. That divergence is
  structural, not a matter of price.

### What the iteration-2 decisions cost, recorded for planning

These are not checklist failures — the spec is internally consistent — but each trades something real, and
together they compound:

1. **SC-003 was weakened from a promise to an exception list.** It read "both providers agree on the outcome
   for every fixture". It now carves out multiple faces, where a failure in one provider is a success in the
   other. This was the criterion that decided whether the abstraction is honest; it now decides whether the
   divergence is documented. A full section — Provider Divergence — was added to the spec so this is findable
   by someone who was not in the conversation.
2. **Q2 removed the thing that would have made the divergence visible.** Side-by-side switching is what would
   have shown a stakeholder that the same crowd photograph fails on one provider and succeeds on the other.
   With separate harnesses, seeing it requires deliberately running both and knowing to look.
3. **Q3 means the divergence is asserted, never observed.** The fake returns what we tell it to. If
   Rekognition's real behaviour differs from our understanding of the documentation, no test in this
   repository will ever notice. SC-010 exists to make that gap explicit rather than implied.
4. **Compounding**: the provider deliberately diverges (1), the divergence is hard to see (2), and its real
   behaviour is never verified (3). Each is defensible alone. The combination means Rekognition's actual
   fidelity rests entirely on the accuracy of this spec's reading of the API documentation.

### On "no implementation details"

The spec opens by naming vendor behaviours, error semantics, and a threshold parameter — normally a fail on
this item. Retained deliberately, on the same grounds as feature 002: these are not implementation choices,
they are **facts that foreclose options**. Rekognition silently picking the largest source face, and not
saying which image lacked a face, are the reasons Questions 1 and 4 exist and have a price. A stakeholder
deciding them cannot decide without the facts. The requirements themselves stay behaviour-focused.

### On "no implementation details"

The spec opens by naming vendor behaviours, error semantics, and a threshold parameter — normally a fail on
this item. Retained deliberately, on the same grounds as feature 002: these are not implementation choices,
they are **facts that foreclose options**. Rekognition silently picking the largest source face, and not
saying which image lacked a face, are the reasons Question 1 exists and has a price. A stakeholder deciding
it cannot decide without them. The requirements themselves stay behaviour-focused.

### Facts established by research, recorded so they are not re-litigated

- **Rekognition silently uses the largest face in the source image** and compares it against the target's
  faces. It does not error on multiple source faces. Direct quote from the API reference.
- **No-face raises one generic error** covering source *or* target — it does not say which.
- Similarity is **already 0–100**; no mapping is needed, unlike AuraFace's cosine.
- The similarity threshold accepts **0**, which is required to read the raw score rather than only matches
  above the 80% default.
- Errors available: access denied, image too large, invalid image format, invalid parameter, internal server
  error, provisioned throughput exceeded, throttling.
- The target face count **is** derivable from the response (matched + unmatched); the source face count is not.
- AWS's own guidance: decisions affecting a person's rights, privacy, or access to services should be
  reviewed by a human before action. Surfaced as FR-020.

Source: [CompareFaces API reference](https://docs.aws.amazon.com/rekognition/latest/APIReference/API_CompareFaces.html)

### Predicted by feature 002, now arrived

Feature 002's contract document closed with: *"one backend is one data point, and it is a local one. Amazon
Rekognition — remote, paid, quota-limited, with its own scale — may still have something to say about a
contract shaped entirely by local inference."*

It has three things to say, and they are recorded at the top of the spec. Two of them cost money to answer.
SC-003 is the criterion that decides whether the abstraction actually holds: the providers may differ on the
number, but they must not disagree on what happened.
