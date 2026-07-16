using System.Diagnostics;
using Microsoft.Extensions.Logging;
using Microsoft.Extensions.Logging.Abstractions;

namespace Demarco.FaceRecognize;

/// <summary>
/// The shipped <see cref="IFaceComparer"/>. Delegates recognition to the registered provider and owns
/// everything that must be identical across providers: argument guards, timing, and logging.
/// </summary>
/// <remarks>
/// Stateless and safe to use as a singleton.
/// </remarks>
public sealed class FaceComparer : IFaceComparer
{
    private readonly IFaceComparisonProvider _provider;
    private readonly ILogger<FaceComparer> _logger;

    /// <summary>
    /// Initializes a new instance of the <see cref="FaceComparer"/> class.
    /// </summary>
    /// <param name="provider">The backend that answers comparisons.</param>
    /// <param name="logger">Optional. Omit it and nothing is logged; that is not an error.</param>
    /// <exception cref="ArgumentNullException"><paramref name="provider"/> is <see langword="null"/>.</exception>
    public FaceComparer(IFaceComparisonProvider provider, ILogger<FaceComparer>? logger = null)
    {
        ArgumentNullException.ThrowIfNull(provider);

        _provider = provider;
        _logger = logger ?? NullLogger<FaceComparer>.Instance;
    }

    /// <inheritdoc />
    public async Task<FaceComparisonResult> CompareAsync(
        Stream firstImage,
        Stream secondImage,
        CancellationToken cancellationToken = default)
    {
        // Guards run before the provider is touched: a null image is the caller's bug, and no provider
        // author should have to defend against it.
        ArgumentNullException.ThrowIfNull(firstImage);
        ArgumentNullException.ThrowIfNull(secondImage);

        var stopwatch = Stopwatch.StartNew();
        var result = await _provider
            .CompareAsync(firstImage, secondImage, cancellationToken)
            .ConfigureAwait(false);
        stopwatch.Stop();

        // Timing is stamped here so it means the same thing for every provider, and so no provider can
        // report a duration it did not measure.
        result = result.WithDuration(stopwatch.Elapsed);

        LogOutcome(result);

        return result;
    }

    private void LogOutcome(FaceComparisonResult result)
    {
        // Nothing derived from the images is logged — not their bytes, length, or the provider's failure
        // message, which is provider-authored text we cannot vouch for (FR-016).
        if (result.IsSuccess)
        {
            _logger.LogInformation(
                "Face comparison completed. Provider={ProviderName} Outcome=Success DurationMs={DurationMs}",
                result.ProviderName,
                result.Duration.TotalMilliseconds);
        }
        else
        {
            _logger.LogInformation(
                "Face comparison completed. Provider={ProviderName} Outcome=Failure Reason={FailureReason} DurationMs={DurationMs}",
                result.ProviderName,
                result.FailureReason,
                result.Duration.TotalMilliseconds);
        }
    }
}
