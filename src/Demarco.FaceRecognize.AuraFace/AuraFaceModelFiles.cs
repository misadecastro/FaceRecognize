namespace Demarco.FaceRecognize.AuraFace;

/// <summary>The model files this provider needs, and the startup validation that proves they are usable.</summary>
internal static class AuraFaceModelFiles
{
    /// <summary>SCRFD detector, ~17 MB. Emits the face box and the five landmarks alignment needs.</summary>
    public const string Detector = "scrfd_10g_bnkps.onnx";

    /// <summary>
    /// The AuraFace recognition model, ~249 MB.
    /// </summary>
    /// <remarks>
    /// <strong>The name is not a mistake and this file is not the wrong model.</strong> fal.ai kept
    /// InsightFace's <c>antelopev2</c> filenames deliberately, so that AuraFace drops into existing
    /// pipelines without configuration changes. The file says "glint"; the weights are AuraFace.
    /// </remarks>
    public const string Recognizer = "glintr100.onnx";

    private const string DownloadUrl = "https://huggingface.co/fal/AuraFace-v1";

    /// <summary>
    /// Resolves and validates the model paths, distinguishing the four ways this goes wrong.
    /// </summary>
    /// <remarks>
    /// Each case has a different fix, so each gets a different message. Collapsing them into "it didn't work"
    /// tells the operator only what they can already see.
    /// </remarks>
    /// <exception cref="AuraFaceModelException">Unconfigured, missing directory, or missing file.</exception>
    public static (string DetectorPath, string RecognizerPath) Resolve(AuraFaceOptions options)
    {
        if (string.IsNullOrWhiteSpace(options.ModelDirectory))
        {
            throw new AuraFaceModelException(
                $"{nameof(AuraFaceOptions)}.{nameof(AuraFaceOptions.ModelDirectory)} is not set. Set it to the " +
                $"directory holding '{Detector}' and '{Recognizer}', downloaded from {DownloadUrl}.");
        }

        var directory = options.ModelDirectory;

        if (!Directory.Exists(directory))
        {
            throw new AuraFaceModelException(
                $"The AuraFace model directory '{directory}' does not exist. Create it and place '{Detector}' " +
                $"and '{Recognizer}' there, from {DownloadUrl}.");
        }

        return (RequireFile(directory, Detector), RequireFile(directory, Recognizer));
    }

    /// <summary>
    /// Wraps a model-loading failure so a corrupt file is not mistaken for a missing one.
    /// </summary>
    /// <remarks>
    /// Loadability is proven by loading — we load at startup anyway, so validation is the load rather than an
    /// inspection that could disagree with it.
    /// </remarks>
    public static AuraFaceModelException Unloadable(string path, Exception inner) =>
        new($"The file '{path}' exists but could not be loaded as an ONNX model. It is corrupt, truncated, or " +
            $"not the expected model. Re-download it from {DownloadUrl}.",
            inner);

    private static string RequireFile(string directory, string fileName)
    {
        var path = Path.Combine(directory, fileName);

        if (!File.Exists(path))
        {
            throw new AuraFaceModelException(
                $"The model file '{fileName}' was not found in '{directory}'. Download it from {DownloadUrl}.");
        }

        return path;
    }
}
