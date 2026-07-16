# Demarco.FaceRecognize

Provider-agnostic face comparison for .NET. Hand it two images, get back whether the analysis succeeded
and how similar the detected faces are — without your code knowing or caring which recognition backend
answered.

> **Status: skeleton (`0.1.0`).** The only provider that ships today is a **simulation** that always
> reports 87.5%, whatever you upload. The contract is real and final; the recognition is not there yet.
> See [What works today](#what-works-today).

## Why this exists

Recognition backends get replaced. AuraFace today, Amazon Rekognition tomorrow, something local the year
after. This library exists so that the replacement is a registration change instead of a rewrite: the code
that asks for a comparison never learns which backend answered.

## Install

```bash
dotnet add package Demarco.FaceRecognize            # the contract
dotnet add package Demarco.FaceRecognize.Simulation # a provider (simulated, for now)
```

## Use

With dependency injection:

```csharp
services.AddFaceRecognize().AddSimulationProvider();
```

Without a container:

```csharp
IFaceComparer comparer = new FaceComparer(new SimulationFaceComparisonProvider());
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
| Provider swapping | Done, enforced by `ProviderSwapTests` |
| Logging, timing, guards | Done |
| The simulation provider | Done — always succeeds at 87.5% |
| **Real face recognition** | **Not implemented** |
| AuraFace / Amazon Rekognition | Not implemented |
| Image format validation | Not implemented (no backend decodes images yet) |

The simulation does not read your images. Two photos of different people score 87.5%. So do two photos of
a cat. It exists so consumer code can be written and demonstrated before a backend is available — never
register it where a result will be trusted.

## Try it

```bash
dotnet run --project samples/Demarco.FaceRecognize.WebSample
```

Upload two images and see the result. Full walkthrough: [docs/quickstart.md](docs/quickstart.md).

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

`Demarco.FaceRecognize.AuraFace` is deliberately unused and reserved for the package that performs *real*
AuraFace recognition. Naming a stub after a real backend is how a stub ends up trusted in production.

## Contributing a provider

1. New package under `src/`, referencing the core only.
2. Implement `IFaceComparisonProvider`. Do not touch the core — if you need to, the abstraction is wrong.
3. Normalise similarity to 0–100 and unit-test the mapping.
4. Map backend errors onto `FaceComparisonFailureReason`.
5. Never throw for expected outcomes. Never log image bytes.
6. Document which backend version you verified against.

Governance and the rules above: [.specify/memory/constitution.md](.specify/memory/constitution.md).

## Versioning

`0.1.0`. Pre-1.0 is deliberate: this contract has never met a real backend, and the first one may reveal a
shape problem. `1.0.0` comes when a real backend has been implemented against this surface *unchanged* —
that is evidence the contract holds, and until then freezing it would be a promise we cannot keep.
