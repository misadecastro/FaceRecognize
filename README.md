# Demarco.FaceRecognize

Provider-agnostic face comparison for .NET. Hand it two images, get back whether the analysis succeeded
and how similar the detected faces are — without your code knowing or caring which recognition backend
answered.

> **Status: `0.1.0`.** Three providers: AuraFace (local), Amazon Rekognition (remote), and a simulation for
> offline tests. See [What works today](#what-works-today).

## Why this exists

Recognition backends get replaced. AuraFace today, Amazon Rekognition tomorrow, something else the year after.
This library exists so that the replacement is a registration change instead of a rewrite: the code that asks
for a comparison never learns which backend answered.

**That claim is now evidence rather than aspiration.** Three backends — a local ONNX pipeline, a remote paid
service, and a stub — and the core package has not changed a byte since the day it was written. The line that
requests a comparison is identical across all three.

## Install

```bash
dotnet add package Demarco.FaceRecognize              # the contract
dotnet add package Demarco.FaceRecognize.AuraFace     # local recognition
# or
dotnet add package Demarco.FaceRecognize.Rekognition  # Amazon Rekognition
```

## Use

Pick a provider. Only this line changes:

```csharp
services.AddFaceRecognize().AddAuraFaceProvider(o => o.ModelDirectory = "/models/auraface");
services.AddFaceRecognize().AddRekognitionProvider(o => o.Region = "us-east-1");
services.AddFaceRecognize().AddSimulationProvider();   // always 87.5%, never reads your images
```

AuraFace needs 265 MB of models on disk, downloaded once, never packaged
([README](src/Demarco.FaceRecognize.AuraFace/README.md)). Rekognition needs an AWS account and **sends your
images to Amazon** ([README](src/Demarco.FaceRecognize.Rekognition/README.md)).

Without a container:

```csharp
IFaceComparer comparer = new FaceComparer(
    new AuraFaceComparisonProvider(new AuraFaceOptions { ModelDirectory = "/models/auraface" }));
```

Then compare. This is the code that never changes when the backend does:

```csharp
public sealed class MyService(IFaceComparer comparer)
{
    public async Task<string> DescribeAsync(Stream a, Stream b, CancellationToken ct)
    {
        var result = await comparer.CompareAsync(a, b, ct);

        if (!result.IsSuccess)
            return $"Could not analyse: {result.FailureReason}";

        return $"{result.SimilarityPercentage:F1}% similar (via {result.ProviderName})";
    }
}
```

## Four things to know before you build on this

**We report a percentage. You choose the threshold.** There is no `IsMatch`, and that is deliberate — what
counts as "the same person" depends on your risk tolerance, not on this library. A bank and a photo-tagging
app should not share a cut-off, so we decline to pick one for you.

**Failure is a result, not an exception.** No face detected, unreadable image, backend down — all come back
as `IsSuccess == false` with a `FailureReason`. Exceptions mean *you* made a mistake: a null stream, or a
provider you forgot to register. Wrapping `CompareAsync` in a `try/catch` to handle "no face found" means
you have misread the contract.

**On failure, `SimilarityPercentage` is `null` — never `0`.** A zero would be indistinguishable from a
genuine zero-similarity answer.

**Handle unknown failure reasons.** New codes ship in MINOR releases, so always give your `switch` a
discard arm:

```csharp
var text = result.FailureReason switch
{
    FaceComparisonFailureReason.NoFaceDetectedInFirstImage => "No face in the first photo.",
    FaceComparisonFailureReason.InvalidImage              => "That file could not be read.",
    _                                                     => "Comparison unavailable.",
};
```

Without the `_` arm your code compiles today and throws the day a new code ships.

## What works today

| Provider | What it needs | Where your images go | Recognition verified by tests? |
|---|---|---|---|
| **AuraFace** | 265 MB of models on disk | Stay on your machine | **Yes** — against committed fixtures |
| **Amazon Rekognition** | An AWS account; US$0.0010 per comparison | **Sent to Amazon** | **No** — the SDK client is faked |
| **Simulation** | Nothing | Nowhere — it never reads them | n/a — it always returns 87.5% |

Liveness detection, face search, and enrolment are out of scope.

**The two real providers do not behave identically.** The contract is the same; the behaviour is not — several
faces, no-face attribution, image formats, and when misconfiguration surfaces all differ. Before switching,
read the [divergence table](src/Demarco.FaceRecognize.Rekognition/README.md#it-does-not-behave-like-the-auraface-provider).

Measured on the committed fixtures: the same person photographed years apart scores **57.3%**; different
people score **6.9–22.5%**. Three data points, not a calibration — do not build a threshold on them.

**AuraFace's accuracy varies by ethnicity**, as its authors state, and it is less accurate than the original
ArcFace — the trade for being Apache 2.0 and commercially usable. If your system makes decisions about
people, those are your constraints too.

The simulation does not read your images at all. Two photos of different people score 87.5%; so do two
photos of a cat. Never register it where a result will be trusted.

## Try it

Two harnesses, one per real provider. There is no in-app switch — run both and compare the screens.

```bash
# AuraFace. Without the models it falls back to the simulation and says so on the page.
AuraFace__ModelDirectory=/models/auraface dotnet run --project samples/Demarco.FaceRecognize.WebSample

# Amazon Rekognition. Needs AWS credentials; every comparison is billed and sends your images to Amazon.
Rekognition__Region=us-east-1 dotnet run --project samples/Demarco.FaceRecognize.RekognitionSample
```

Walkthroughs: [AuraFace](docs/quickstart.md) · [Rekognition](docs/rekognition-quickstart.md).

## Tests

```bash
dotnet test                                                                    # offline, no models needed
dotnet test --settings tests/Demarco.FaceRecognize.Tests/with-models.runsettings # the real ones
```

The default run is green on a clean clone. The gated run is where AuraFace is actually exercised — if you
touched the pipeline, run it.

## Repository layout

```text
src/Demarco.FaceRecognize/               the contract, and the core that guards/times/logs every call
src/Demarco.FaceRecognize.Simulation/    the simulated provider
src/Demarco.FaceRecognize.AuraFace/      local ONNX recognition
src/Demarco.FaceRecognize.Rekognition/   Amazon Rekognition
tests/Demarco.FaceRecognize.Tests/       the shared contract suite, and the provider-swap proof
samples/…WebSample/                      browser harness for AuraFace
samples/…RekognitionSample/              browser harness for Rekognition
```

Every backend is a package under `src/` that depends on the core and that nothing depends on. **Adding one
requires zero changes to the core** — three backends in, that has held every time, and it is verified by diff
rather than asserted.

`Demarco.FaceRecognize.AuraFace` was reserved, and deliberately left empty, until it could hold *real*
recognition. Naming a stub after a real backend is how a stub ends up trusted in production.

## Contributing a provider

1. New package under `src/`, referencing the core only.
2. Implement `IFaceComparisonProvider`. Do not touch the core — if you need to, the abstraction is wrong.
3. Normalise similarity to 0–100 and unit-test the mapping.
4. Map backend errors onto `FaceComparisonFailureReason`.
5. Never throw for expected outcomes. Never log image bytes.
6. Document which backend version you verified against.

Governance and the rules above: [.specify/memory/constitution.md](.specify/memory/constitution.md).

## Versioning

`0.1.0`. The condition set for `1.0.0` — "a real backend implemented against this surface *unchanged*" — was
met by AuraFace, and the decision was deferred pending Rekognition, on the grounds that a remote paid service
might have something to say about a contract shaped by local inference.

It did, and the core still did not move. That is strong evidence.

Two things still argue for waiting, and both are honest rather than procedural:

- **Rekognition's real behaviour is not tested.** Its SDK client is faked, so this repository verifies our
  reading of AWS's documentation, not AWS. Freezing a contract on an unverified provider is premature.
- **The divergence table suggests the contract is *under*-specified rather than wrong.** There is no
  vocabulary for "the backend chose a face for you", so consumers learn it from prose. `1.0.0` would freeze
  that gap along with everything else.
