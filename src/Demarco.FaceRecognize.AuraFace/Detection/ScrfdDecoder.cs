using SkiaSharp;

namespace Demarco.FaceRecognize.AuraFace.Detection;

/// <summary>Decoding of SCRFD's raw outputs into boxes and landmarks, plus non-maximum suppression.</summary>
/// <remarks>
/// SCRFD does not emit coordinates. It emits <em>distances from the anchor centre, measured in stride
/// units</em>. Every method here that takes a stride multiplies by it, and forgetting that multiplication is
/// the classic way to produce boxes 8–32× too small that are still, unmistakably, boxes.
/// </remarks>
internal static class ScrfdDecoder
{
    /// <summary>Decodes one box from distances to its left, top, right, and bottom edges.</summary>
    public static SKRect DecodeBox(SKPoint centre, ReadOnlySpan<float> distances, int stride) => new(
        centre.X - (distances[0] * stride),
        centre.Y - (distances[1] * stride),
        centre.X + (distances[2] * stride),
        centre.Y + (distances[3] * stride));

    /// <summary>Decodes the five landmarks, each an offset from the same anchor centre.</summary>
    public static void DecodeLandmarks(
        SKPoint centre,
        ReadOnlySpan<float> distances,
        int stride,
        Span<SKPoint> into)
    {
        for (var i = 0; i < DetectedFace.LandmarkCount; i++)
        {
            into[i] = new SKPoint(
                centre.X + (distances[i * 2] * stride),
                centre.Y + (distances[(i * 2) + 1] * stride));
        }
    }

    public static float IntersectionOverUnion(SKRect a, SKRect b)
    {
        var intersectionWidth = MathF.Max(0, MathF.Min(a.Right, b.Right) - MathF.Max(a.Left, b.Left));
        var intersectionHeight = MathF.Max(0, MathF.Min(a.Bottom, b.Bottom) - MathF.Max(a.Top, b.Top));
        var intersection = intersectionWidth * intersectionHeight;

        var union = (a.Width * a.Height) + (b.Width * b.Height) - intersection;

        return union <= 0 ? 0 : intersection / union;
    }

    /// <summary>Greedy NMS. Returns the kept detections, highest score first.</summary>
    public static List<DetectedFace> NonMaximumSuppression(List<DetectedFace> candidates, float iouThreshold)
    {
        var ordered = candidates.OrderByDescending(candidate => candidate.Score).ToList();
        var kept = new List<DetectedFace>();

        foreach (var candidate in ordered)
        {
            var suppressed = kept.Any(k => IntersectionOverUnion(k.Box, candidate.Box) > iouThreshold);

            if (!suppressed)
            {
                kept.Add(candidate);
            }
        }

        return kept;
    }
}
