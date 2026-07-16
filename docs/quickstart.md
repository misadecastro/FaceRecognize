# Quickstart: Real Face Recognition with AuraFace

**Feature**: `002-auraface-provider` | **Date**: 2026-07-15

From a clean clone to a real face comparison in the browser. The download is the long part and depends on your
connection, not on us; everything you have to *decide* is written down here.

## 1. Get the models

AuraFace is published by fal.ai on Hugging Face under Apache 2.0. **We do not redistribute it and the library
never downloads it** — you fetch it once, put it somewhere, and tell the library where.

You need **two** of the seven files in the release:

| File | Size | Why |
|------|------|-----|
| `scrfd_10g_bnkps.onnx` | 16.9 MB | Finds the face and its 5 landmarks |
| `glintr100.onnx` | 261 MB | The AuraFace recognition model |

Skip `1k3d68.onnx` (144 MB), `2d106det.onnx`, and `genderage.onnx` — this library never loads them. That
saves you roughly 150 MB.

```bash
mkdir -p ~/models/auraface
cd ~/models/auraface
curl -LO https://huggingface.co/fal/AuraFace-v1/resolve/main/scrfd_10g_bnkps.onnx
curl -LO https://huggingface.co/fal/AuraFace-v1/resolve/main/glintr100.onnx
```

> **`glintr100.onnx` is the AuraFace model.** The name looks wrong and is not — fal.ai kept InsightFace's
> `antelopev2` filenames so AuraFace drops in without config changes. You did not download the wrong file.

## 2. Point the library at them

```csharp
services
    .AddFaceRecognize()
    .AddAuraFaceProvider(o => o.ModelDirectory = "/home/you/models/auraface");
```

That is the whole change from the simulation. Nothing that *asks* for a comparison changes.

If the path is wrong, you find out at startup, not at comparison time:

```text
AuraFaceModelException: Model file 'glintr100.onnx' was not found in '/home/you/models/auraface'.
Download it from https://huggingface.co/fal/AuraFace-v1 (261 MB).
```

## 3. Run the harness

```bash
dotnet run --project samples/Demarco.FaceRecognize.WebSample
```

Upload two photographs. You now get a real percentage, and the page reports `auraface` as the provider.

Try it with two photos of the same person, then two of different people. The first should score
substantially higher. If it does not, something in the pipeline is wrong — see [Troubleshooting](#troubleshooting).

## 4. Run the tests

```bash
dotnet test                                   # default: offline, no models needed
dotnet test --settings tests/Demarco.FaceRecognize.Tests/with-models.runsettings  # the real ones
```

The default run stays green on a machine that has never downloaded a model. The gated run is where AuraFace is
actually exercised — if you changed anything in the pipeline, run it.

## Reading the number

**It is not a probability.** It is the cosine similarity between two face embeddings, negatives clamped to
zero, times 100. Monotonic, deterministic, and not calibrated to anything.

**0% is a success.** `IsSuccess == true` with `SimilarityPercentage == 0` means "these faces are not alike",
and the analysis worked perfectly. If you wrote `if (result.SimilarityPercentage == 0) { /* error */ }`
against the simulation — which always returned 87.5 — that code is now wrong.

**You pick the threshold.** The library will not tell you what counts as "the same person", because the right
answer differs for a bank and for a photo-tagging app. Calibrate on your own data.

**Every failure reason is now real.** The simulation never produced any of them. Your discard arm stops being
hypothetical:

```csharp
var message = result.FailureReason switch
{
    FaceComparisonFailureReason.NoFaceDetectedInFirstImage  => "No face in the first photo.",
    FaceComparisonFailureReason.NoFaceDetectedInSecondImage => "No face in the second photo.",
    FaceComparisonFailureReason.MultipleFacesDetected       => "Use photos with exactly one face.",
    FaceComparisonFailureReason.InvalidImage                => "That file could not be read.",
    _                                                       => "Comparison unavailable.",
};
```

## What this model can and cannot do

**AuraFace's accuracy varies by ethnicity.** Its own model card says so. It is also, by its authors'
statement, less accurate than the original ArcFace — that is the trade for being Apache 2.0 and usable
commercially. Neither fact is a defect in this library, and neither should be discovered by the people your
system is used on.

**Exactly one face per image.** Two faces is `MultipleFacesDetected`, not a best-match search. We will not
silently pick the largest face — that would be guessing what you meant.

**No liveness detection.** A photograph of a photograph will compare fine. If your use case involves someone
who benefits from defeating it, this library is not sufficient on its own.

## Lifetime

The provider loads ~278 MB at construction. Register it as a singleton — `AddAuraFaceProvider` does — and let
the container dispose it. Constructing one per request reloads the models every request.

It is thread-safe. Concurrent comparisons on one instance are fine.

## Troubleshooting

**Same-person pairs do not score higher than different-person pairs.** The pipeline is subtly wrong rather
than broken — most likely un-letterboxing (coordinates left in 640×640 space) or landmark ordering. Both
produce detections that look correct and embeddings that are quietly useless. Run
`dotnet test --settings tests/Demarco.FaceRecognize.Tests/with-models.runsettings`; the fixture tests exist for exactly this.

**Startup throws `AuraFaceModelException`.** Read it — it names which of the four cases you hit: unset
setting, missing directory, missing file, or unloadable file.

**Everything scores 0.** Check the embeddings are L2-normalised before the dot product.
