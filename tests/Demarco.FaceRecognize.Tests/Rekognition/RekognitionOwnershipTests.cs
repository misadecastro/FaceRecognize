using Demarco.FaceRecognize.Rekognition;
using Demarco.FaceRecognize.Tests.Doubles;

namespace Demarco.FaceRecognize.Tests.Rekognition;

/// <summary>
/// Who owns the SDK client. Disposing one the consumer still uses would be a bug we caused.
/// </summary>
public class RekognitionOwnershipTests
{
    [Fact]
    public async Task A_client_we_were_given_is_not_disposed_by_us()
    {
        // The consumer configured this client — custom retry, a VPC endpoint, an assumed role — and may hold
        // it for other work. It is theirs.
        var fake = FakeAmazonRekognition.Returning(RekognitionResponses.SingleMatch(50f));

        using (var provider = new RekognitionComparisonProvider(fake, new RekognitionOptions { Region = "us-east-1" }))
        {
            await provider.CompareAsync(new MemoryStream([1]), new MemoryStream([2]));
        }

        // Still usable after the provider is gone: the proof it was not disposed.
        using var second = new RekognitionComparisonProvider(fake, new RekognitionOptions { Region = "us-east-1" });
        var result = await second.CompareAsync(new MemoryStream([1]), new MemoryStream([2]));

        Assert.True(result.IsSuccess);

        fake.Dispose();
    }

    [Fact]
    public void Disposing_twice_is_safe()
    {
        var fake = FakeAmazonRekognition.Returning(RekognitionResponses.SingleMatch(50f));
        var provider = new RekognitionComparisonProvider(fake, new RekognitionOptions { Region = "us-east-1" });

        provider.Dispose();
        provider.Dispose();

        fake.Dispose();
    }

    [Fact]
    public void An_empty_region_is_rejected()
    {
        // The only thing checkable without a billed call. Credentials, permissions, and region availability
        // all need one — which is why this provider cannot validate at startup the way AuraFace does.
        var ex = Assert.ThrowsAny<ArgumentException>(
            () => new RekognitionComparisonProvider(new RekognitionOptions { Region = "" }));

        Assert.Contains("Region", ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Null_options_are_a_programmer_error()
    {
        using var fake = FakeAmazonRekognition.Returning(RekognitionResponses.SingleMatch(50f));

        Assert.Throws<ArgumentNullException>(() => new RekognitionComparisonProvider(null!));
        Assert.Throws<ArgumentNullException>(() => new RekognitionComparisonProvider(fake, null!));
    }

    [Fact]
    public void A_null_client_is_a_programmer_error()
    {
        Assert.Throws<ArgumentNullException>(
            () => new RekognitionComparisonProvider(null!, new RekognitionOptions { Region = "us-east-1" }));
    }
}
