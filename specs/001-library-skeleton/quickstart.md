# Quickstart: Demarco.FaceRecognize Skeleton

**Feature**: `001-library-skeleton` | **Date**: 2026-07-15

Target: fresh checkout to a comparison result in the browser in under 10 minutes (SC-001).

> **This skeleton performs no face recognition.** The shipped provider is a simulation that always reports
> success at 87.5% regardless of what you upload — including two photos of different people, or two photos
> of a cat. That is intended: this feature exists to establish the contract, not to recognise faces.

## Prerequisites

- .NET 8 SDK

```bash
dotnet --version   # expect 8.x
```

## Run the web harness

```bash
git clone <repo> && cd Demarco.FaceRecognize
dotnet run --project samples/Demarco.FaceRecognize.WebSample
```

Open the URL printed in the console. Choose two images, submit, and the page shows the outcome, the
similarity percentage, and the provider that answered — which will read `simulation`.

## Run the tests

```bash
dotnet test
```

Everything runs offline. Nothing here reaches a network or a paid backend (Principle III).

## Use the library

Install the core and one provider:

```bash
dotnet add package Demarco.FaceRecognize
dotnet add package Demarco.FaceRecognize.Simulation
```

With dependency injection:

```csharp
services.AddFaceRecognize().AddSimulationProvider();
```

Without a container:

```csharp
IFaceComparer comparer = new FaceComparer(new SimulationFaceComparisonProvider());
```

Then compare — this code never changes when the provider does:

```csharp
public sealed class MyService(IFaceComparer comparer)
{
    public async Task<string> DescribeAsync(Stream a, Stream b, CancellationToken ct)
    {
        var result = await comparer.CompareAsync(a, b, ct);

        if (!result.IsSuccess)
            return $"Could not analyse: {result.FailureReason} — {result.FailureMessage}";

        return $"{result.SimilarityPercentage:F1}% similar (via {result.ProviderName})";
    }
}
```

## Things worth knowing before you build on this

**The library does not tell you whether it is the same person.** It returns a percentage; the threshold is
yours to choose. This is deliberate (FR-007) — the right cut-off depends on your risk tolerance, not on the
library.

**Failure is a result, not an exception.** No face detected, unreadable image, backend down: all return
`IsSuccess == false` with a `FailureReason`. Exceptions mean *you* made a mistake — a null stream, or a
missing provider registration.

**On failure, `SimilarityPercentage` is `null`, never `0`.** A zero would be indistinguishable from a real
zero-similarity answer.

**Handle unknown failure reasons.** New reason codes arrive in MINOR releases, so always give your `switch`
a discard arm:

```csharp
var message = result.FailureReason switch
{
    FaceComparisonFailureReason.NoFaceDetectedInFirstImage  => "No face in the first photo.",
    FaceComparisonFailureReason.NoFaceDetectedInSecondImage => "No face in the second photo.",
    FaceComparisonFailureReason.MultipleFacesDetected       => "Please use photos with one face.",
    FaceComparisonFailureReason.InvalidImage                => "That file could not be read.",
    _                                                       => "Comparison unavailable. Try again.",
};
```

Without the `_` arm your code compiles today and throws the day a new code ships.

**Swapping providers is a registration change.** Nothing above changes. That is the point of the library, and
`ProviderSwapTests` is what keeps it true.

**Logging is optional and payload-free.** Supply an `ILogger` and you get provider, outcome, reason, and
duration per comparison. Image bytes are never logged or written to disk (FR-016).

## What is not here yet

Real recognition, AuraFace, Amazon Rekognition, image format validation, and any performance
characteristics. The simulation cannot fail, so the failure reason codes exist in the contract but nothing
shipped produces them yet — write your failure handling against them anyway, because a real backend will.
