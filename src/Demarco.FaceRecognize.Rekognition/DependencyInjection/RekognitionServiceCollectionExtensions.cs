using Amazon.Rekognition;
using Demarco.FaceRecognize;
using Demarco.FaceRecognize.Rekognition;
using Microsoft.Extensions.DependencyInjection.Extensions;

namespace Microsoft.Extensions.DependencyInjection;

/// <summary>Registers Amazon Rekognition as the recognition provider.</summary>
public static class RekognitionServiceCollectionExtensions
{
    /// <summary>
    /// Registers Amazon Rekognition as the recognition provider.
    /// </summary>
    /// <remarks>
    /// <para>
    /// <strong>Images are sent to Amazon.</strong> Switching to this from a local provider is a privacy
    /// decision, and it does not behave identically — see the package README's divergence table.
    /// </para>
    /// <para>
    /// Registered as a singleton; the container disposes it. Credentials are resolved by the AWS SDK's own
    /// chain, and nothing is verified until the first comparison.
    /// </para>
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <param name="configure">Sets the region, and optionally the image size cap.</param>
    /// <returns>The same collection, for chaining.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="services"/> or <paramref name="configure"/> is null.</exception>
    public static IServiceCollection AddRekognitionProvider(
        this IServiceCollection services,
        Action<RekognitionOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(configure);

        services.TryAddSingleton<IFaceComparisonProvider>(_ =>
        {
            var options = new RekognitionOptions();
            configure(options);

            return new RekognitionComparisonProvider(options);
        });

        return services;
    }

    /// <summary>
    /// Registers Amazon Rekognition using a client you supply and continue to own.
    /// </summary>
    /// <remarks>
    /// Use this for a custom retry policy, a VPC endpoint, or an assumed role. The provider will not dispose
    /// the client — its lifetime stays yours.
    /// </remarks>
    /// <param name="services">The service collection.</param>
    /// <param name="client">A configured client.</param>
    /// <param name="configure">Sets the region, and optionally the image size cap.</param>
    /// <returns>The same collection, for chaining.</returns>
    /// <exception cref="ArgumentNullException">Any argument is <see langword="null"/>.</exception>
    public static IServiceCollection AddRekognitionProvider(
        this IServiceCollection services,
        IAmazonRekognition client,
        Action<RekognitionOptions> configure)
    {
        ArgumentNullException.ThrowIfNull(services);
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(configure);

        services.TryAddSingleton<IFaceComparisonProvider>(_ =>
        {
            var options = new RekognitionOptions();
            configure(options);

            return new RekognitionComparisonProvider(client, options);
        });

        return services;
    }
}
