# Phase 1 Contract: Public API Surface

**Feature**: `003-rekognition-provider` | **Date**: 2026-07-15

**The core's public surface does not change.** Again. `IFaceComparer`, `IFaceComparisonProvider`,
`FaceComparisonResult`, and `FaceComparisonFailureReason` are exactly as feature 001 shipped them — now
carrying a third backend that disagrees with the contract in three places and still needed no edit to it.

Signatures are the contract; bodies are illustrative.

---

## New package — `Demarco.FaceRecognize.Rekognition`

### `RekognitionOptions`

```csharp
namespace Demarco.FaceRecognize.Rekognition;

/// <summary>Where and how to reach Amazon Rekognition.</summary>
public sealed class RekognitionOptions
{
    /// <summary>The AWS region, e.g. "us-east-1". Required. Rekognition is not available in every region.</summary>
    public string Region { get; set; } = string.Empty;

    /// <summary>
    /// The largest image accepted, in bytes. Defaults to the service's 5 MB cap.
    /// </summary>
    /// <remarks>
    /// Oversized images are rejected locally, without a billed call. Raising this above 5 MB only moves the
    /// rejection to AWS and costs you a round trip to get there.
    /// </remarks>
    public long MaxImageBytes { get; set; } = 5 * 1024 * 1024;
}
```

**There is no credentials property, and that is deliberate.** The SDK's own chain — environment, profile, IAM
role, container credentials — resolves them. An `AccessKey` property here would invite secrets into
`appsettings.json`, which is the failure this library should make harder rather than easier. Need explicit
credentials? Inject a configured client.

### `RekognitionComparisonProvider`

```csharp
namespace Demarco.FaceRecognize.Rekognition;

/// <summary>
/// Face comparison backed by Amazon Rekognition.
/// </summary>
/// <remarks>
/// <para>
/// <strong>This provider sends your images to Amazon.</strong> That is not a configuration detail — switching
/// to it from a local provider is a privacy decision.
/// </para>
/// <para>
/// It <strong>does not behave identically to the AuraFace provider</strong>. See the divergence table in the
/// README: several faces succeed here and fail there, and a missing face in the second image is misreported
/// as the first.
/// </para>
/// </remarks>
public sealed class RekognitionComparisonProvider : IFaceComparisonProvider, IDisposable
{
    /// <summary>Builds and owns an SDK client from <paramref name="options"/>.</summary>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentException"><see cref="RekognitionOptions.Region"/> is empty.</exception>
    public RekognitionComparisonProvider(RekognitionOptions options);

    /// <summary>
    /// Uses a client you already configured. <strong>You keep ownership</strong> — this provider will not
    /// dispose it.
    /// </summary>
    /// <remarks>Use this for a custom retry policy, a VPC endpoint, an assumed role, or a fake in tests.</remarks>
    public RekognitionComparisonProvider(IAmazonRekognition client, RekognitionOptions options);

    /// <inheritdoc />
    public string ProviderName => "rekognition";

    /// <inheritdoc />
    /// <remarks>
    /// Credentials, permissions, and region availability cannot be checked without a billed call, so a
    /// misconfiguration surfaces here as a <c>ProviderFailure</c> result rather than at startup. This differs
    /// from the AuraFace provider, which validates when it loads its models.
    /// </remarks>
    public Task<FaceComparisonResult> CompareAsync(
        Stream firstImage, Stream secondImage, CancellationToken cancellationToken = default);

    /// <summary>Disposes the SDK client, but only if this provider created it.</summary>
    public void Dispose();
}
```

The second constructor puts `IAmazonRekognition` — a vendor type — on this package's public surface. That is
allowed and correct: Principle I forbids backend types in the **core**, and this is a provider package whose
entire job is to be that backend. Feature 002 did the same thing in spirit by exposing a model directory path.

### Registration

```csharp
namespace Microsoft.Extensions.DependencyInjection;

public static class RekognitionServiceCollectionExtensions
{
    /// <summary>Registers Amazon Rekognition as the recognition provider.</summary>
    /// <remarks>Registered as a singleton; the container disposes it. Images are sent to Amazon.</remarks>
    public static IServiceCollection AddRekognitionProvider(
        this IServiceCollection services, Action<RekognitionOptions> configure);

    /// <summary>Registers Rekognition using a client you supply and continue to own.</summary>
    public static IServiceCollection AddRekognitionProvider(
        this IServiceCollection services, IAmazonRekognition client, Action<RekognitionOptions> configure);
}
```

---

## The swap, for the third time

```csharp
services.AddFaceRecognize().AddSimulationProvider();                              // feature 001
services.AddFaceRecognize().AddAuraFaceProvider(o => o.ModelDirectory = "...");   // feature 002
services.AddFaceRecognize().AddRekognitionProvider(o => o.Region = "us-east-1");  // this feature
```

And the consuming code, unchanged since feature 001:

```csharp
var result = await comparer.CompareAsync(first, second, ct);

if (result.IsSuccess)
    Console.WriteLine($"{result.SimilarityPercentage:F1}% via {result.ProviderName}");
```

**This is the strongest evidence the contract has produced.** A local ONNX pipeline and a remote paid service
with different face-counting semantics, different format support, and different failure timing — and the line
that asks for a comparison is byte-identical across all three.

---

## What is NOT identical, and must be read before switching

The contract holds. **The behaviour does not.** A consumer switching from AuraFace to Rekognition gets:

| Input | AuraFace | Rekognition |
|-------|----------|-------------|
| One face each | Success, a percentage | Success, **a different percentage** — different models, expected and correct |
| Several faces | `MultipleFacesDetected` | **Success**, comparing the largest face |
| No face in the **second** image | `NoFaceDetectedInSecondImage` | **`NoFaceDetectedInFirstImage`** — wrong, knowingly |
| A WebP image | Success | `InvalidImage` |
| Image over 5 MB | Success | `InvalidImage` |
| Bad configuration | throws at **startup** | `ProviderFailure` on **first comparison** |
| Your photograph | stays on your machine | **is sent to Amazon** |

Code that handled `MultipleFacesDetected` will simply stop seeing it. A startup smoke-test written against
AuraFace's validation will pass vacuously. Neither will fail loudly; both will be quietly wrong.

**The library's promise was always the contract, never the behaviour.** This table is what that distinction
costs, stated where a consumer will read it before it costs them instead.

---

## Versioning

The core stays `0.1.0` — its surface did not change. `Demarco.FaceRecognize.Rekognition` ships at `0.1.0`.

**On 1.0.0**: feature 002 met the stated condition — a real backend implemented against the surface
unchanged — and deferred the decision precisely because Rekognition had not been tried. It has now, and the
core did not move.

That is the evidence. It is now a judgement call rather than a missing fact, and two things argue for waiting:
this provider's real behaviour is **never tested** (the Principle III deviation), and the divergence table
above suggests the contract may be *under*-specified rather than wrong — there is no vocabulary for "the
backend chose a face for you", and consumers currently learn that from prose. Freezing at 1.0.0 freezes that
gap too.
