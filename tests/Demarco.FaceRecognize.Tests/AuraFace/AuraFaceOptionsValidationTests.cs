using Demarco.FaceRecognize.AuraFace;

namespace Demarco.FaceRecognize.Tests.AuraFace;

/// <summary>
/// The four ways model configuration goes wrong, and the four different fixes.
/// </summary>
/// <remarks>
/// <para>
/// Collapsing these into "it didn't work" would tell the operator only what they can already see. Each test
/// here asserts the message names the specific problem, because that is the difference between a five-second
/// fix and an afternoon.
/// </para>
/// <para>
/// Three of the four need no model files and run on every build. Only the unloadable case needs bytes on
/// disk, and it makes its own.
/// </para>
/// </remarks>
public class AuraFaceOptionsValidationTests : IDisposable
{
    private readonly string _scratch = Path.Combine(Path.GetTempPath(), $"auraface-tests-{Guid.NewGuid():N}");

    public void Dispose()
    {
        if (Directory.Exists(_scratch))
        {
            Directory.Delete(_scratch, recursive: true);
        }

        GC.SuppressFinalize(this);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    public void An_unset_directory_names_the_setting_to_set(string directory)
    {
        var ex = Assert.Throws<AuraFaceModelException>(
            () => new AuraFaceComparisonProvider(new AuraFaceOptions { ModelDirectory = directory }));

        Assert.Contains(nameof(AuraFaceOptions.ModelDirectory), ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_missing_directory_names_the_path_it_looked_at()
    {
        var missing = Path.Combine(_scratch, "not-here");

        var ex = Assert.Throws<AuraFaceModelException>(
            () => new AuraFaceComparisonProvider(new AuraFaceOptions { ModelDirectory = missing }));

        Assert.Contains(missing, ex.Message, StringComparison.Ordinal);
        Assert.DoesNotContain("could not be loaded", ex.Message, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public void A_missing_model_file_names_the_file_and_where_to_get_it()
    {
        Directory.CreateDirectory(_scratch);

        var ex = Assert.Throws<AuraFaceModelException>(
            () => new AuraFaceComparisonProvider(new AuraFaceOptions { ModelDirectory = _scratch }));

        Assert.Contains("scrfd_10g_bnkps.onnx", ex.Message, StringComparison.Ordinal);
        Assert.Contains("huggingface.co/fal/AuraFace-v1", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_missing_recognizer_is_named_specifically_rather_than_generically()
    {
        // The detector is present, the recogniser is not. A generic "models missing" would send the operator
        // hunting through a directory that is 90% correct.
        Directory.CreateDirectory(_scratch);
        File.WriteAllBytes(Path.Combine(_scratch, "scrfd_10g_bnkps.onnx"), [0x01]);

        var ex = Assert.Throws<AuraFaceModelException>(
            () => new AuraFaceComparisonProvider(new AuraFaceOptions { ModelDirectory = _scratch }));

        Assert.Contains("glintr100.onnx", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void A_present_but_unloadable_file_is_distinguished_from_a_missing_one()
    {
        // The single most confusing failure to hit without this distinction: the file is right there, and the
        // error says it is missing.
        Directory.CreateDirectory(_scratch);
        File.WriteAllText(Path.Combine(_scratch, "scrfd_10g_bnkps.onnx"), "this is not an onnx model");
        File.WriteAllText(Path.Combine(_scratch, "glintr100.onnx"), "nor is this");

        var ex = Assert.Throws<AuraFaceModelException>(
            () => new AuraFaceComparisonProvider(new AuraFaceOptions { ModelDirectory = _scratch }));

        Assert.Contains("could not be loaded", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("was not found", ex.Message, StringComparison.OrdinalIgnoreCase);
        Assert.NotNull(ex.InnerException);
    }

    [Fact]
    public void Null_options_are_a_programmer_error_not_a_model_problem()
    {
        Assert.Throws<ArgumentNullException>(() => new AuraFaceComparisonProvider(null!));
    }

    [Fact]
    public void Validation_does_not_demand_the_five_models_this_library_never_loads()
    {
        // AuraFace ships seven files; we use two. A consumer who downloaded exactly what the docs told them
        // to download must not be told something is missing.
        Directory.CreateDirectory(_scratch);
        File.WriteAllText(Path.Combine(_scratch, "scrfd_10g_bnkps.onnx"), "not a model");
        File.WriteAllText(Path.Combine(_scratch, "glintr100.onnx"), "not a model");

        var ex = Assert.Throws<AuraFaceModelException>(
            () => new AuraFaceComparisonProvider(new AuraFaceOptions { ModelDirectory = _scratch }));

        // It complains about loading, not about 1k3d68 / 2d106det / genderage being absent.
        foreach (var unused in new[] { "1k3d68", "2d106det", "genderage" })
        {
            Assert.DoesNotContain(unused, ex.Message, StringComparison.OrdinalIgnoreCase);
        }
    }
}
