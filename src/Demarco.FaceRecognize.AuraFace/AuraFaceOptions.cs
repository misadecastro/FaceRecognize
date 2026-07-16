namespace Demarco.FaceRecognize.AuraFace;

/// <summary>Where the AuraFace model files live, and how the detector behaves.</summary>
public sealed class AuraFaceOptions
{
    /// <summary>
    /// The directory containing <c>scrfd_10g_bnkps.onnx</c> and <c>glintr100.onnx</c>. Required.
    /// </summary>
    /// <remarks>
    /// <para>
    /// The library never downloads the models, never searches for them, and never reads them from a
    /// conventional location. You say where they are; we do not guess.
    /// </para>
    /// <para>
    /// Obtain them from <see href="https://huggingface.co/fal/AuraFace-v1"/> (Apache 2.0). The two files
    /// total roughly 265 MB — the other five in that release are not used.
    /// </para>
    /// </remarks>
    public string ModelDirectory { get; set; } = string.Empty;

    /// <summary>
    /// The minimum detector confidence for a candidate to count as a face. Defaults to <c>0.5</c>.
    /// </summary>
    /// <remarks>
    /// Lowering it finds more faces and more things that are not faces; raising it does the reverse. Both
    /// directions change which images report <see cref="FaceComparisonFailureReason.NoFaceDetectedInFirstImage"/>
    /// and which report <see cref="FaceComparisonFailureReason.MultipleFacesDetected"/>.
    /// </remarks>
    public float DetectionScoreThreshold { get; set; } = 0.5f;
}
