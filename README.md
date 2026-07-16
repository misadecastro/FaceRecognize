# Demarco.FaceRecognize

Provider-agnostic face comparison for .NET. Hand it two images, get back whether the analysis succeeded
and how similar the detected faces are — without your code knowing or caring which recognition backend
answered.

> **Status: `0.1.0`.** Real recognition works via AuraFace. A simulation provider also ships, for tests and
> demos on machines without the 265 MB of models. See [What works today](#what-works-today).

## Why this exists

Recognition backends get replaced. AuraFace today, Amazon Rekognition tomorrow, something local the year
after. This library exists so that the replacement is a registration change instead of a rewrite: the code
that asks for a comparison never learns which backend answered.

## Install

```bash
dotnet add package Demarco.FaceRecognize            # the contract
dotnet add package Demarco.FaceRecognize.AuraFace   # real recognition
```

## Use

```csharp
services
    .AddFaceRecognize()
    .AddAuraFaceProvider(o => o.ModelDirectory = "/models/auraface");
```

AuraFace needs its model files on disk — 265 MB, downloaded once, never packaged with the library. See
[the provider's README](src/Demarco.FaceRecognize.AuraFace/README.md).

For tests and demos on a machine without them, swap in the simulation. Note what does *not* change:

```csharp
services.AddFaceRecognize().AddSimulationProvider();   // always 87.5%, ignores your images
```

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

| | Status |
|---|---|
| The comparison contract | Done and tested |
| **Real face recognition (AuraFace)** | **Done** — requires 265 MB of models on disk |
| Provider swapping | Done, and proven against a real backend |
| Logging, timing, guards | Done |
| The simulation provider | Done — always 87.5%, for offline tests and demos |
| Amazon Rekognition | Not implemented |
| Liveness detection, face search, enrolment | Out of scope |

Measured on the committed fixtures: the same person photographed years apart scores **57.3%**; different
people score **6.9–22.5%**. Three data points, not a calibration — do not build a threshold on them.

**AuraFace's accuracy varies by ethnicity**, as its authors state, and it is less accurate than the original
ArcFace — the trade for being Apache 2.0 and commercially usable. If your system makes decisions about
people, those are your constraints too.

The simulation does not read your images at all. Two photos of different people score 87.5%; so do two
photos of a cat. Never register it where a result will be trusted.

## Try it

```bash
# Real recognition — needs the models
AuraFace__ModelDirectory=/models/auraface dotnet run --project samples/Demarco.FaceRecognize.WebSample

# Or without them: the harness falls back to the simulation and says so on the page
dotnet run --project samples/Demarco.FaceRecognize.WebSample
```

Full walkthrough, including obtaining the models: [docs/quickstart.md](docs/quickstart.md).

## Tests

```bash
dotnet test                                                                    # offline, no models needed
dotnet test --settings tests/Demarco.FaceRecognize.Tests/with-models.runsettings # the real ones
```

The default run is green on a clean clone. The gated run is where AuraFace is actually exercised — if you
touched the pipeline, run it.

## Repository layout

```text
src/Demarco.FaceRecognize/              the contract, and the core that guards/times/logs every call
src/Demarco.FaceRecognize.Simulation/   the simulated provider
tests/Demarco.FaceRecognize.Tests/      contract tests, and the provider-swap proof
samples/…WebSample/                     a browser harness, consuming the library like any other app
```

Every backend is a package under `src/` that depends on the core and that nothing depends on. Adding one
requires zero changes to the core — that is the rule the whole design serves, and
`ProviderSwapTests` is what keeps it honest.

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

`0.1.0`. The condition set for `1.0.0` — "a real backend implemented against this surface *unchanged*" — has
now been met: AuraFace landed with zero changes to the core, verified by diff. That makes `1.0.0` a decision
to take rather than a promise we cannot keep.

It is not automatic. One backend is one data point, and it is a *local* one. Amazon Rekognition is remote,
paid, quota-limited, and asynchronous at scale; it may yet have something to say about a contract shaped
entirely by loading models off a disk.
