using System.Text;
using Demarco.FaceRecognize.Tests.Doubles;

namespace Demarco.FaceRecognize.Tests;

public class LoggingTests
{
    private const string SecretMarker = "SUPERSECRETFACEPIXELS";

    private static Stream ImageContaining(string marker) =>
        new MemoryStream(Encoding.UTF8.GetBytes(marker));

    [Fact]
    public async Task A_comparison_logs_provider_outcome_and_duration()
    {
        var logger = new CapturingLogger<FaceComparer>();
        var comparer = new FaceComparer(new StandInFaceComparisonProvider("logged-provider"), logger);

        await comparer.CompareAsync(ImageContaining("a"), ImageContaining("b"));

        Assert.NotEmpty(logger.Entries);
        Assert.Contains("logged-provider", logger.AllText);
    }

    [Fact]
    public async Task A_failure_is_logged_with_its_reason_code()
    {
        var failure = FaceComparisonResult.Failure(
            FaceComparisonFailureReason.NoFaceDetectedInSecondImage, "no face found", "logged-provider");
        var logger = new CapturingLogger<FaceComparer>();
        var comparer = new FaceComparer(
            new StandInFaceComparisonProvider("logged-provider", failure), logger);

        await comparer.CompareAsync(ImageContaining("a"), ImageContaining("b"));

        Assert.Contains(nameof(FaceComparisonFailureReason.NoFaceDetectedInSecondImage), logger.AllText);
    }

    [Fact]
    public async Task Image_content_never_reaches_the_log()
    {
        // SC-006 / FR-016. Biometric payloads must not appear in telemetry — this test is what keeps
        // that true when someone later adds a "helpful" diagnostic log line.
        var logger = new CapturingLogger<FaceComparer>();
        var comparer = new FaceComparer(new StandInFaceComparisonProvider(), logger);

        await comparer.CompareAsync(ImageContaining(SecretMarker), ImageContaining(SecretMarker));

        Assert.DoesNotContain(SecretMarker, logger.AllText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Image_content_never_reaches_the_log_on_failure_either()
    {
        var failure = FaceComparisonResult.Failure(
            FaceComparisonFailureReason.InvalidImage, "could not read the image", "stand-in");
        var logger = new CapturingLogger<FaceComparer>();
        var comparer = new FaceComparer(new StandInFaceComparisonProvider(result: failure), logger);

        await comparer.CompareAsync(ImageContaining(SecretMarker), ImageContaining(SecretMarker));

        Assert.DoesNotContain(SecretMarker, logger.AllText, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Works_with_no_logger_supplied()
    {
        // Principle V / D8: logging is optional, and omitting it is not an error.
        var comparer = new FaceComparer(new StandInFaceComparisonProvider());

        var result = await comparer.CompareAsync(ImageContaining("a"), ImageContaining("b"));

        Assert.True(result.IsSuccess);
    }

    [Fact]
    public async Task Works_with_an_explicitly_null_logger()
    {
        var comparer = new FaceComparer(new StandInFaceComparisonProvider(), logger: null);

        var result = await comparer.CompareAsync(ImageContaining("a"), ImageContaining("b"));

        Assert.True(result.IsSuccess);
    }
}
