using Amazon.Rekognition.Model;
using Amazon.Runtime;

namespace Demarco.FaceRecognize.Rekognition;

/// <summary>
/// Translates the service's vocabulary into the contract's.
/// </summary>
/// <remarks>
/// <para>
/// This is the product of this feature. There is no recognition algorithm here to get subtly wrong — the risk
/// is that our reading of the API documentation is wrong, and every test in this repository confirms that
/// reading back to us rather than checking it.
/// </para>
/// <para>
/// Every branch corresponds to a row of the mapping table in the feature's <c>data-model.md</c>.
/// </para>
/// </remarks>
internal static class RekognitionErrorMapper
{
    private const string ProviderName = "rekognition";

    /// <summary>Maps a service exception onto a contract result.</summary>
    public static FaceComparisonResult Map(Exception exception) => exception switch
    {
        // The service raises this for "no face in source OR target" and does not say which. A single call
        // cannot determine it, so this code is WRONG whenever the second image is the one at fault — hence
        // the message, which must not repeat the guess. See the divergence table.
        InvalidParameterException => Failure(
            FaceComparisonFailureReason.NoFaceDetectedInFirstImage,
            "No face was detected. The service did not report which image was at fault, so this may refer to " +
            "either the first or the second image."),

        InvalidImageFormatException => Failure(
            FaceComparisonFailureReason.InvalidImage,
            "The image format is not supported. Amazon Rekognition accepts PNG and JPEG only."),

        ImageTooLargeException => Failure(
            FaceComparisonFailureReason.InvalidImage,
            "The image is too large. Amazon Rekognition accepts at most 5 MB per image."),

        // Misconfiguration, but it arrives mid-comparison: credentials cannot be checked without a billed
        // call, so there is no startup to fail at. Reported as a result rather than thrown, because throwing
        // here would break the contract's promise that a comparison answers rather than explodes.
        AccessDeniedException => Failure(
            FaceComparisonFailureReason.ProviderFailure,
            "Access denied by Amazon Rekognition. The credentials in use are missing the " +
            "'rekognition:CompareFaces' permission."),

        ThrottlingException => Failure(
            FaceComparisonFailureReason.ProviderFailure,
            "Amazon Rekognition throttled the request. This is transient; retrying is reasonable."),

        ProvisionedThroughputExceededException => Failure(
            FaceComparisonFailureReason.ProviderFailure,
            "The Amazon Rekognition throughput quota was exceeded. This is transient; retrying is reasonable."),

        InternalServerErrorException => Failure(
            FaceComparisonFailureReason.ProviderFailure,
            "Amazon Rekognition reported a service error. This is transient; retrying is reasonable."),

        AmazonServiceException serviceException => Failure(
            FaceComparisonFailureReason.ProviderFailure,
            DescribeServiceFailure(serviceException)),

        AmazonClientException => Failure(
            FaceComparisonFailureReason.ProviderFailure,
            "Could not reach Amazon Rekognition. Check the region, network access, and that credentials are " +
            "resolvable — the AWS SDK looks in environment variables, the shared profile, and the instance role."),

        _ => Failure(
            FaceComparisonFailureReason.ProviderFailure,
            "Amazon Rekognition could not complete the comparison."),
    };

    /// <summary>The image exceeded the local size cap, so no call was made.</summary>
    public static FaceComparisonResult TooLarge(long maxBytes) => Failure(
        FaceComparisonFailureReason.InvalidImage,
        $"The image is too large. The limit is {maxBytes / 1024 / 1024} MB. " +
        "It was rejected without calling Amazon Rekognition, so no request was billed.");

    /// <summary>The service answered with no matches at all, which at a threshold of zero it should not.</summary>
    public static FaceComparisonResult NoMatchesReturned() => Failure(
        FaceComparisonFailureReason.ProviderFailure,
        "Amazon Rekognition returned no face matches at a similarity threshold of 0, which should not happen. " +
        "This is not a similarity of zero — no measurement was received.");

    private static string DescribeServiceFailure(AmazonServiceException exception)
    {
        // Credential resolution failures surface as a plain AmazonServiceException rather than a typed one.
        // The message must never carry the exception's own text: that is where an ARN or a key id leaks.
        var looksLikeCredentials =
            exception.Message.Contains("credential", StringComparison.OrdinalIgnoreCase) ||
            exception.Message.Contains("security token", StringComparison.OrdinalIgnoreCase);

        return looksLikeCredentials
            ? "Amazon Rekognition credentials could not be resolved. The AWS SDK looks in environment " +
              "variables, the shared credentials profile, and the instance or container role."
            : "Amazon Rekognition rejected the request. Check the configured region — the service is not " +
              "available in every region.";
    }

    private static FaceComparisonResult Failure(FaceComparisonFailureReason reason, string message) =>
        FaceComparisonResult.Failure(reason, message, ProviderName);
}
