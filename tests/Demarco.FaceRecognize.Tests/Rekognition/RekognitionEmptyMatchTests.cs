using Demarco.FaceRecognize.Rekognition;
using Demarco.FaceRecognize.Tests.Doubles;

namespace Demarco.FaceRecognize.Tests.Rekognition;

/// <summary>
/// What happens when the service returns no matches at all, at a threshold of zero.
/// </summary>
public class RekognitionEmptyMatchTests
{
    [Fact]
    public async Task An_empty_match_list_is_a_provider_failure_and_not_zero_percent()
    {
        // At SimilarityThreshold = 0 every detected face carries some score, so an empty list means the
        // service did something we did not model. Reporting 0% would invent a measurement we never received —
        // the same reasoning that makes a failure result carry null rather than 0 in the core contract.
        //
        // 0% and "we got no answer" are different facts, and a caller calibrating a threshold needs them to
        // stay different.
        using var fake = FakeAmazonRekognition.Returning(RekognitionResponses.NoMatches());
        using var provider = new RekognitionComparisonProvider(
            fake, new RekognitionOptions { Region = "us-east-1" });

        var result = await provider.CompareAsync(new MemoryStream([1]), new MemoryStream([2]));

        Assert.False(result.IsSuccess);
        Assert.Equal(FaceComparisonFailureReason.ProviderFailure, result.FailureReason);
        Assert.Null(result.SimilarityPercentage);
    }

    [Fact]
    public async Task A_genuine_zero_similarity_match_is_a_success_at_zero()
    {
        // The other side of the same coin: the service *did* answer, and the answer was zero. That is a
        // successful analysis reporting "not alike", exactly as AuraFace's clamp boundary does.
        using var fake = FakeAmazonRekognition.Returning(RekognitionResponses.SingleMatch(0f));
        using var provider = new RekognitionComparisonProvider(
            fake, new RekognitionOptions { Region = "us-east-1" });

        var result = await provider.CompareAsync(new MemoryStream([1]), new MemoryStream([2]));

        Assert.True(result.IsSuccess);
        Assert.Equal(0d, result.SimilarityPercentage!.Value);
    }
}
