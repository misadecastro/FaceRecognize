using Demarco.FaceRecognize;

namespace Demarco.FaceRecognize.Tests.Doubles;

/// <summary>
/// A test-only provider. Lives here and is never shipped (FR-020) — this project is where the claim
/// "adding a provider requires zero core changes" gets tested rather than asserted.
/// </summary>
/// <remarks>
/// It can return failures, which the shipped simulation cannot. That makes it the only place in this
/// feature where failure behaviour is exercised end to end.
/// </remarks>
public sealed class StandInFaceComparisonProvider : IFaceComparisonProvider
{
    private readonly Func<FaceComparisonResult> _resultFactory;
    private readonly TimeSpan _delay;

    public StandInFaceComparisonProvider(
        string providerName = "stand-in",
        FaceComparisonResult? result = null,
        TimeSpan? delay = null)
    {
        ProviderName = providerName;
        _resultFactory = () => result ?? FaceComparisonResult.Success(12.5, providerName);
        _delay = delay ?? TimeSpan.Zero;
    }

    public string ProviderName { get; }

    /// <summary>Gets how many times the provider was asked to compare. Proves who actually answered.</summary>
    public int CallCount { get; private set; }

    /// <summary>Gets the streams the provider received, so tests can assert the core did not consume them.</summary>
    public (Stream? First, Stream? Second) LastStreams { get; private set; }

    public async Task<FaceComparisonResult> CompareAsync(
        Stream firstImage,
        Stream secondImage,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        CallCount++;
        LastStreams = (firstImage, secondImage);

        if (_delay > TimeSpan.Zero)
        {
            await Task.Delay(_delay, cancellationToken).ConfigureAwait(false);
        }

        return _resultFactory();
    }
}
