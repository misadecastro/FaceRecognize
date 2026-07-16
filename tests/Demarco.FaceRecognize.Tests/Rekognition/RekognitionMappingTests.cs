using Amazon.Rekognition.Model;
using Amazon.Runtime;
using Demarco.FaceRecognize.Rekognition;
using Demarco.FaceRecognize.Tests.Doubles;

namespace Demarco.FaceRecognize.Tests.Rekognition;

/// <summary>
/// Every row of the mapping table in data-model.md. This mapping is the entire product of the feature.
/// </summary>
public class RekognitionMappingTests
{
    private static Stream Image() => new MemoryStream(new byte[64]);

    private static RekognitionOptions Options() => new() { Region = "us-east-1" };

    private static async Task<FaceComparisonResult> ResultFor(FakeAmazonRekognition fake)
    {
        using var provider = new RekognitionComparisonProvider(fake, Options());
        return await provider.CompareAsync(Image(), Image());
    }

    [Theory]
    [InlineData(0f)]
    [InlineData(45.5f)]
    [InlineData(99.9f)]
    [InlineData(100f)]
    public async Task A_match_becomes_a_success_at_the_same_percentage(float similarity)
    {
        // The service already reports 0-100, so there is no rescaling here — unlike AuraFace's cosine. A
        // 45.5 must arrive as 45.5.
        using var fake = FakeAmazonRekognition.Returning(RekognitionResponses.SingleMatch(similarity));

        var result = await ResultFor(fake);

        Assert.True(result.IsSuccess);
        Assert.Equal(similarity, result.SimilarityPercentage!.Value, 3);
    }

    [Fact]
    public async Task Several_matches_yield_the_highest()
    {
        // FR-005a. Passed deliberately out of order: the service documents descending order, and taking
        // [0] would pass this only by luck.
        using var fake = FakeAmazonRekognition.Returning(
            RekognitionResponses.MultipleMatches(31.2f, 88.7f, 12.0f, 55.5f));

        var result = await ResultFor(fake);

        Assert.True(result.IsSuccess);
        Assert.Equal(88.7f, result.SimilarityPercentage!.Value, 3);
    }

    [Fact]
    public async Task A_low_similarity_is_a_success_and_not_a_failure()
    {
        // "Not the same person" is an answer, not an error. This is the boundary AuraFace's clamp test
        // guards, arriving here from the other direction.
        using var fake = FakeAmazonRekognition.Returning(RekognitionResponses.SingleMatch(0.4f));

        var result = await ResultFor(fake);

        Assert.True(result.IsSuccess);
        Assert.Equal(0.4f, result.SimilarityPercentage!.Value, 3);
    }

    [Fact]
    public async Task No_face_becomes_a_no_face_result()
    {
        using var fake = FakeAmazonRekognition.Throwing(
            new InvalidParameterException("Request has invalid parameters"));

        var result = await ResultFor(fake);

        Assert.False(result.IsSuccess);
        Assert.Equal(FaceComparisonFailureReason.NoFaceDetectedInFirstImage, result.FailureReason);
        Assert.Null(result.SimilarityPercentage);
    }

    [Fact]
    public async Task An_unsupported_format_becomes_invalid_image()
    {
        using var fake = FakeAmazonRekognition.Throwing(
            new InvalidImageFormatException("Invalid image format"));

        var result = await ResultFor(fake);

        Assert.False(result.IsSuccess);
        Assert.Equal(FaceComparisonFailureReason.InvalidImage, result.FailureReason);
    }

    [Fact]
    public async Task An_oversized_image_rejected_by_the_service_becomes_invalid_image()
    {
        using var fake = FakeAmazonRekognition.Throwing(new ImageTooLargeException("Image too large"));

        var result = await ResultFor(fake);

        Assert.False(result.IsSuccess);
        Assert.Equal(FaceComparisonFailureReason.InvalidImage, result.FailureReason);
    }

    public static TheoryData<Exception> TransientFailures()
    {
        var data = new TheoryData<Exception>();

        data.Add(new ThrottlingException("Slow down"));
        data.Add(new ProvisionedThroughputExceededException("Too many requests"));
        data.Add(new InternalServerErrorException("Service issue"));

        return data;
    }

    [Theory]
    [MemberData(nameof(TransientFailures))]
    public async Task Transient_service_failures_become_provider_failures(Exception exception)
    {
        // Results, never exceptions. A throttle is the backend's problem, not the caller's bug.
        using var fake = FakeAmazonRekognition.Throwing(exception);

        var result = await ResultFor(fake);

        Assert.False(result.IsSuccess);
        Assert.Equal(FaceComparisonFailureReason.ProviderFailure, result.FailureReason);
        Assert.Null(result.SimilarityPercentage);
    }

    [Fact]
    public async Task Access_denied_becomes_a_provider_failure_and_not_an_exception()
    {
        // Misconfiguration, but it arrives mid-comparison — credentials cannot be checked without a billed
        // call. Throwing here would break Principle II's promise that expected outcomes are results.
        using var fake = FakeAmazonRekognition.Throwing(new AccessDeniedException("Not authorized"));

        var result = await ResultFor(fake);

        Assert.False(result.IsSuccess);
        Assert.Equal(FaceComparisonFailureReason.ProviderFailure, result.FailureReason);
    }

    [Fact]
    public async Task A_credential_failure_becomes_a_provider_failure()
    {
        using var fake = FakeAmazonRekognition.Throwing(
            new AmazonServiceException("Unable to find credentials"));

        var result = await ResultFor(fake);

        Assert.False(result.IsSuccess);
        Assert.Equal(FaceComparisonFailureReason.ProviderFailure, result.FailureReason);
    }

    [Fact]
    public async Task Every_result_names_the_provider()
    {
        using var fake = FakeAmazonRekognition.Returning(RekognitionResponses.SingleMatch(50f));

        var result = await ResultFor(fake);

        Assert.Equal("rekognition", result.ProviderName);
    }

    [Fact]
    public async Task The_provider_does_not_stamp_the_duration()
    {
        using var fake = FakeAmazonRekognition.Returning(RekognitionResponses.SingleMatch(50f));

        var result = await ResultFor(fake);

        Assert.Equal(TimeSpan.Zero, result.Duration);
    }

    [Fact]
    public async Task Null_images_are_a_programmer_error()
    {
        using var fake = FakeAmazonRekognition.ThatMustNotBeCalled();
        using var provider = new RekognitionComparisonProvider(fake, Options());

        await Assert.ThrowsAsync<ArgumentNullException>(() => provider.CompareAsync(null!, Image()));
        await Assert.ThrowsAsync<ArgumentNullException>(() => provider.CompareAsync(Image(), null!));
    }
}
