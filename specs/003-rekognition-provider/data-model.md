# Phase 1 Data Model: Amazon Rekognition Provider

**Feature**: `003-rekognition-provider` | **Date**: 2026-07-15

Nothing is persisted locally. The images do leave the machine — that is the one genuinely new fact in this
data model, and no amount of contract symmetry hides it.

---

## RekognitionOptions *(public)*

| Field | Type | Required | Notes |
|-------|------|----------|-------|
| `Region` | `string` | **yes** | The AWS region, e.g. `us-east-1`. Rekognition is not available in every region. |
| `MaxImageBytes` | `long` | no, default `5 * 1024 * 1024` | The service's hard cap. Exposed so a consumer can lower it, never raise it usefully. |

**Deliberately absent: credentials.** The SDK's own resolution chain — environment, profile, IAM role,
container credentials — is what FR-013 requires us to defer to. Adding an `AccessKey` property would invite
consumers to put secrets in `appsettings.json`, which is the failure mode this library should make *harder*,
not easier. A consumer who needs explicit credentials injects a configured client instead (D1).

**Validation**: `Region` must be non-empty. That is all we can check without a billed call — see Lifetimes.

---

## The mapping *(internal — and the whole product of this feature)*

`RekognitionErrorMapper`. Every row is a test.

| Service outcome | Result | Similarity | Message says |
|---|---|---|---|
| Success, `FaceMatches` non-empty | Success | `Max(Similarity)` | — |
| Success, `FaceMatches` empty | `ProviderFailure` | none | The service returned no match at threshold 0, which it should not; not treated as 0% |
| `InvalidParameterException` | `NoFaceDetectedInFirstImage` | none | **that the service did not say which image** |
| `InvalidImageFormatException` | `InvalidImage` | none | PNG and JPEG only |
| `ImageTooLargeException` | `InvalidImage` | none | the 5 MB cap |
| Local size check | `InvalidImage` | none | the cap, without a billed call |
| `ThrottlingException` | `ProviderFailure` | none | transient; retry is reasonable |
| `ProvisionedThroughputExceededException` | `ProviderFailure` | none | quota; transient |
| `InternalServerErrorException` | `ProviderFailure` | none | transient |
| `AccessDeniedException` | `ProviderFailure` | none | the `rekognition:CompareFaces` action is missing |
| Credential resolution failure | `ProviderFailure` | none | how credentials are looked up |
| `OperationCanceledException` | *rethrown* | — | never a result |

**Two rows to look at twice.**

`InvalidParameterException` → `NoFaceDetectedInFirstImage` is **wrong when the second image is the one at
fault**, and we know it. The service raises one error for both cases. The code is a guess; the message is
honest. This is FR-006a, and it is the failure a real user hits most often.

`FaceMatches` empty → `ProviderFailure`, not `0%`. With the threshold at 0, every detected face should carry
a score, so an empty list means the service did something we did not model. Reporting `0%` would be inventing
a measurement we never received — the same reasoning that makes a failure result carry `null` rather than `0`
in the core contract.

---

## Request shape *(internal)*

| Field | Value | Why |
|-------|-------|-----|
| `SimilarityThreshold` | **`0`** | The default is 80. Leave it and a genuine 45% match returns an *empty* match list, and we would report "no match" for a real low score. This one line is what makes the provider report similarity rather than matches (D2). |
| `QualityFilter` | `NONE` | Filtering faces by quality would make the provider silently skip faces the caller can see. Deciding what is too blurry is the caller's, not ours. |
| `SourceImage.Bytes` | buffered `MemoryStream` | The SDK requires one |
| `TargetImage.Bytes` | buffered `MemoryStream` | |

**`SimilarityThreshold = 0` looks like a tuning knob and is not.** Expect someone to "helpfully" raise it to
the recommended default. It would not fail a test that only checks high-similarity pairs.

---

## Image handling

- Streams are buffered into memory. The SDK's `Image.Bytes` requires a `MemoryStream`; there is no streaming
  upload path for inline bytes.
- Anything over `MaxImageBytes` is rejected **locally**, before a call is made — free, faster, and a better
  message than the service's (D4).
- The provider **never decodes** the image. It counts bytes and forwards them. Format validity is the
  service's opinion, not ours (D9).
- Buffers are per-call locals and are not retained.

**The divergence this creates**: AuraFace decodes WebP happily; Rekognition rejects it. The same file is a
valid image for one provider and `InvalidImage` for the other. The outcome *shape* stays consistent — the
caller is told the file is unusable, which is true for that provider — but the two disagree about what an
image is.

---

## Privacy

`AuraFace` reads bytes off a disk and never opens a socket. **This provider sends the photograph to Amazon.**

- Images are transmitted to a third party. That is a property of the provider, not a configuration detail, and
  swapping to it is a privacy decision rather than a technical one (FR-018).
- Nothing is cached, persisted, or logged locally (FR-019).
- Credentials never appear in logs, messages, or exceptions (FR-017) — including inside a mapped
  `AccessDeniedException` message, which is exactly where a careless `ex.ToString()` would leak an ARN.
- AWS's own guidance, which FR-020 requires us to surface: decisions affecting a person's rights, privacy, or
  access to services should be reviewed by a human before action.

---

## Lifetimes

| Type | Lifetime | Why |
|------|----------|-----|
| `RekognitionComparisonProvider` | Singleton, `IDisposable` | Holds the SDK client, which holds an HTTP connection pool |
| `IAmazonRekognition` | Owned **only if we created it** | Disposing a client the consumer injected would be a bug we caused |

**Client ownership is a real flag, not a detail.** The provider records whether it constructed the client. If
the consumer supplied one, `Dispose` leaves it alone.

**Startup validation is impossible here, and that is the asymmetry worth naming.** AuraFace proves its models
by loading them at construction, so a bad path fails at boot. Credentials, permissions, and region
availability cannot be checked without a billed call. So:

| | AuraFace | Rekognition |
|---|---|---|
| Bad configuration | throws at startup | `ProviderFailure` result on first comparison |

The contract permits both. But "misconfiguration is an exception" is therefore a **provider-local truth**, and
a consumer who wrote a startup smoke-test against AuraFace's behaviour will find it does nothing here.
