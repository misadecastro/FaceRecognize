using SkiaSharp;

namespace Demarco.FaceRecognize.AuraFace.Alignment;

/// <summary>Warps a detected face onto ArcFace's canonical 112×112 frame.</summary>
/// <remarks>
/// Not optional, and not a tidy-up. <c>glintr100</c> was trained on faces aligned exactly this way; handing
/// it a plain crop asks it to embed something from a distribution it has never seen. The result is not an
/// error — it is worse embeddings, silently.
/// </remarks>
internal static class FaceAligner
{
    /// <summary>The frame the model expects.</summary>
    public const int OutputSize = 112;

    /// <summary>
    /// ArcFace's canonical landmark positions for a 112×112 crop, in the same order as
    /// <see cref="Detection.DetectedFace.Landmarks"/>: left eye, right eye, nose, left mouth, right mouth.
    /// </summary>
    /// <remarks>
    /// These are fixed constants from InsightFace (<c>arcface_dst</c>), not tunable parameters. Changing them
    /// changes what the model sees.
    /// </remarks>
    private static readonly SKPoint[] Reference =
    [
        new(38.2946f, 51.6963f),
        new(73.5318f, 51.5014f),
        new(56.0252f, 71.7366f),
        new(41.5493f, 92.3655f),
        new(70.7299f, 92.2041f),
    ];

    /// <summary>Produces the aligned 112×112 crop. Caller disposes.</summary>
    public static SKBitmap Align(SKBitmap image, SKPoint[] landmarks)
    {
        var transform = SimilarityTransform.Solve(landmarks, Reference);

        var aligned = new SKBitmap(
            new SKImageInfo(OutputSize, OutputSize, SKColorType.Rgba8888, SKAlphaType.Unpremul));

        using var canvas = new SKCanvas(aligned);
        canvas.Clear(SKColors.Black);
        canvas.SetMatrix(transform.ToMatrix());

        using var paint = new SKPaint { FilterQuality = SKFilterQuality.Low, IsAntialias = false };
        canvas.DrawBitmap(image, 0, 0, paint);

        return aligned;
    }
}
