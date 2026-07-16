using Demarco.FaceRecognize;
using Demarco.FaceRecognize.Simulation;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers the simulation provider.</summary>
public static class SimulationServiceCollectionExtensions
{
    /// <summary>
    /// <strong>SIMULATION ONLY.</strong> Registers a provider that always succeeds with
    /// <see cref="SimulationFaceComparisonProvider.FixedSimilarityPercentage"/>, regardless of input.
    /// </summary>
    /// <remarks>
    /// Performs no recognition. Never register this where a result will be trusted — see
    /// <see cref="SimulationFaceComparisonProvider"/>.
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <returns>The same collection, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddSimulationProvider(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IFaceComparisonProvider, SimulationFaceComparisonProvider>();

        return services;
    }
}
