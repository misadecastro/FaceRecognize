using Demarco.FaceRecognize.Rekognition;
using Demarco.FaceRecognize.Tests.Doubles;

namespace Demarco.FaceRecognize.Tests.Rekognition;

/// <summary>
/// The local size cap. Rejecting before the call is free, faster, and possibly saves a billed request.
/// </summary>
public class RekognitionSizeLimitTests
{
    private static Stream Image(long bytes) => new MemoryStream(new byte[bytes]);

    [Fact]
    public async Task An_oversized_first_image_is_rejected_without_calling_the_service()
    {
        // The CallCount assertion is the point. Sending 40 MB to be told "too large" wastes a round trip and
        // possibly a billed call, for an answer we could give instantly.
        using var fake = FakeAmazonRekognition.ThatMustNotBeCalled();
        using var provider = new RekognitionComparisonProvider(
            fake, new RekognitionOptions { Region = "us-east-1", MaxImageBytes = 1024 });

        var result = await provider.CompareAsync(Image(2048), Image(10));

        Assert.False(result.IsSuccess);
        Assert.Equal(FaceComparisonFailureReason.InvalidImage, result.FailureReason);
        Assert.Equal(0, fake.CallCount);
    }

    [Fact]
    public async Task An_oversized_second_image_is_rejected_without_calling_the_service()
    {
        using var fake = FakeAmazonRekognition.ThatMustNotBeCalled();
        using var provider = new RekognitionComparisonProvider(
            fake, new RekognitionOptions { Region = "us-east-1", MaxImageBytes = 1024 });

        var result = await provider.CompareAsync(Image(10), Image(2048));

        Assert.False(result.IsSuccess);
        Assert.Equal(FaceComparisonFailureReason.InvalidImage, result.FailureReason);
        Assert.Equal(0, fake.CallCount);
    }

    [Fact]
    public async Task The_failure_message_names_the_size_limit_rather_than_blaming_the_format()
    {
        // "Invalid image" is the only code available — the contract has no "too large", and adding one would
        // be a core change. So the message has to carry the real reason, or the caller goes hunting a format
        // problem that does not exist.
        using var fake = FakeAmazonRekognition.ThatMustNotBeCalled();
        using var provider = new RekognitionComparisonProvider(
            fake, new RekognitionOptions { Region = "us-east-1", MaxImageBytes = 1024 });

        var result = await provider.CompareAsync(Image(2048), Image(10));

        Assert.Contains("large", result.FailureMessage!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task An_image_exactly_at_the_limit_is_accepted()
    {
        using var fake = FakeAmazonRekognition.Returning(RekognitionResponses.SingleMatch(70f));
        using var provider = new RekognitionComparisonProvider(
            fake, new RekognitionOptions { Region = "us-east-1", MaxImageBytes = 1024 });

        var result = await provider.CompareAsync(Image(1024), Image(1024));

        Assert.True(result.IsSuccess);
        Assert.Equal(1, fake.CallCount);
    }

    [Fact]
    public void The_default_limit_is_the_services_five_megabyte_cap()
    {
        Assert.Equal(5 * 1024 * 1024, new RekognitionOptions().MaxImageBytes);
    }
}
