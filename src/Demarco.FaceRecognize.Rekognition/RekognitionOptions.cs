namespace Demarco.FaceRecognize.Rekognition;

/// <summary>Where and how to reach Amazon Rekognition.</summary>
public sealed class RekognitionOptions
{
    /// <summary>
    /// The AWS region, for example <c>us-east-1</c>. Required.
    /// </summary>
    /// <remarks>Rekognition is not available in every region.</remarks>
    public string Region { get; set; } = string.Empty;

    /// <summary>
    /// The largest image accepted, in bytes. Defaults to the service's 5 MB cap for inline image bytes.
    /// </summary>
    /// <remarks>
    /// Oversized images are rejected locally, before a billed call is made. Raising this above 5 MB only moves
    /// the rejection to AWS and costs you a round trip to get there.
    /// </remarks>
    public long MaxImageBytes { get; set; } = 5 * 1024 * 1024;
}
