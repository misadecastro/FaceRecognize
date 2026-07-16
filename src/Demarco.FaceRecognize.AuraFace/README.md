# Demarco.FaceRecognize.AuraFace

Real face recognition for `Demarco.FaceRecognize`, using the AuraFace ONNX models.

**The models are not included.** They are 265 MB — larger than NuGet allows in a package and larger than
GitHub accepts in a file. You download them once and tell the library where they are.

## Backend version verified against

| | |
|---|---|
| **Model** | [fal/AuraFace-v1](https://huggingface.co/fal/AuraFace-v1) |
| **Licence** | Apache 2.0 |
| **Files used** | `scrfd_10g_bnkps.onnx` (17 MB), `glintr100.onnx` (249 MB) |
| **Verified** | 2026-07-15 |

The other five files in that release — `1k3d68.onnx`, `2d106det.onnx`, `genderage.onnx` — are **not used**.
Skip them and save ~150 MB.

> **`glintr100.onnx` is the AuraFace model.** The name looks wrong and is not: fal.ai kept InsightFace's
> `antelopev2` filenames so AuraFace drops into existing pipelines unchanged. The file says "glint"; the
> weights are AuraFace. You did not download the wrong thing.

## Setup

```bash
mkdir -p ~/models/auraface && cd ~/models/auraface
curl -LO https://huggingface.co/fal/AuraFace-v1/resolve/main/scrfd_10g_bnkps.onnx
curl -LO https://huggingface.co/fal/AuraFace-v1/resolve/main/glintr100.onnx
```

```csharp
services
    .AddFaceRecognize()
    .AddAuraFaceProvider(o => o.ModelDirectory = "/home/you/models/auraface");
```

Nothing that *requests* a comparison changes. That is the point of the library.

Get the path wrong and you find out at startup, naming the problem and the fix:

```text
AuraFaceModelException: The model file 'glintr100.onnx' was not found in '/home/you/models/auraface'.
Download it from https://huggingface.co/fal/AuraFace-v1.
```

## Known limitations — read these before deploying against people

**Accuracy varies by ethnicity.** The model's own card says so. This library exposes AuraFace honestly; it
cannot make it fairer than it is. If your system makes decisions about people, this is your problem too, not
just fal.ai's.

**Less accurate than the original ArcFace**, by its authors' own statement. That is the trade for Apache 2.0
and commercial usability — ArcFace's weights are non-commercial, which is precisely why AuraFace exists.

**No liveness detection.** A photograph of a photograph compares fine. If anyone benefits from defeating your
system, this is not sufficient on its own.

**Exactly one face per image.** Two faces returns `MultipleFacesDetected` — the library will not silently
pick the largest, because that would be inventing an intent you never expressed.

## What the percentage means

Cosine similarity between two L2-normalised embeddings, negatives clamped to zero, times 100. Monotonic,
deterministic, documented — and **not a probability**.

**0% is a success.** `IsSuccess == true` with `SimilarityPercentage == 0` means "these faces are not alike",
and the analysis worked. Code that treats `0` as an error — a natural reading when the simulation always
returned 87.5 — is now wrong.

**You choose the threshold.** A bank and a photo-tagging app should not share a cut-off, so this library
declines to pick one for you. Calibrate on your own data.

For reference, measured against the committed test fixtures:

| Pair | Score |
|------|-------|
| Same person, photographed years apart | 57.3% |
| Different people | 6.9% – 22.5% |
| An image against itself | 100.0% |

Those are three data points, not a calibration. Do not build a threshold on them.

## Lifetime and threading

Loads ~265 MB at construction. `AddAuraFaceProvider` registers it as a singleton and the container disposes
it — construct one per request and you reload the models per request.

Thread-safe. Concurrent comparisons on one instance are fine.

## Dependencies

- `Microsoft.ML.OnnxRuntime` (MIT) — inference
- `SkiaSharp` (MIT) — decoding and the alignment warp

Deliberately **not** ImageSharp, whose licence is revenue-gated above 1M USD for direct dependencies.
AuraFace was chosen because it is Apache 2.0 where ArcFace is not; a revenue-gated image library would
reinstate that constraint one layer down.
