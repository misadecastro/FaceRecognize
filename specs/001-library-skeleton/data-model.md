# Phase 1 Data Model: Initial Library Skeleton

**Feature**: `001-library-skeleton` | **Date**: 2026-07-15

The library persists nothing. "Data model" here means the in-memory contract types that cross the public
boundary — the shapes real backends will be held to.

---

## FaceComparisonResult

The single value every comparison returns. Immutable, constructed only through its factory methods so the
invariants below cannot be violated by a provider author.

| Field | Type | Present when | Notes |
|-------|------|--------------|-------|
| `IsSuccess` | `bool` | always | FR-002 |
| `SimilarityPercentage` | `double?` | success only | FR-003 — 0–100 scale |
| `FailureReason` | `FaceComparisonFailureReason?` | failure only | FR-004, FR-006 |
| `FailureMessage` | `string?` | failure only | FR-004 — human-readable, never carries image data |
| `ProviderName` | `string` | always | FR-005 |
| `Duration` | `TimeSpan` | always | FR-015 — stamped by `FaceComparer`, not by the provider |

**Invariants** (each one is a test in `FaceComparisonResultTests`):

1. `IsSuccess == true` ⟹ `SimilarityPercentage.HasValue` and `FailureReason is null` and
   `FailureMessage is null`.
2. `IsSuccess == false` ⟹ `SimilarityPercentage is null` — **not** `0`. This is FR-004's explicit
   requirement and the reason the field is nullable rather than a plain `double`. A `0` here would be
   indistinguishable from a genuine zero-similarity result.
3. `IsSuccess == false` ⟹ `FailureReason.HasValue` and `FailureMessage` is non-empty.
4. `SimilarityPercentage`, when present, is within `[0, 100]` inclusive.
5. `ProviderName` is always non-empty, on success and failure alike.

**Construction**: `FaceComparisonResult.Success(double similarityPercentage, string providerName)` and
`FaceComparisonResult.Failure(FaceComparisonFailureReason reason, string message, string providerName)`.
No public constructor — the invariants are enforced at the only door in.

**`Duration`**: providers do not set it. `FaceComparer` measures the call and stamps the result on the way
out (D2), so timing is uniform across providers and cannot be forgotten or faked.

---

## FaceComparisonFailureReason

Enum. Part of the public contract from day one, even though the simulation produces none of these values
(spec Assumptions). Real backends will.

| Member | Meaning |
|--------|---------|
| `NoFaceDetectedInFirstImage` | No face found in image 1 |
| `NoFaceDetectedInSecondImage` | No face found in image 2 |
| `MultipleFacesDetected` | More than one face where exactly one was required |
| `InvalidImage` | Unreadable, corrupt, or unsupported input |
| `ProviderFailure` | The backend itself failed (network, quota, model load) |

Covers FR-006 exactly. Per FR-010 and Principle V, consumers MUST handle unrecognised values — adding a
member is a MINOR change, so a `switch` over this enum needs a discard arm. This obligation is documented
on the enum itself in XML docs, since the compiler will not enforce it (see D3's accepted trade-off).

---

## Provider identity

A plain `string` on `IFaceComparisonProvider.ProviderName`, copied onto every result.

The simulation reports `"simulation"` — lowercase, unmistakable, and deliberately not `"auraface"` (D1,
FR-014). The name is what a developer sees in the browser and in logs, so it is the last line of defence
against a stub being believed.

---

## Comparison input

Not a type. `CompareAsync(Stream firstImage, Stream secondImage, CancellationToken cancellationToken)`
(D4).

**Rules**:

- Either stream being `null` is a programmer error → `ArgumentNullException` (FR-008). It does **not**
  produce a failure result: a null argument is a bug in the caller, not an analysis outcome.
- An unreadable or already-consumed stream is an analysis outcome → `InvalidImage` failure result, never
  an exception. This is the line FR-008 draws, and the distinction between these two rules is the whole
  point of Principle II.
- The caller owns the streams. The library reads them and does not dispose them.
- Images are transient: never cached, never written to disk, never logged (FR-016, FR-025).

---

## Lifetimes

Principle IV requires documented lifetimes.

| Type | Lifetime | Why |
|------|----------|-----|
| `FaceComparer` | Singleton-safe | Stateless; holds only the provider and a logger |
| `SimulationFaceComparisonProvider` | Singleton-safe | Stateless; returns a constant |

Both are registered as singletons. A future provider holding a loaded model or an SDK client may need
different lifetime and disposal — that is a per-provider decision it must document, and the reason this
table exists rather than a blanket "everything is a singleton" rule.
