namespace Demarco.FaceRecognize;

/// <summary>
/// The outcome of a face comparison: whether the analysis succeeded and, if so, how similar the faces are.
/// </summary>
/// <remarks>
/// <para>
/// Immutable, and constructible only through <see cref="Success"/> and <see cref="Failure"/> so that its
/// invariants cannot be violated — including by a third-party provider.
/// </para>
/// <para>
/// There is deliberately no <c>IsMatch</c>. This type reports a percentage; deciding what counts as a
/// match is the caller's, because the right threshold depends on the caller's risk tolerance.
/// </para>
/// </remarks>
public sealed class FaceComparisonResult
{
    private FaceComparisonResult(
        bool isSuccess,
        double? similarityPercentage,
        FaceComparisonFailureReason? failureReason,
        string? failureMessage,
        string providerName,
        TimeSpan duration)
    {
        IsSuccess = isSuccess;
        SimilarityPercentage = similarityPercentage;
        FailureReason = failureReason;
        FailureMessage = failureMessage;
        ProviderName = providerName;
        Duration = duration;
    }

    /// <summary>Gets a value indicating whether the analysis completed and produced a similarity percentage.</summary>
    public bool IsSuccess { get; }

    /// <summary>
    /// Gets the similarity between the detected faces, from 0 to 100.
    /// </summary>
    /// <value>
    /// The percentage when <see cref="IsSuccess"/>; otherwise <see langword="null"/> — never <c>0</c>.
    /// A zero would be indistinguishable from a genuine zero-similarity answer, which is why this is
    /// nullable rather than a plain <see cref="double"/>.
    /// </value>
    public double? SimilarityPercentage { get; }

    /// <summary>Gets the reason the analysis could not produce a similarity. <see langword="null"/> when <see cref="IsSuccess"/>.</summary>
    public FaceComparisonFailureReason? FailureReason { get; }

    /// <summary>Gets a human-readable description of the failure. <see langword="null"/> when <see cref="IsSuccess"/>.</summary>
    public string? FailureMessage { get; }

    /// <summary>Gets the name of the provider that produced this result.</summary>
    public string ProviderName { get; }

    /// <summary>
    /// Gets how long the comparison took.
    /// </summary>
    /// <value>
    /// Measured and stamped by the core, not by the provider. A result straight from a provider carries
    /// <see cref="TimeSpan.Zero"/>.
    /// </value>
    public TimeSpan Duration { get; }

    /// <summary>
    /// Creates a successful result.
    /// </summary>
    /// <param name="similarityPercentage">How similar the faces are, from 0 to 100.</param>
    /// <param name="providerName">The provider producing this result.</param>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="similarityPercentage"/> is outside 0–100, or is not a number.</exception>
    /// <exception cref="ArgumentException"><paramref name="providerName"/> is empty or whitespace.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="providerName"/> is <see langword="null"/>.</exception>
    public static FaceComparisonResult Success(double similarityPercentage, string providerName)
    {
        // NaN would slip past a naive range check, so it is rejected explicitly.
        if (double.IsNaN(similarityPercentage) || similarityPercentage is < 0d or > 100d)
        {
            throw new ArgumentOutOfRangeException(
                nameof(similarityPercentage),
                similarityPercentage,
                "Similarity must be a number between 0 and 100.");
        }

        ValidateProviderName(providerName);

        return new FaceComparisonResult(
            isSuccess: true,
            similarityPercentage: similarityPercentage,
            failureReason: null,
            failureMessage: null,
            providerName: providerName,
            duration: TimeSpan.Zero);
    }

    /// <summary>
    /// Creates an unsuccessful result.
    /// </summary>
    /// <param name="reason">Why the analysis could not produce a similarity.</param>
    /// <param name="message">A human-readable description. Must not contain image data.</param>
    /// <param name="providerName">The provider producing this result.</param>
    /// <exception cref="ArgumentException"><paramref name="message"/> or <paramref name="providerName"/> is empty or whitespace.</exception>
    /// <exception cref="ArgumentNullException"><paramref name="message"/> or <paramref name="providerName"/> is <see langword="null"/>.</exception>
    public static FaceComparisonResult Failure(
        FaceComparisonFailureReason reason,
        string message,
        string providerName)
    {
        ArgumentNullException.ThrowIfNull(message);

        if (string.IsNullOrWhiteSpace(message))
        {
            throw new ArgumentException("A failure message is required.", nameof(message));
        }

        ValidateProviderName(providerName);

        return new FaceComparisonResult(
            isSuccess: false,
            similarityPercentage: null,
            failureReason: reason,
            failureMessage: message,
            providerName: providerName,
            duration: TimeSpan.Zero);
    }

    /// <summary>
    /// Returns a copy carrying the measured duration.
    /// </summary>
    /// <remarks>
    /// Internal by design: only the core may stamp timing, so providers cannot report a duration they
    /// did not measure. Keeping this off the public surface is what lets the type stay immutable.
    /// </remarks>
    internal FaceComparisonResult WithDuration(TimeSpan duration) =>
        new(IsSuccess, SimilarityPercentage, FailureReason, FailureMessage, ProviderName, duration);

    private static void ValidateProviderName(string providerName)
    {
        ArgumentNullException.ThrowIfNull(providerName);

        if (string.IsNullOrWhiteSpace(providerName))
        {
            throw new ArgumentException("A provider name is required.", nameof(providerName));
        }
    }
}
