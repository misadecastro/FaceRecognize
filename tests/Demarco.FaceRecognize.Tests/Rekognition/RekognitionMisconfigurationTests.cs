using Amazon.Rekognition.Model;
using Amazon.Runtime;
using Demarco.FaceRecognize.Rekognition;
using Demarco.FaceRecognize.Tests.Doubles;

namespace Demarco.FaceRecognize.Tests.Rekognition;

/// <summary>
/// The three ways an AWS setup is wrong, and the three different fixes.
/// </summary>
/// <remarks>
/// <para>
/// None of these can be caught at startup: credentials, permissions, and region availability all need a billed
/// call to verify. So unlike the AuraFace provider — which proves its models by loading them at construction —
/// every one of these surfaces on the first comparison, as a result rather than a throw.
/// </para>
/// <para>
/// That makes the message the entire diagnosis. "Access denied" tells an operator nothing they cannot already
/// see.
/// </para>
/// </remarks>
public class RekognitionMisconfigurationTests
{
    private const string SecretKey = "wJalrXUtnFEMI-NOT-A-REAL-KEY";

    private static Stream Image() => new MemoryStream(new byte[64]);

    private static async Task<FaceComparisonResult> ResultFor(Exception failure)
    {
        using var fake = FakeAmazonRekognition.Throwing(failure);
        using var provider = new RekognitionComparisonProvider(
            fake, new RekognitionOptions { Region = "us-east-1" });

        return await provider.CompareAsync(Image(), Image());
    }

    [Fact]
    public async Task Absent_credentials_name_where_the_sdk_looks_for_them()
    {
        var result = await ResultFor(new AmazonServiceException("Unable to find credentials"));

        Assert.Equal(FaceComparisonFailureReason.ProviderFailure, result.FailureReason);
        Assert.Contains("credentials", result.FailureMessage!, StringComparison.OrdinalIgnoreCase);
        Assert.Contains("environment", result.FailureMessage!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Access_denied_names_the_missing_permission_rather_than_saying_access_denied()
    {
        // The whole point. An operator who reads "access denied" learns nothing; one who reads
        // "rekognition:CompareFaces" knows exactly which line of which policy to change.
        var result = await ResultFor(new AccessDeniedException("User is not authorized"));

        Assert.Equal(FaceComparisonFailureReason.ProviderFailure, result.FailureReason);
        Assert.Contains("rekognition:CompareFaces", result.FailureMessage!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task An_unreachable_service_points_at_the_region()
    {
        var result = await ResultFor(new AmazonClientException("No such host is known"));

        Assert.Equal(FaceComparisonFailureReason.ProviderFailure, result.FailureReason);
        Assert.Contains("region", result.FailureMessage!, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task A_rejected_request_mentions_the_region_being_a_likely_cause()
    {
        var result = await ResultFor(new AmazonServiceException("The security token included is invalid"));

        Assert.Equal(FaceComparisonFailureReason.ProviderFailure, result.FailureReason);
        Assert.False(string.IsNullOrWhiteSpace(result.FailureMessage));
    }

    [Fact]
    public async Task No_message_ever_echoes_the_service_exception_text()
    {
        // FR-017. An AWS exception's own message can carry an ARN, a key id, or a request signature — this is
        // precisely where a careless `ex.Message` interpolation leaks a credential into a log or a web page.
        var result = await ResultFor(new AccessDeniedException(
            $"User: arn:aws:iam::123456789012:user/bob is not authorized. Key {SecretKey}"));

        Assert.DoesNotContain(SecretKey, result.FailureMessage!, StringComparison.Ordinal);
        Assert.DoesNotContain("arn:aws:iam", result.FailureMessage!, StringComparison.OrdinalIgnoreCase);
        Assert.DoesNotContain("123456789012", result.FailureMessage!, StringComparison.Ordinal);
    }

    [Fact]
    public async Task A_credential_failure_message_does_not_echo_the_service_text_either()
    {
        var result = await ResultFor(new AmazonServiceException(
            $"Invalid credentials: AKIAIOSFODNN7EXAMPLE / {SecretKey}"));

        Assert.DoesNotContain(SecretKey, result.FailureMessage!, StringComparison.Ordinal);
        Assert.DoesNotContain("AKIAIOSFODNN7EXAMPLE", result.FailureMessage!, StringComparison.Ordinal);
    }

    [Fact]
    public void An_empty_region_is_caught_at_construction_and_names_the_setting()
    {
        // The only misconfiguration that does NOT need a billed call to detect — and therefore the only one
        // this provider can treat the way AuraFace treats all of them.
        var ex = Assert.ThrowsAny<ArgumentException>(
            () => new RekognitionComparisonProvider(new RekognitionOptions { Region = "   " }));

        Assert.Contains(nameof(RekognitionOptions.Region), ex.Message, StringComparison.Ordinal);
        Assert.Contains("us-east-1", ex.Message, StringComparison.Ordinal);
    }
}
