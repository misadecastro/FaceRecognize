namespace Demarco.FaceRecognize.Simulation;

/// <summary>
/// <strong>SIMULATION ONLY — performs no face recognition whatsoever.</strong>
/// </summary>
/// <remarks>
/// <para>
/// Always succeeds with <see cref="FixedSimilarityPercentage"/>, regardless of what you pass it. Two
/// photographs of different people score 87.5%. So do two photographs of a cat. It does not read, decode,
/// or look at the images at all.
/// </para>
/// <para>
/// <strong>Never register this where a result will be trusted.</strong> It exists so that consumer code
/// can be written and demonstrated before a real backend is available.
/// </para>
/// <para>Stateless and safe to use as a singleton.</para>
/// </remarks>
public sealed class SimulationFaceComparisonProvider : IFaceComparisonProvider
{
    /// <summary>
    /// The similarity this provider always reports, on the 0–100 scale.
    /// </summary>
    /// <remarks>
    /// Public so that tests and demos can assert against the constant instead of hardcoding the number in
    /// several places. It deliberately has a fractional part: a real backend will return fractions, and an
    /// integer here would let consumer formatting bugs hide until then.
    /// </remarks>
    public const double FixedSimilarityPercentage = 87.5;

    /// <inheritdoc />
    /// <remarks>Deliberately not named after any real backend, so this can never be mistaken for one.</remarks>
    public string ProviderName => "simulation";

    /// <inheritdoc />
    public Task<FaceComparisonResult> CompareAsync(
        Stream firstImage,
        Stream secondImage,
        CancellationToken cancellationToken = default)
    {
        // Honoured even though there is no work to interrupt, so consumers can rely on cancellation
        // behaving correctly before a real backend arrives.
        cancellationToken.ThrowIfCancellationRequested();

        return Task.FromResult(
            FaceComparisonResult.Success(FixedSimilarityPercentage, ProviderName));
    }
}
