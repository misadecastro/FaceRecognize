using Demarco.FaceRecognize.Tests.Doubles;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Demarco.FaceRecognize.Tests;

/// <summary>
/// Proves the central promise of this library: changing the backend is a registration change.
/// </summary>
/// <remarks>
/// Every test here calls <see cref="CompareTwoImages"/> — one method, defined once, never modified
/// between providers. If swapping a provider ever required touching it, that would be the abstraction
/// leaking, and these tests are what turn that from a discovery into a failure.
/// </remarks>
public class ProviderSwapTests
{
    /// <summary>
    /// The consumer code under test. Identical for every provider, forever. That is the point.
    /// </summary>
    private static async Task<FaceComparisonResult> CompareTwoImages(IFaceComparer comparer)
    {
        using var first = new MemoryStream([1, 2, 3]);
        using var second = new MemoryStream([4, 5, 6]);

        return await comparer.CompareAsync(first, second);
    }

    private static IFaceComparer ComparerWith(IFaceComparisonProvider provider)
    {
        var services = new ServiceCollection();
        services.AddFaceRecognize();
        services.TryAddSingleton(provider);

        return services.BuildServiceProvider().GetRequiredService<IFaceComparer>();
    }

    [Fact]
    public async Task The_registered_provider_is_the_one_that_answers()
    {
        // SC-003 / US3 scenarios 1-2: only the registration differs between these two lines.
        var viaSimulation = ComparerWith(new Simulation.SimulationFaceComparisonProvider());
        var viaStandIn = ComparerWith(new StandInFaceComparisonProvider("stand-in"));

        var first = await CompareTwoImages(viaSimulation);
        var second = await CompareTwoImages(viaStandIn);

        Assert.Equal("simulation", first.ProviderName);
        Assert.Equal("stand-in", second.ProviderName);
    }

    [Fact]
    public async Task Swapping_the_provider_changes_the_answer_without_changing_the_caller()
    {
        var viaSimulation = ComparerWith(new Simulation.SimulationFaceComparisonProvider());
        var viaStandIn = ComparerWith(
            new StandInFaceComparisonProvider("stand-in", FaceComparisonResult.Success(31.25, "stand-in")));

        Assert.Equal(87.5, (await CompareTwoImages(viaSimulation)).SimilarityPercentage);
        Assert.Equal(31.25, (await CompareTwoImages(viaStandIn)).SimilarityPercentage);
    }

    [Fact]
    public async Task Only_the_registered_provider_is_consulted()
    {
        var standIn = new StandInFaceComparisonProvider();
        var comparer = ComparerWith(standIn);

        await CompareTwoImages(comparer);

        Assert.Equal(1, standIn.CallCount);
    }

    /// <summary>
    /// The only place in this feature where failure behaviour is exercised end to end.
    /// </summary>
    /// <remarks>
    /// The shipped simulation always succeeds (FR-012), so without the stand-in nothing would prove that
    /// a provider's failure survives the trip through the core intact. When a real backend lands, this
    /// coverage moves to the shared contract suite and the Principle III deviation expires.
    /// </remarks>
    [Theory]
    [InlineData(FaceComparisonFailureReason.NoFaceDetectedInFirstImage)]
    [InlineData(FaceComparisonFailureReason.NoFaceDetectedInSecondImage)]
    [InlineData(FaceComparisonFailureReason.MultipleFacesDetected)]
    [InlineData(FaceComparisonFailureReason.InvalidImage)]
    [InlineData(FaceComparisonFailureReason.ProviderFailure)]
    public async Task A_provider_failure_reaches_the_caller_intact_and_never_as_an_exception(
        FaceComparisonFailureReason reason)
    {
        var failure = FaceComparisonResult.Failure(reason, $"simulated {reason}", "stand-in");
        var comparer = ComparerWith(new StandInFaceComparisonProvider("stand-in", failure));

        var result = await CompareTwoImages(comparer);

        Assert.False(result.IsSuccess);
        Assert.Equal(reason, result.FailureReason);
        Assert.Null(result.SimilarityPercentage);
        Assert.Equal("stand-in", result.ProviderName);
    }

    [Fact]
    public async Task A_failing_provider_still_gets_its_duration_stamped()
    {
        var failure = FaceComparisonResult.Failure(
            FaceComparisonFailureReason.ProviderFailure, "backend down", "stand-in");
        var comparer = ComparerWith(
            new StandInFaceComparisonProvider("stand-in", failure, TimeSpan.FromMilliseconds(15)));

        var result = await CompareTwoImages(comparer);

        Assert.True(result.Duration > TimeSpan.Zero);
    }

    [Fact]
    public async Task A_provider_reporting_the_full_scale_passes_through_unchanged()
    {
        foreach (var percentage in new[] { 0d, 0.1d, 50d, 99.99d, 100d })
        {
            var comparer = ComparerWith(new StandInFaceComparisonProvider(
                "stand-in", FaceComparisonResult.Success(percentage, "stand-in")));

            var result = await CompareTwoImages(comparer);

            Assert.Equal(percentage, result.SimilarityPercentage);
        }
    }
}
