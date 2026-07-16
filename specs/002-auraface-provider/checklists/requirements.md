# Specification Quality Checklist: Real Face Recognition via AuraFace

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

- Iteration 1 (2026-07-15): Two [NEEDS CLARIFICATION] markers raised — FR-013 (how the 261 MB model reaches
  the machine) and FR-004 (what the percentage means). Both scope- or UX-defining with no defensible default,
  so they were surfaced rather than guessed.
- Iteration 2 (2026-07-15): Both resolved by user decision. **Q1 → A**: the consumer supplies the model path;
  no download, no network, no filesystem probing (FR-013, FR-013a, FR-013b). **Q2 → B**: cosine similarity
  clamped at zero, scaled to 0–100 (FR-004, FR-004a, FR-004b). All checklist items now pass.

### Consequences of the iteration-2 decisions, recorded for planning

1. **Q1 → A puts first-run friction on the developer, and SC-008 absorbs it.** The clone-to-browser criterion
   now explicitly excludes download time (their connection, not our design) while still requiring every
   decision they must make to be written down. If the plan finds the instructions cannot be followed blind,
   that is an SC-008 failure, not a documentation nicety.
2. **Q1 → A means no checksum validation.** FR-014 validates presence and loadability, not identity. A
   same-shaped ArcFace variant would load and silently score differently. Recorded as an accepted assumption;
   revisit if consumers start mixing model sets.
3. **Q2 → B needed a new test that clamping does not become a failure.** A negative cosine reports 0 *and*
   `IsSuccess == true` — "these faces are dissimilar" is a successful analysis. FR-004b exists because the
   clamp boundary is exactly where someone would plausibly, and wrongly, return a failure.
4. **Q2 → B strengthened SC-008a from ordering to separation.** SC-001 only requires same-person to outscore
   different-person. With clamping the scale is compressed toward zero, so a 25-point margin was added to
   prove the scale is actually usable rather than merely monotonic.

### On "no implementation details"

The spec names ONNX, file names, and byte sizes in its opening section, which normally fails this checklist
item. It is retained deliberately: the 261 MB recognition model exceeds both NuGet's 250 MB package cap and
GitHub's 100 MB file cap, and those two numbers *foreclose options* rather than describing an
implementation. Question 1 could not be posed honestly without them, and a stakeholder deciding it needed to
know why "just ship it in the package" was not on the menu. The requirements themselves stay
behaviour-focused.

### On "no implementation details"

The spec names ONNX, file names, and byte sizes in its opening section, which normally fails this checklist
item. It is retained deliberately: the 261 MB recognition model exceeds both NuGet's 250 MB package cap and
GitHub's 100 MB file cap, and those two numbers *forecloses options* rather than describing an
implementation. Question 1 cannot be posed honestly without them, and a stakeholder deciding it needs to know
why "just ship it in the package" is not on the menu. The requirements themselves stay behaviour-focused.

### Facts established by research, recorded so they are not re-litigated

- AuraFace is an ONNX model set from fal.ai, Apache 2.0, ArcFace-style, a drop-in replacement for
  InsightFace's non-commercially-licensed `antelopev2`.
- It has **no .NET binding**. Its tooling is the InsightFace Python library. The pipeline must be built in .NET.
- Release is 428 MB across seven files; this feature needs `scrfd_10g_bnkps.onnx` (16.9 MB) and
  `glintr100.onnx` (261 MB).
- The model card discloses accuracy varying by ethnicity — surfaced as FR-021 rather than left in a footnote.

Sources: [AuraFace-v1 model card](https://huggingface.co/fal/AuraFace-v1),
[fal.ai announcement](https://huggingface.co/blog/isidentical/auraface)
