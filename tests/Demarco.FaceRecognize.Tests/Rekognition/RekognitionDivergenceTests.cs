using Amazon.Rekognition.Model;
using Demarco.FaceRecognize.Rekognition;
using Demarco.FaceRecognize.Tests.Doubles;

namespace Demarco.FaceRecognize.Tests.Rekognition;

/// <summary>
/// The places this provider knowingly disagrees with AuraFace, pinned in place.
/// </summary>
/// <remarks>
/// <para>
/// <strong>These tests assert behaviour that is, by the library's own contract, wrong.</strong> That is
/// deliberate. Each divergence was a decision (spec Q1, FR-005b, FR-006a), and a test that pins a decision
/// turns a future change to it into a deliberate act rather than an accident.
/// </para>
/// <para>
/// If one of these fails, do not "fix" the provider until you have read the Provider Divergence section of
/// the spec. Someone may have closed a gap on purpose — or reopened one by mistake.
/// </para>
/// </remarks>
public class RekognitionDivergenceTests
{
    private static Stream Image() => new MemoryStream(new byte[64]);

    private static async Task<FaceComparisonResult> ResultFor(FakeAmazonRekognition fake)
    {
        using var provider = new RekognitionComparisonProvider(
            fake, new RekognitionOptions { Region = "us-east-1" });

        return await provider.CompareAsync(Image(), Image());
    }

    [Fact]
    public async Task Divergence_1_several_faces_succeed_here_and_fail_in_AuraFace()
    {
        // AuraFace returns MultipleFacesDetected and refuses to choose, because choosing invents an intent
        // the caller never expressed. Rekognition compares the largest face in the source against every face
        // in the target, and this provider reports the best match.
        //
        // Same two images, opposite outcomes. This is the divergence most likely to bite a consumer: a crowd
        // photograph is silently compared as though it were a portrait.
        using var fake = FakeAmazonRekognition.Returning(
            RekognitionResponses.MultipleMatches(20f, 75f, 40f));

        var result = await ResultFor(fake);

        Assert.True(result.IsSuccess);
        Assert.NotEqual(FaceComparisonFailureReason.MultipleFacesDetected, result.FailureReason);
        Assert.Equal(75f, result.SimilarityPercentage!.Value, 3);
    }

    [Fact]
    public async Task Divergence_2_a_missing_face_is_always_blamed_on_the_first_image()
    {
        // The service raises one error for "no face in source OR target" and does not say which. A single
        // call cannot determine it, so this code is wrong whenever the second image is the one at fault.
        //
        // The cheap fix, declined for v1: call face-detection on the first image only when the comparison
        // has already failed. The happy path stays one call; at a 5% no-face rate the average cost rises
        // ~5%, not 100%.
        using var fake = FakeAmazonRekognition.Throwing(
            new InvalidParameterException("Request has invalid parameters"));

        var result = await ResultFor(fake);

        Assert.Equal(FaceComparisonFailureReason.NoFaceDetectedInFirstImage, result.FailureReason);
    }

    [Fact]
    public async Task Divergence_2_the_message_admits_what_the_code_cannot_say()
    {
        // FR-006b. The code is a guess; the message must not be. A consumer must not build "retake your
        // first photograph" on this code for this provider — and the only thing standing between them and
        // that mistake is this sentence.
        using var fake = FakeAmazonRekognition.Throwing(
            new InvalidParameterException("Request has invalid parameters"));

        var result = await ResultFor(fake);

        Assert.Contains("which image", result.FailureMessage!, StringComparison.OrdinalIgnoreCase);
    }
}
