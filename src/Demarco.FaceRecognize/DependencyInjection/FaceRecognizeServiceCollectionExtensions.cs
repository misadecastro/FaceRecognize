using Demarco.FaceRecognize;
using Microsoft.Extensions.DependencyInjection.Extensions;
using Microsoft.Extensions.Logging;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers face recognition services.</summary>
public static class FaceRecognizeServiceCollectionExtensions
{
    /// <summary>
    /// Registers <see cref="IFaceComparer"/> as a singleton.
    /// </summary>
    /// <remarks>
    /// A provider must be registered too — each provider package ships its own registration method, so the
    /// call reads <c>services.AddFaceRecognize().AddSomeProvider()</c>. The core deliberately names no
    /// provider, here or anywhere else.
    /// Without one, resolving <see cref="IFaceComparer"/> throws, which is deliberate: a missing provider is
    /// misconfiguration, and telling you at startup beats handing you a failure result later that looks
    /// like a real analysis outcome.
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <returns>The same collection, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> is <see langword="null"/>.</exception>
    public static IServiceCollection AddFaceRecognize(this IServiceCollection services)
    {
        ArgumentNullException.ThrowIfNull(services);

        services.TryAddSingleton<IFaceComparer>(serviceProvider => new FaceComparer(
            serviceProvider.GetRequiredService<IFaceComparisonProvider>(),
            serviceProvider.GetService<ILogger<FaceComparer>>()));

        return services;
    }
}
