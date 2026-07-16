using Demarco.FaceRecognize.Tests.Fixtures;

namespace Demarco.FaceRecognize.Tests.Contract;

/// <summary>
/// The contract <strong>every</strong> provider must honour, regardless of what it does inside.
/// Subclass it and supply a provider; the next backend inherits this suite for free (FR-027).
/// </summary>
/// <remarks>
/// <para>
/// This covers the obligations that hold even for a provider that cannot see: result shape, provider
/// identity, cancellation, and who stamps the duration. Cases that require actually looking at an image live
/// in <see cref="RealRecognitionContractTests"/>.
/// </para>
/// <para>
/// That split is deliberate, and it is not the suite bending to accommodate a stub. The simulation is
/// <em>designed</em> not to inspect its input, so asking it "what happens when there is no face?" has no
/// meaningful answer. It runs what it can answer honestly; AuraFace runs everything.
/// </para>
/// <para>
/// The provider is created once per test class and disposed with it — AuraFace holds ~265 MB of loaded
/// models, so a provider per test would be unusable.
/// </para>
/// </remarks>
public abstract class FaceComparisonProviderContractTests : IDisposable
{
    private readonly Lazy<IFaceComparisonProvider> _provider;

    protected FaceComparisonProviderContractTests() =>
        _provider = new Lazy<IFaceComparisonProvider>(CreateProvider);

    /// <summary>The provider under test.</summary>
    protected IFaceComparisonProvider Provider => _provider.Value;

    /// <summary>Creates the provider under test. Called once per test class.</summary>
    protected abstract IFaceComparisonProvider CreateProvider();

    public void Dispose()
    {
        if (_provider.IsValueCreated && _provider.Value is IDisposable disposable)
        {
            disposable.Dispose();
        }

        GC.SuppressFinalize(this);
    }

    [Fact]
    public void Provider_has_a_name()
    {
        Assert.False(string.IsNullOrWhiteSpace(Provider.ProviderName));
    }

    [Fact]
    public async Task A_comparison_returns_a_result_identifying_the_provider()
    {
        await using var first = FixtureImages.Open(FixtureImages.PersonA1);
        await using var second = FixtureImages.Open(FixtureImages.PersonA2);

        var result = await Provider.CompareAsync(first, second);

        Assert.NotNull(result);
        Assert.Equal(Provider.ProviderName, result.ProviderName);
    }

    [Fact]
    public async Task A_result_never_carries_a_similarity_on_failure_nor_omits_one_on_success()
    {
        await using var first = FixtureImages.Open(FixtureImages.PersonA1);
        await using var second = FixtureImages.Open(FixtureImages.PersonA2);

        var result = await Provider.CompareAsync(first, second);

        if (result.IsSuccess)
        {
            Assert.NotNull(result.SimilarityPercentage);
            Assert.InRange(result.SimilarityPercentage!.Value, 0d, 100d);
        }
        else
        {
            Assert.Null(result.SimilarityPercentage);
            Assert.NotNull(result.FailureReason);
        }
    }

    [Fact]
    public async Task A_provider_does_not_stamp_the_duration()
    {
        // Timing belongs to the core, so it means the same thing for every provider and no provider can
        // report a duration it did not measure.
        await using var first = FixtureImages.Open(FixtureImages.PersonA1);
        await using var second = FixtureImages.Open(FixtureImages.PersonA2);

        var result = await Provider.CompareAsync(first, second);

        Assert.Equal(TimeSpan.Zero, result.Duration);
    }

    [Fact]
    public async Task Cancellation_is_honoured()
    {
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await using var first = FixtureImages.Open(FixtureImages.PersonA1);
        await using var second = FixtureImages.Open(FixtureImages.PersonA2);

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Provider.CompareAsync(first, second, cts.Token));
    }

    [Fact]
    public async Task The_same_input_yields_the_same_outcome()
    {
        var one = await CompareFixturesAsync(FixtureImages.PersonA1, FixtureImages.PersonA2);
        var two = await CompareFixturesAsync(FixtureImages.PersonA1, FixtureImages.PersonA2);

        Assert.Equal(one.IsSuccess, two.IsSuccess);
        Assert.Equal(one.SimilarityPercentage, two.SimilarityPercentage);
        Assert.Equal(one.FailureReason, two.FailureReason);
    }

    /// <summary>Runs a comparison over two named fixtures.</summary>
    protected async Task<FaceComparisonResult> CompareFixturesAsync(string firstName, string secondName)
    {
        await using var first = FixtureImages.Open(firstName);
        await using var second = FixtureImages.Open(secondName);

        return await Provider.CompareAsync(first, second);
    }
}
