using Demarco.FaceRecognize.Simulation;
using Microsoft.Extensions.DependencyInjection;

namespace Demarco.FaceRecognize.Tests;

public class RegistrationTests
{
    private static Stream AnyImage() => new MemoryStream([1, 2, 3]);

    [Fact]
    public async Task Core_plus_a_provider_resolves_a_working_comparer()
    {
        var services = new ServiceCollection();
        services.AddFaceRecognize().AddSimulationProvider();
        await using var sp = services.BuildServiceProvider();

        var comparer = sp.GetRequiredService<IFaceComparer>();
        var result = await comparer.CompareAsync(AnyImage(), AnyImage());

        Assert.True(result.IsSuccess);
        Assert.Equal("simulation", result.ProviderName);
    }

    [Fact]
    public void A_missing_provider_fails_at_resolution_not_at_comparison_time()
    {
        // Spec Edge Cases: misconfiguration is not an analysis outcome. The consumer must be told when
        // they wire it up, not handed a failure result later that looks like "no face found".
        var services = new ServiceCollection();
        services.AddFaceRecognize();
        using var sp = services.BuildServiceProvider();

        var ex = Assert.Throws<InvalidOperationException>(() => sp.GetRequiredService<IFaceComparer>());

        Assert.Contains(nameof(IFaceComparisonProvider), ex.Message, StringComparison.Ordinal);
    }

    [Fact]
    public void Registration_returns_the_collection_for_chaining()
    {
        var services = new ServiceCollection();

        Assert.Same(services, services.AddFaceRecognize());
        Assert.Same(services, services.AddSimulationProvider());
    }

    [Fact]
    public void The_comparer_is_a_singleton_as_documented()
    {
        var services = new ServiceCollection();
        services.AddFaceRecognize().AddSimulationProvider();
        using var sp = services.BuildServiceProvider();

        Assert.Same(sp.GetRequiredService<IFaceComparer>(), sp.GetRequiredService<IFaceComparer>());
    }

    [Fact]
    public void Registering_twice_does_not_stack_duplicate_providers()
    {
        var services = new ServiceCollection();
        services.AddFaceRecognize().AddSimulationProvider();
        services.AddFaceRecognize().AddSimulationProvider();
        using var sp = services.BuildServiceProvider();

        Assert.Single(sp.GetServices<IFaceComparisonProvider>());
    }

    [Fact]
    public async Task Direct_construction_needs_no_container()
    {
        // FR-018
        IFaceComparer comparer = new FaceComparer(new SimulationFaceComparisonProvider());

        var result = await comparer.CompareAsync(AnyImage(), AnyImage());

        Assert.Equal("simulation", result.ProviderName);
    }
}
