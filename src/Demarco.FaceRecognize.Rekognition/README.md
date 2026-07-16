# Demarco.FaceRecognize.Rekognition

Face comparison backed by Amazon Rekognition.

> **This provider sends your images to Amazon.** The AuraFace provider reads models off your disk and never
> opens a socket. Switching between them is a privacy decision, not a configuration change.

## Backend version verified against

| | |
|---|---|
| **Service** | Amazon Rekognition, `CompareFaces` |
| **SDK** | `AWSSDK.Rekognition` 3.7.500 |
| **Verified against** | **The API documentation — not the service.** See [What is not tested](#what-is-not-tested) |
| **Date** | 2026-07-16 |

That row is uncomfortable and it is accurate. Read the section it points to before trusting this provider.

## Setup

An IAM identity allowed to call `rekognition:CompareFaces`:

```json
{
  "Version": "2012-10-17",
  "Statement": [{ "Effect": "Allow", "Action": "rekognition:CompareFaces", "Resource": "*" }]
}
```

```csharp
services
    .AddFaceRecognize()
    .AddRekognitionProvider(o => o.Region = "us-east-1");
```

**There is no credentials setting, deliberately.** The AWS SDK resolves them from environment variables, the
shared profile, or the instance role. A property here would invite keys into `appsettings.json` — the habit
this library declines to make convenient.

Already have a configured client — custom retry, VPC endpoint, assumed role? Inject it and keep owning it;
this provider will not dispose it:

```csharp
services.AddFaceRecognize().AddRekognitionProvider(myClient, o => o.Region = "us-east-1");
```

## Cost

**US$0.0010 per comparison** for the first 1M/month. One comparison is one billed call. New AWS accounts get
1,000 images/month free for 12 months.

Oversized images are rejected locally, before a call is made — you are not billed to be told what we already
knew.

## It does not behave like the AuraFace provider

The contract is identical. **The behaviour is not.**

| Input | AuraFace | Rekognition |
|-------|----------|-------------|
| One face each | Success, a percentage | Success, **a different percentage** — different models, expected and correct |
| Several faces | `MultipleFacesDetected` | **Success**, comparing the largest face against the best match |
| No face in the **second** image | `NoFaceDetectedInSecondImage` | **`NoFaceDetectedInFirstImage`** — wrong, knowingly |
| A WebP image | Success | `InvalidImage` — PNG and JPEG only |
| Over 5 MB | Success | `InvalidImage` |
| Bad configuration | throws at **startup** | `ProviderFailure` on the **first comparison** |
| Your photograph | stays on your machine | **is sent to Amazon** |

**The two that will bite you:**

*Several faces.* Rekognition picks the largest face in the source and compares it against the target's faces;
this provider reports the best match. AuraFace refuses to choose, because choosing invents an intent you never
expressed. So a crowd photograph fails on one provider and is silently compared as a portrait on the other. If
your code branches on `MultipleFacesDetected`, it will simply stop seeing it here.

*No-face attribution.* The service reports "no face found" without saying which image. A single call cannot
determine it, so this provider always names the first image — and the **message** says the code may be wrong.
Do not build "retake your first photograph" on this code for this provider.

Both are recorded decisions, not oversights. The cheap fix for the second — call face detection only after a
comparison has already failed, keeping the happy path at one call — was declined for v1 on simplicity grounds.
The fix for the first requires a face count on every comparison, at triple the cost, and has no lazy version.

## What is not tested

**No automated test in this repository calls Amazon Rekognition.** The SDK client is faked, so every test
verifies our *mapping* — that a given service response becomes a given contract result — and nothing about the
service itself.

**If AWS behaves differently from this library's reading of its API documentation, no test will notice.**

Concretely: AuraFace's recognition is verified against committed fixtures. This provider's is not verified at
all. With a faked client it sits in the same test tier as the *simulation* provider.

Before trusting a change here, run one real comparison by hand:

1. Two photographs of the same person → a high percentage
2. Two of different people → a low percentage, and **success**, not a failure
3. A photograph with no face → `NoFaceDetectedInFirstImage`, whichever image you put it in
4. A photograph with several faces → **success**, not `MultipleFacesDetected`

Items 3 and 4 are the ones worth your time: they are where this library knowingly approximates, and where a
wrong reading of the documentation would hide.

## Reading the number

`0%` is a **success**. It means the faces are not alike and the analysis worked.

**You choose the threshold**, and a threshold calibrated against AuraFace does not carry over — different
models, different distributions.

This provider asks the service for the raw score rather than only matches above its default 80% bar, so a
genuine 45% arrives as 45% rather than as "no match".

## Amazon's own guidance

> If you plan to use `CompareFaces` to make a decision that impacts an individual's rights, privacy, or access
> to services, we recommend that you pass the result to a human for review and further validation before taking
> action.

Passed on rather than buried.

## Lifetime and threading

Thread-safe, registered as a singleton, and the container disposes it. A client **you** supply stays yours —
this provider will not dispose it.

## Dependencies

- `AWSSDK.Rekognition` (Apache 2.0)

No image library: this provider never decodes an image. It counts bytes and forwards them, and format validity
is the service's opinion.
