using Amazon.Rekognition;
using Demarco.FaceRecognize.Rekognition;
using Demarco.FaceRecognize.Tests.Doubles;

namespace Demarco.FaceRecognize.Tests.Rekognition;

/// <summary>
/// The shape of the request we send. Small file, and the most consequential one in the feature.
/// </summary>
public class RekognitionRequestTests
{
    private static Stream Image(int bytes = 64) => new MemoryStream(new byte[bytes]);

    private static RekognitionOptions Options() => new() { Region = "us-east-1" };

    [Fact]
    public async Task The_similarity_threshold_is_zero()
    {
        // THE test of this feature. The service defaults to 80, which means only matches at 80% or better
        // appear in FaceMatches — everything else lands in UnmatchedFaces. Leave the default and a genuine
        // 45% similarity comes back as an EMPTY match list, and this provider would report "no match" for a
        // real, low, correct score. The contract promises a percentage; a percentage filtered to only the
        // high ones is not one.
        //
        // This looks like a tuning knob. It is not. Someone will one day "helpfully" raise it to the
        // recommended default, and no test that only checks high-similarity pairs would catch it. This one
        // would.
        using var fake = FakeAmazonRekognition.Returning(RekognitionResponses.SingleMatch(90f));
        using var provider = new RekognitionComparisonProvider(fake, Options());

        await provider.CompareAsync(Image(), Image());

        Assert.Equal(0f, fake.LastRequest!.SimilarityThreshold);
    }

    [Fact]
    public async Task Quality_filtering_is_off()
    {
        // Filtering by quality would make the provider silently skip faces the caller can plainly see.
        // Deciding what is too blurry is the caller's judgement, not ours.
        using var fake = FakeAmazonRekognition.Returning(RekognitionResponses.SingleMatch(90f));
        using var provider = new RekognitionComparisonProvider(fake, Options());

        await provider.CompareAsync(Image(), Image());

        Assert.Equal(QualityFilter.NONE, fake.LastRequest!.QualityFilter);
    }

    [Fact]
    public async Task Both_images_are_sent_as_bytes()
    {
        using var fake = FakeAmazonRekognition.Returning(RekognitionResponses.SingleMatch(90f));
        using var provider = new RekognitionComparisonProvider(fake, Options());

        await provider.CompareAsync(Image(11), Image(22));

        // Lengths captured by the fake during the call: the provider disposes its buffers on the way out,
        // which is correct — they must not leak.
        Assert.Equal(11, fake.LastSourceLength);
        Assert.Equal(22, fake.LastTargetLength);
    }

    [Fact]
    public async Task The_first_image_is_the_source_and_the_second_is_the_target()
    {
        // Swap these and every asymmetric behaviour inverts: which image the service picks the largest face
        // from, and which one our no-face code names. Nothing would throw.
        var first = new MemoryStream([1, 1, 1]);
        var second = new MemoryStream([2, 2, 2, 2]);

        using var fake = FakeAmazonRekognition.Returning(RekognitionResponses.SingleMatch(90f));
        using var provider = new RekognitionComparisonProvider(fake, Options());

        await provider.CompareAsync(first, second);

        Assert.Equal(3, fake.LastSourceLength);
        Assert.Equal(4, fake.LastTargetLength);
    }

    [Fact]
    public async Task A_cancelled_token_prevents_the_call()
    {
        using var fake = FakeAmazonRekognition.Returning(RekognitionResponses.SingleMatch(90f));
        using var provider = new RekognitionComparisonProvider(fake, Options());
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => provider.CompareAsync(Image(), Image(), cts.Token));

        Assert.Equal(0, fake.CallCount);
    }
}
