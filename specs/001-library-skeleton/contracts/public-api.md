# Phase 1 Contract: Public API Surface

**Feature**: `001-library-skeleton` | **Date**: 2026-07-15

For a library, the public API *is* the contract — there is no wire format to specify. Everything below is
the surface consumers bind to and that real backends will be held to. Changing any of it after `1.0.0` is a
MAJOR change under Principle V.

Signatures are the contract; bodies are illustrative.

---

## Core — `Demarco.FaceRecognize`

### `IFaceComparer` — what consumers inject

```csharp
namespace Demarco.FaceRecognize;

/// <summary>Compares faces in two images. This is the only type consumers need.</summary>
public interface IFaceComparer
{
    /// <exception cref="ArgumentNullException">Either stream is null.</exception>
    /// <exception cref="OperationCanceledException">Cancellation was requested.</exception>
    Task<FaceComparisonResult> CompareAsync(
        Stream firstImage,
        Stream secondImage,
        CancellationToken cancellationToken = default);
}
```

Consumer code depends on this and nothing else. Swapping providers never touches a file that references it
— that is FR-017 and acceptance scenario US3-2, stated as a type rule.

### `IFaceComparisonProvider` — what backends implement

```csharp
namespace Demarco.FaceRecognize;

/// <summary>A recognition backend. Implemented once per backend; never injected by consumers.</summary>
public interface IFaceComparisonProvider
{
    /// <summary>Identifies this backend on every result and in every log entry.</summary>
    string ProviderName { get; }

    /// <remarks>
    /// Implementations MUST NOT throw for expected analytical outcomes — return a failure result.
    /// Implementations MUST NOT log or persist image bytes.
    /// Implementations do not set Duration; the core stamps it.
    /// </remarks>
    Task<FaceComparisonResult> CompareAsync(
        Stream firstImage,
        Stream secondImage,
        CancellationToken cancellationToken = default);
}
```

Deliberately separate from `IFaceComparer` (D2): providers cannot reach the consumer-facing surface, and
guards, timing, and logging live in one place instead of being re-implemented — and eventually
mis-implemented — per backend.

### `FaceComparisonResult`

```csharp
namespace Demarco.FaceRecognize;

public sealed class FaceComparisonResult
{
    public bool IsSuccess { get; }
    public double? SimilarityPercentage { get; }   // null unless IsSuccess — never 0 on failure
    public FaceComparisonFailureReason? FailureReason { get; }
    public string? FailureMessage { get; }
    public string ProviderName { get; }
    public TimeSpan Duration { get; }

    public static FaceComparisonResult Success(double similarityPercentage, string providerName);
    public static FaceComparisonResult Failure(
        FaceComparisonFailureReason reason, string message, string providerName);
}
```

Invariants and their rationale: [data-model.md](../data-model.md). No public constructor — the factories are
the only door in, so a provider cannot construct a result that violates them.

There is deliberately no `IsMatch`. The library reports the percentage; threshold decisions belong to the
caller (FR-007).

### `FaceComparisonFailureReason`

```csharp
namespace Demarco.FaceRecognize;

/// <remarks>
/// New members may be added in MINOR releases. Consumers MUST handle unrecognised values —
/// always include a discard arm when switching over this enum.
/// </remarks>
public enum FaceComparisonFailureReason
{
    NoFaceDetectedInFirstImage = 1,
    NoFaceDetectedInSecondImage = 2,
    MultipleFacesDetected = 3,
    InvalidImage = 4,
    ProviderFailure = 5,
}
```

Explicit values, and no `0` member: a defaulted `FaceComparisonFailureReason` is meaningless, and leaving `0`
undefined makes an accidental `default` obvious instead of silently reading as a real reason.

### `FaceComparer` — the shipped implementation

```csharp
namespace Demarco.FaceRecognize;

public sealed class FaceComparer : IFaceComparer
{
    // FR-018: usable without a container. Logger is optional; omitting it is not an error.
    public FaceComparer(IFaceComparisonProvider provider, ILogger<FaceComparer>? logger = null);

    public Task<FaceComparisonResult> CompareAsync(
        Stream firstImage, Stream secondImage, CancellationToken cancellationToken = default);
}
```

Owns: null guards (FR-008), timing and `Duration` stamping, `ProviderName` stamping, and the structured log
entry (FR-015). Stateless; singleton-safe.

### Registration

```csharp
namespace Microsoft.Extensions.DependencyInjection;

public static class FaceRecognizeServiceCollectionExtensions
{
    /// <summary>Registers IFaceComparer. A provider must also be registered.</summary>
    public static IServiceCollection AddFaceRecognize(this IServiceCollection services);
}
```

Resolving `IFaceComparer` with no provider registered fails at resolution time with a message naming the
problem — not with a failure result at comparison time (spec Edge Cases, FR-008). A missing provider is
misconfiguration, not an analysis outcome.

---

## Provider — `Demarco.FaceRecognize.Simulation`

```csharp
namespace Demarco.FaceRecognize.Simulation;

/// <summary>
/// SIMULATION ONLY — performs no recognition. Always succeeds with <see cref="FixedSimilarityPercentage"/>,
/// regardless of input. Never register this in an environment where results are trusted.
/// </summary>
public sealed class SimulationFaceComparisonProvider : IFaceComparisonProvider
{
    public const double FixedSimilarityPercentage = 87.5;

    public string ProviderName => "simulation";

    public Task<FaceComparisonResult> CompareAsync(
        Stream firstImage, Stream secondImage, CancellationToken cancellationToken = default);
}
```

```csharp
namespace Microsoft.Extensions.DependencyInjection;

public static class SimulationServiceCollectionExtensions
{
    /// <summary>Registers the simulation provider. SIMULATION ONLY — see the provider's remarks.</summary>
    public static IServiceCollection AddSimulationProvider(this IServiceCollection services);
}
```

`FixedSimilarityPercentage` is public so tests assert against the constant rather than hardcoding `87.5` in
several places, which would leave the value pinned in more spots than the one that documents it.

The provider does not read, decode, or inspect the streams — but it MUST still honour `cancellationToken`,
so consumers can rely on cancellation working before a real backend arrives.

---

## Contract usage

```csharp
// With a container
services.AddFaceRecognize().AddSimulationProvider();

// Without one (FR-018)
IFaceComparer comparer = new FaceComparer(new SimulationFaceComparisonProvider());

// Consuming — this code is identical for every provider, forever. That is the whole point.
var result = await comparer.CompareAsync(first, second, ct);

if (result.IsSuccess)
    Console.WriteLine($"{result.SimilarityPercentage:F1}% via {result.ProviderName}");
else
    Console.WriteLine($"Failed: {result.FailureReason} — {result.FailureMessage}");
```

---

## Versioning

Ships as `0.1.0`. Pre-1.0 signals the contract is not yet frozen: it has never met a real backend, and the
first one may reveal a shape problem. Freezing at `1.0.0` before that is a promise we cannot yet keep.

`1.0.0` is appropriate once a real backend has been implemented against this surface unchanged — that is the
evidence the contract holds (SC-008).
