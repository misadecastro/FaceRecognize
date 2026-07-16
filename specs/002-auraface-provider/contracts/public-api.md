# Phase 1 Contract: Public API Surface

**Feature**: `002-auraface-provider` | **Date**: 2026-07-15

**The core's public surface does not change.** `IFaceComparer`, `IFaceComparisonProvider`,
`FaceComparisonResult`, and `FaceComparisonFailureReason` are exactly as feature 001 shipped them. That is the
central claim of this feature, stated as a contract: everything below is *additive*, and lives in a new
package.

Signatures are the contract; bodies are illustrative.

---

## New package — `Demarco.FaceRecognize.AuraFace`

### `AuraFaceOptions`

```csharp
namespace Demarco.FaceRecognize.AuraFace;

/// <summary>Where the AuraFace model files live, and how the detector behaves.</summary>
public sealed class AuraFaceOptions
{
    /// <summary>
    /// Directory containing scrfd_10g_bnkps.onnx and glintr100.onnx. Required.
    /// </summary>
    /// <remarks>
    /// The library never downloads the models, never searches for them, and never reads them from a
    /// conventional location. You say where they are; we do not guess. Obtain them from
    /// https://huggingface.co/fal/AuraFace-v1 (Apache 2.0) — the two files total roughly 278 MB.
    /// </remarks>
    public string ModelDirectory { get; set; } = string.Empty;

    /// <summary>Minimum detector confidence for a candidate to count as a face. Defaults to 0.5.</summary>
    public float DetectionScoreThreshold { get; set; } = 0.5f;
}
```

### `AuraFaceComparisonProvider`

```csharp
namespace Demarco.FaceRecognize.AuraFace;

/// <summary>
/// Real face recognition using the AuraFace ONNX models. Detects one face per image, aligns it, embeds it,
/// and reports the cosine similarity between the two embeddings.
/// </summary>
/// <remarks>
/// <para>
/// Holds roughly 278 MB of loaded models. Construct once and share — it is thread-safe and intended as a
/// singleton. Constructing per comparison would reload the models every time.
/// </para>
/// <para>
/// Accuracy is bounded by AuraFace itself, which its authors state does not match the original ArcFace and
/// whose <strong>efficacy varies by ethnicity</strong>. Weigh that before deploying it against people.
/// </para>
/// </remarks>
public sealed class AuraFaceComparisonProvider : IFaceComparisonProvider, IDisposable
{
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is null.</exception>
    /// <exception cref="AuraFaceModelException">
    /// The models are unconfigured, missing, or unloadable. Thrown here, at construction — a missing model is
    /// misconfiguration, not an analysis outcome.
    /// </exception>
    public AuraFaceComparisonProvider(AuraFaceOptions options);

    /// <inheritdoc />
    public string ProviderName => "auraface";

    /// <inheritdoc />
    public Task<FaceComparisonResult> CompareAsync(
        Stream firstImage, Stream secondImage, CancellationToken cancellationToken = default);

    /// <summary>Releases the loaded models.</summary>
    public void Dispose();
}
```

`IDisposable` is the one shape feature 001's abstraction did not anticipate — and it needed no core change to
accommodate. The container disposes the singleton. That is the evidence for feature 001's SC-008.

### `AuraFaceModelException`

```csharp
namespace Demarco.FaceRecognize.AuraFace;

/// <summary>
/// The model files could not be used. Thrown at construction, never during a comparison.
/// </summary>
/// <remarks>
/// Deliberately an exception rather than a <see cref="FaceComparisonFailureReason"/>: a missing file is the
/// operator's problem to fix, not an answer about the faces in an image. Surfacing it as a failure result
/// would make "you forgot to configure me" indistinguishable from "no face found".
/// </remarks>
public sealed class AuraFaceModelException : Exception
{
    public AuraFaceModelException(string message);
    public AuraFaceModelException(string message, Exception innerException);
}
```

**Message obligations** — each names a different fix, and the tests assert all four (FR-015, SC-009):

| Cause | Message must name |
|-------|-------------------|
| `ModelDirectory` unset | the setting to set |
| Directory missing | the path we looked at |
| File missing | the file, and where to obtain it |
| File unloadable | that it is corrupt or the wrong file — not "missing" |

### Registration

```csharp
namespace Microsoft.Extensions.DependencyInjection;

public static class AuraFaceServiceCollectionExtensions
{
    /// <summary>Registers AuraFace as the recognition provider. Loads ~278 MB of models at startup.</summary>
    /// <exception cref="AuraFaceModelException">Models unconfigured, missing, or unloadable.</exception>
    public static IServiceCollection AddAuraFaceProvider(
        this IServiceCollection services, Action<AuraFaceOptions> configure);
}
```

Registered as a singleton so the container owns disposal.

---

## The swap this feature exists to prove

```csharp
// Before — feature 001
services.AddFaceRecognize().AddSimulationProvider();

// After — this feature
services.AddFaceRecognize().AddAuraFaceProvider(o => o.ModelDirectory = "/models/auraface");
```

Every other line is untouched. This is unchanged, and must stay unchanged:

```csharp
var result = await comparer.CompareAsync(first, second, ct);

if (result.IsSuccess)
    Console.WriteLine($"{result.SimilarityPercentage:F1}% via {result.ProviderName}");
```

`SC-003` verifies this by diff, not by assertion. If any comparison-requesting line had to change, the
abstraction leaked and the fix is the abstraction — not the caller.

---

## What consumers must now handle that they never could before

Feature 001's simulation always succeeded, so every failure path in consumer code was written blind. All of
them become reachable here:

| Reason | Now produced when |
|--------|-------------------|
| `NoFaceDetectedInFirstImage` / `...SecondImage` | Detector finds nothing above threshold |
| `MultipleFacesDetected` | More than one face — never silently the largest |
| `InvalidImage` | Not decodable as an image |
| `ProviderFailure` | Inference itself fails |

The discard arm the docs have insisted on since feature 001 stops being hypothetical.

**Also newly true**: `SimilarityPercentage` can be `0` on a **successful** result. Code that treats
`0` as "something went wrong" — a natural enough reading when the only provider always returned 87.5 — is now
wrong. Zero means the faces are dissimilar, and the analysis worked.

---

## Versioning

The core stays `0.1.0` — its surface did not change.

`Demarco.FaceRecognize.AuraFace` ships at `0.1.0` alongside it.

**This feature is the evidence 1.0.0 was waiting for.** Feature 001 said the contract freezes once a real
backend has been implemented against it unchanged. If this ships without a core edit, that condition is met
and 1.0.0 becomes a decision to make rather than a promise we cannot keep. It is not automatic: one backend is
one data point, and Amazon Rekognition — remote, paid, quota-limited, with its own scale — may still have
something to say about a contract shaped entirely by local inference.
