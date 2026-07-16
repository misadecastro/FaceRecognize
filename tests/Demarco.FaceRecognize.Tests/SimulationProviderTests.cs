using Demarco.FaceRecognize.Simulation;

namespace Demarco.FaceRecognize.Tests;

public class SimulationProviderTests
{
    private static Stream ImageOf(params byte[] bytes) => new MemoryStream(bytes);

    private static SimulationFaceComparisonProvider Provider() => new();

    [Fact]
    public async Task Always_succeeds_with_the_fixed_percentage()
    {
        var result = await Provider().CompareAsync(ImageOf(1), ImageOf(2));

        Assert.True(result.IsSuccess);
        Assert.Equal(SimulationFaceComparisonProvider.FixedSimilarityPercentage, result.SimilarityPercentage);
    }

    [Fact]
    public async Task The_fixed_percentage_is_within_the_documented_scale()
    {
        var result = await Provider().CompareAsync(ImageOf(1), ImageOf(2));

        Assert.InRange(result.SimilarityPercentage!.Value, 0d, 100d);
    }

    [Fact]
    public async Task The_percentage_has_a_decimal_component()
    {
        // D5: an integer value would let consumer formatting bugs hide until a real backend, which will
        // certainly return fractions, arrives.
        var result = await Provider().CompareAsync(ImageOf(1), ImageOf(2));

        Assert.NotEqual(
            Math.Floor(result.SimilarityPercentage!.Value),
            result.SimilarityPercentage!.Value);
    }

    [Fact]
    public async Task The_same_input_always_yields_the_same_outcome()
    {
        // SC-007
        var provider = Provider();

        var first = await provider.CompareAsync(ImageOf(1), ImageOf(2));
        var second = await provider.CompareAsync(ImageOf(1), ImageOf(2));

        Assert.Equal(first.SimilarityPercentage, second.SimilarityPercentage);
        Assert.Equal(first.IsSuccess, second.IsSuccess);
    }

    [Fact]
    public async Task Differing_input_yields_the_same_outcome_too()
    {
        // The simulation does not inspect its input, and this test is what stops someone quietly
        // teaching it to — which would make the demo lie more convincingly.
        var provider = Provider();

        var a = await provider.CompareAsync(ImageOf(1, 2, 3), ImageOf(1, 2, 3));
        var b = await provider.CompareAsync(ImageOf(9, 9, 9), ImageOf(0));
        var c = await provider.CompareAsync(ImageOf(), ImageOf());

        Assert.Equal(SimulationFaceComparisonProvider.FixedSimilarityPercentage, a.SimilarityPercentage);
        Assert.Equal(SimulationFaceComparisonProvider.FixedSimilarityPercentage, b.SimilarityPercentage);
        Assert.Equal(SimulationFaceComparisonProvider.FixedSimilarityPercentage, c.SimilarityPercentage);
    }

    [Fact]
    public async Task Identifies_itself_as_a_simulation_and_never_as_AuraFace()
    {
        // FR-014 / D1. The provider name is what a developer reads in the browser and in the logs, so
        // it is the last thing standing between a stub and someone believing it.
        var provider = Provider();
        var result = await provider.CompareAsync(ImageOf(1), ImageOf(2));

        Assert.Equal("simulation", provider.ProviderName);
        Assert.Equal("simulation", result.ProviderName);
        Assert.DoesNotContain("aura", result.ProviderName, StringComparison.OrdinalIgnoreCase);
    }

    [Fact]
    public async Task Honours_cancellation_even_though_it_ignores_the_images()
    {
        // Consumers must be able to rely on cancellation before a real backend exists.
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => Provider().CompareAsync(ImageOf(1), ImageOf(2), cts.Token));
    }
}
