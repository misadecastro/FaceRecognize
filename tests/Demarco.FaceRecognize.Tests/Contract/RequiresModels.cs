namespace Demarco.FaceRecognize.Tests.Contract;

/// <summary>
/// Marks tests that need the AuraFace model files on disk.
/// </summary>
/// <remarks>
/// <para>
/// These are excluded from the default run, because ~265 MB of models is not a reasonable price for
/// <c>dotnet test</c> on a fresh clone (Constitution Principle III; SC-005).
/// </para>
/// <para>
/// Run them with:
/// </para>
/// <code>dotnet test --filter Category=RequiresModels</code>
/// <para>
/// Set <c>AURAFACE_MODEL_DIR</c> to point at the directory holding <c>scrfd_10g_bnkps.onnx</c> and
/// <c>glintr100.onnx</c>. Defaults to <c>models/auraface</c> at the repository root.
/// </para>
/// <para>
/// <strong>The honest cost of this gate</strong>: the tests that prove this provider actually works are the
/// ones that do not run by default. If you touched anything under <c>src/Demarco.FaceRecognize.AuraFace/</c>,
/// run them.
/// </para>
/// </remarks>
public static class RequiresModels
{
    public const string Category = "RequiresModels";

    private const string EnvironmentVariable = "AURAFACE_MODEL_DIR";

    /// <summary>The configured model directory.</summary>
    public static string ModelDirectory =>
        Environment.GetEnvironmentVariable(EnvironmentVariable) is { Length: > 0 } configured
            ? configured
            : Path.Combine(RepositoryRoot(), "models", "auraface");

    private static string RepositoryRoot()
    {
        var directory = new DirectoryInfo(AppContext.BaseDirectory);

        while (directory is not null && !File.Exists(Path.Combine(directory.FullName, "Demarco.FaceRecognize.slnx")))
        {
            directory = directory.Parent;
        }

        return directory?.FullName ?? AppContext.BaseDirectory;
    }
}
