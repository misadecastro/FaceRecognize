using SkiaSharp;

namespace Demarco.FaceRecognize.AuraFace.Detection;

/// <summary>A face found by the detector, in <strong>original image</strong> coordinates.</summary>
/// <param name="Box">Bounding box.</param>
/// <param name="Score">Detector confidence.</param>
/// <param name="Landmarks">
/// Exactly five points, in this order: left eye, right eye, nose, left mouth corner, right mouth corner.
/// </param>
/// <remarks>
/// <para>
/// <strong>The landmark order is load-bearing.</strong> Alignment maps these positionally onto ArcFace's
/// canonical reference points. Swap two and the face is aligned to a rotated frame — no exception, no
/// warning, just embeddings that quietly stop meaning anything.
/// </para>
/// <para>
/// <strong>Coordinates are in original image space</strong>, already mapped back from the detector's padded
/// 640×640 input. Leaving them in detector space produces boxes that still look face-shaped and landmarks
/// that are wrong by a scale factor.
/// </para>
/// </remarks>
internal sealed record DetectedFace(SKRect Box, float Score, SKPoint[] Landmarks)
{
    /// <summary>Number of landmarks the <c>bnkps</c> detector variant emits.</summary>
    public const int LandmarkCount = 5;
}
