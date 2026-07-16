# Quickstart: Face Recognition with Amazon Rekognition

**Feature**: `003-rekognition-provider` | **Date**: 2026-07-15

> **This provider sends your images to Amazon.** Unlike AuraFace, which reads models off your disk and never
> opens a socket, every comparison here uploads both photographs to a third party. Switching between them is a
> privacy decision, not a configuration change.

## 1. AWS setup

You need an account, a region where Rekognition is available, and an IAM identity allowed to call
`rekognition:CompareFaces`:

```json
{
  "Version": "2012-10-17",
  "Statement": [{
    "Effect": "Allow",
    "Action": "rekognition:CompareFaces",
    "Resource": "*"
  }]
}
```

Credentials are resolved by the AWS SDK's own chain — environment variables, a profile, an IAM role, container
credentials. **The library has no credentials setting**, deliberately: one would invite secrets into
`appsettings.json`.

```bash
export AWS_ACCESS_KEY_ID=...
export AWS_SECRET_ACCESS_KEY=...
# or: aws configure
# or: nothing at all, on an EC2/ECS/Lambda role
```

## 2. What it costs

`CompareFaces` is **US$0.0010 per comparison** for the first 1M/month. New accounts get 1,000 images/month
free for 12 months.

One comparison is one billed call. A thousand comparisons costs a dollar.

## 3. Install and configure

```bash
dotnet add package Demarco.FaceRecognize
dotnet add package Demarco.FaceRecognize.Rekognition
```

```csharp
services
    .AddFaceRecognize()
    .AddRekognitionProvider(o => o.Region = "us-east-1");
```

That is the whole change from AuraFace. Nothing that *requests* a comparison moves.

Already have a configured client — custom retry, VPC endpoint, assumed role? Inject it, and keep owning it:

```csharp
services.AddFaceRecognize().AddRekognitionProvider(myClient, o => o.Region = "us-east-1");
```

## 4. Run the harness

```bash
AWS_REGION=us-east-1 dotnet run --project samples/Demarco.FaceRecognize.RekognitionSample
```

Upload two photographs. The result names `rekognition`.

The AuraFace harness (`samples/Demarco.FaceRecognize.WebSample`) is untouched and still runs. Comparing the
two providers means running both apps side by side — there is no in-app switch.

## 5. Before you trust it — read this

**Bad configuration does not fail at startup.** Credentials and permissions cannot be checked without a billed
call, so a wrong region or a missing IAM action shows up as a `ProviderFailure` on your first comparison, not
at boot. If you wrote a startup smoke-test against AuraFace's behaviour, it does nothing here.

**This provider does not behave like AuraFace.** The contract is identical; the behaviour is not:

| Input | AuraFace | Rekognition |
|-------|----------|-------------|
| One face each | Success, a percentage | Success, **a different percentage** — different models, correct and expected |
| Several faces | `MultipleFacesDetected` | **Success**, comparing the largest face |
| No face in the **second** image | `NoFaceDetectedInSecondImage` | **`NoFaceDetectedInFirstImage`** — wrong, knowingly |
| A WebP image | Success | `InvalidImage` (PNG/JPEG only) |
| Over 5 MB | Success | `InvalidImage` |

If your code branches on `MultipleFacesDetected`, it will stop seeing it here — and a crowd photograph will be
silently compared as though it were a portrait. That is the divergence most likely to bite you.

**The percentages differ between providers, and that is correct.** Different models, different training data.
The library promises the same *contract*, never the same number. Do not carry a threshold across providers;
calibrate per provider, on your own data.

**AWS's own guidance, which we pass on rather than bury**: if you use this to make a decision affecting
someone's rights, privacy, or access to services, have a human review the result before acting on it.

## 6. What is not tested

**No automated test in this repository calls Amazon Rekognition.** The SDK client is faked, so every test here
verifies our *mapping* — that a given service response becomes a given result — and nothing about the service
itself.

If AWS behaves differently from this library's reading of its API documentation, **no test will notice.**

Before trusting a change to this provider, run one real comparison by hand against a real account:

1. Two photographs of the same person → expect a high percentage
2. Two of different people → expect a low percentage, and **success**, not a failure
3. A photograph with no face → expect `NoFaceDetectedInFirstImage`, whichever image you put it in
4. A photograph with several faces → expect **success**, not `MultipleFacesDetected`

Items 3 and 4 are the ones worth checking: they are where this library knowingly approximates.

## Reading the number

`0%` is a **success**. It means the faces are not alike, and the analysis worked.

**You choose the threshold.** The library reports a percentage and refuses to tell you what counts as a match,
because a bank and a photo-tagging app should not share a cut-off.

Unlike AuraFace, this provider asks the service for the raw score rather than only matches above its default
80% bar — so a genuine 45% comes back as 45%, not as "no match".
