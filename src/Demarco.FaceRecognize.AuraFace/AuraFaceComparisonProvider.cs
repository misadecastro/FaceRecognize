using Demarco.FaceRecognize.AuraFace.Alignment;
using Demarco.FaceRecognize.AuraFace.Detection;
using Demarco.FaceRecognize.AuraFace.Imaging;
using Demarco.FaceRecognize.AuraFace.Recognition;
using SkiaSharp;

namespace Demarco.FaceRecognize.AuraFace;

/// <summary>
/// Real face recognition using the AuraFace ONNX models. Detects one face per image, aligns it, embeds it,
/// and reports the cosine similarity between the two embeddings.
/// </summary>
/// <remarks>
/// <para>
/// Holds roughly 265 MB of loaded models. Construct once and share — it is thread-safe and intended as a
/// singleton. Constructing one per comparison reloads the models every time.
/// </para>
/// <para>
/// <strong>Accuracy is bounded by AuraFace itself.</strong> Its authors state it does not match the original
/// ArcFace, and that its <strong>efficacy varies by ethnicity</strong>. Weigh that before deploying it
/// against people. This library exposes the model honestly; it cannot make it fairer than it is.
/// </para>
/// <para>
/// This type reports a percentage. It does not decide whether two faces belong to the same person — that
/// threshold depends on your risk tolerance and stays with you.
/// </para>
/// </remarks>
public sealed class AuraFaceComparisonProvider : IFaceComparisonProvider, IDisposable
{
    private readonly ScrfdFaceDetector _detector;
    private readonly ArcFaceEmbedder _embedder;

    /// <summary>
    /// Loads the models and validates them. This is the expensive call; make it once.
    /// </summary>
    /// <param name="options">Where the models live.</param>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="AuraFaceModelException">
    /// The models are unconfigured, missing, or unloadable. Thrown here, at construction — a missing model is
    /// misconfiguration, not an analysis outcome.
    /// </exception>
    public AuraFaceComparisonProvider(AuraFaceOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);

        var (detectorPath, recognizerPath) = AuraFaceModelFiles.Resolve(options);

        _detector = new ScrfdFaceDetector(detectorPath, options.DetectionScoreThreshold);

        try
        {
            _embedder = new ArcFaceEmbedder(recognizerPath);
        }
        catch
        {
            _detector.Dispose();
            throw;
        }
    }

    /// <inheritdoc />
    public string ProviderName => "auraface";

    /// <inheritdoc />
    public Task<FaceComparisonResult> CompareAsync(
        Stream firstImage,
        Stream secondImage,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(Compare(firstImage, secondImage, cancellationToken));
    }

    /// <summary>Releases the loaded models.</summary>
    public void Dispose()
    {
        _detector.Dispose();
        _embedder.Dispose();
    }

    private FaceComparisonResult Compare(Stream firstImage, Stream secondImage, CancellationToken cancellationToken)
    {
        using var first = SkiaImageLoader.TryDecode(firstImage);
        using var second = SkiaImageLoader.TryDecode(secondImage);

        if (first is null || second is null)
        {
            return Failure(FaceComparisonFailureReason.InvalidImage, "The image could not be read.");
        }

        if (!TryFindSingleFace(first, cancellationToken, out var firstFace, out var firstFailure))
        {
            return firstFailure!;
        }

        if (!TryFindSingleFace(second, cancellationToken, out var secondFace, out var secondFailure))
        {
            // Remap a first-image reason onto the second image. Which photograph to retake is the whole
            // value of these codes; a generic "no face found" would leave the caller guessing.
            return secondFailure!.FailureReason == FaceComparisonFailureReason.NoFaceDetectedInFirstImage
                ? Failure(
                    FaceComparisonFailureReason.NoFaceDetectedInSecondImage,
                    "No face was detected in the second image.")
                : secondFailure;
        }

        float[] firstEmbedding;
        float[] secondEmbedding;

        try
        {
            using var firstAligned = FaceAligner.Align(first, firstFace!.Landmarks);
            using var secondAligned = FaceAligner.Align(second, secondFace!.Landmarks);

            firstEmbedding = _embedder.Embed(firstAligned, cancellationToken);
            secondEmbedding = _embedder.Embed(secondAligned, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return Failure(FaceComparisonFailureReason.ProviderFailure, $"Recognition failed: {ex.Message}");
        }

        var cosine = ArcFaceEmbedder.CosineSimilarity(firstEmbedding, secondEmbedding);

        // Clamped at zero, then scaled. Negative cosines mean "not alike at all", and reporting them as a
        // negative percentage would break the contract's 0-100 scale. This is a SUCCESS at 0 — the analysis
        // worked and the answer is "these are not the same face".
        var percentage = Math.Clamp(MathF.Max(cosine, 0f) * 100f, 0f, 100f);

        return FaceComparisonResult.Success(percentage, ProviderName);
    }

    private bool TryFindSingleFace(
        SKBitmap image,
        CancellationToken cancellationToken,
        out DetectedFace? face,
        out FaceComparisonResult? failure)
    {
        IReadOnlyList<DetectedFace> faces;

        try
        {
            faces = _detector.Detect(image, cancellationToken);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            face = null;
            failure = Failure(FaceComparisonFailureReason.ProviderFailure, $"Detection failed: {ex.Message}");
            return false;
        }

        switch (faces.Count)
        {
            case 0:
                face = null;
                failure = Failure(
                    FaceComparisonFailureReason.NoFaceDetectedInFirstImage,
                    "No face was detected in the first image.");
                return false;

            case 1:
                face = faces[0];
                failure = null;
                return true;

            default:
                // Deliberately not "pick the largest". The caller said one face per image; silently choosing
                // one would be inventing an intent they never expressed, and getting it wrong invisibly.
                face = null;
                failure = Failure(
                    FaceComparisonFailureReason.MultipleFacesDetected,
                    $"{faces.Count} faces were detected where exactly one was required.");
                return false;
        }
    }

    private FaceComparisonResult Failure(FaceComparisonFailureReason reason, string message) =>
        FaceComparisonResult.Failure(reason, message, ProviderName);
}
