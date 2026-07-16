using Demarco.FaceRecognize;
using Demarco.FaceRecognize.AuraFace;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers AuraFace as the recognition provider.</summary>
public static class AuraFaceServiceCollectionExtensions
{
    /// <summary>
    /// Registers AuraFace as the recognition provider, loading ~265 MB of models at startup.
    /// </summary>
    /// <remarks>
    /// <para>
    /// Registered as a singleton so the container owns disposal and the models are loaded once. The provider
    /// is thread-safe; concurrent comparisons on the one instance are fine.
    /// </para>
    /// <para>
    /// The models are resolved and loaded when the provider is first resolved, so a bad
    /// <see cref="AuraFaceOptions.ModelDirectory"/> surfaces at startup rather than as a mysterious failure
    /// during a comparison.
    /// </para>
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Sets the model directory, and optionally the detection threshold.</param>
    /// <returns>The same collection, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> or <paramref name="configure"/> is null.</exception>
    /// <exception cref="AuraFaceModelException">Models unconfigured, missing, or unloadable.</exception>
    public static IServiceCollection AddAuraFaceProvider(
        this IServiceCollection services,
        Action<AuraFaceOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.TryAddSingleton<IFaceComparisonProvider>(_ =>
        {
            var options = new AuraFaceOptions();
            configure(options);

            return new AuraFaceComparisonProvider(options);
        });

        return services;
    }
}
