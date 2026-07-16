using Amazon;
using Amazon.Rekognition;
using Amazon.Rekognition.Model;

namespace Demarco.FaceRecognize.Rekognition;

/// <summary>
/// Face comparison backed by Amazon Rekognition.
/// </summary>
/// <remarks>
/// <para>
/// <strong>This provider sends your images to Amazon.</strong> That is not a configuration detail — switching
/// to it from a local provider is a privacy decision.
/// </para>
/// <para>
/// <strong>It does not behave identically to the AuraFace provider.</strong> Several faces succeed here and
/// fail there; a missing face in the second image is misreported as the first; WebP is valid there and invalid
/// here. See the divergence table in this package's README before switching.
/// </para>
/// <para>Thread-safe. Intended as a singleton, and registered as one.</para>
/// </remarks>
public sealed class RekognitionComparisonProvider : IFaceComparisonProvider, IDisposable
{
    private readonly IAmazonRekognition _client;
    private readonly RekognitionOptions _options;
    private readonly bool _ownsClient;

    private bool _disposed;

    /// <summary>
    /// Builds and owns an SDK client from <paramref name="options"/>.
    /// </summary>
    /// <param name="options">Region and limits.</param>
    /// <exception cref="ArgumentNullException"><paramref name="options"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><see cref="RekognitionOptions.Region"/> is empty.</exception>
    /// <remarks>
    /// Credentials are resolved by the AWS SDK's own chain. Note that nothing is verified here: unlike the
    /// AuraFace provider, which proves its models by loading them, credentials and permissions cannot be
    /// checked without a billed call. A misconfiguration surfaces on the first comparison.
    /// </remarks>
    public RekognitionComparisonProvider(RekognitionOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        ValidateRegion(options);

        _options = options;
        _client = new AmazonRekognitionClient(RegionEndpoint.GetBySystemName(options.Region));
        _ownsClient = true;
    }

    /// <summary>
    /// Uses a client you already configured. <strong>You keep ownership</strong> — this provider will not
    /// dispose it.
    /// </summary>
    /// <param name="client">A configured client — custom retry policy, VPC endpoint, assumed role, or a fake.</param>
    /// <param name="options">Region and limits.</param>
    /// <exception cref="ArgumentNullException"><paramref name="client"/> or <paramref name="options"/> is null.</exception>
    /// <exception cref="ArgumentException"><see cref="RekognitionOptions.Region"/> is empty.</exception>
    public RekognitionComparisonProvider(IAmazonRekognition client, RekognitionOptions options)
    {
        ArgumentNullException.ThrowIfNull(client);
        ArgumentNullException.ThrowIfNull(options);
        ValidateRegion(options);

        _client = client;
        _options = options;
        _ownsClient = false;
    }

    /// <inheritdoc />
    public string ProviderName => "rekognition";

    /// <inheritdoc />
    /// <remarks>
    /// A misconfiguration — absent credentials, a missing IAM permission, an unusable region — surfaces here
    /// as a <see cref="FaceComparisonFailureReason.ProviderFailure"/> result rather than at startup, because
    /// none of it can be checked without a billed call.
    /// </remarks>
    public async Task<FaceComparisonResult> CompareAsync(
        Stream firstImage,
        Stream secondImage,
        CancellationToken cancellationToken = default)
    {
        ArgumentNullException.ThrowIfNull(firstImage);
        ArgumentNullException.ThrowIfNull(secondImage);

        cancellationToken.ThrowIfCancellationRequested();

        var first = await BufferAsync(firstImage, cancellationToken).ConfigureAwait(false);

        if (first is null)
        {
            return RekognitionErrorMapper.TooLarge(_options.MaxImageBytes);
        }

        await using (first.ConfigureAwait(false))
        {
            var second = await BufferAsync(secondImage, cancellationToken).ConfigureAwait(false);

            if (second is null)
            {
                return RekognitionErrorMapper.TooLarge(_options.MaxImageBytes);
            }

            await using (second.ConfigureAwait(false))
            {
                return await CompareBufferedAsync(first, second, cancellationToken).ConfigureAwait(false);
            }
        }
    }

    /// <summary>Disposes the SDK client, but only if this provider created it.</summary>
    public void Dispose()
    {
        if (_disposed)
        {
            return;
        }

        _disposed = true;

        // A client the consumer handed us may still be in use elsewhere. Disposing it would be a bug we caused.
        if (_ownsClient)
        {
            _client.Dispose();
        }
    }

    private async Task<FaceComparisonResult> CompareBufferedAsync(
        MemoryStream first,
        MemoryStream second,
        CancellationToken cancellationToken)
    {
        var request = new CompareFacesRequest
        {
            SourceImage = new Image { Bytes = first },
            TargetImage = new Image { Bytes = second },

            // NOT a tuning knob. The service defaults to 80, which returns only matches at 80% or better and
            // buries everything else in UnmatchedFaces — so a genuine 45% would come back as an empty match
            // list and we would report "no match" for a real, low, correct score. This line is what makes this
            // provider report *similarity* rather than *matches*.
            SimilarityThreshold = 0f,

            // Filtering by quality would silently skip faces the caller can plainly see. What counts as too
            // blurry is their judgement, not ours.
            QualityFilter = QualityFilter.NONE,
        };

        CompareFacesResponse response;

        try
        {
            response = await _client.CompareFacesAsync(request, cancellationToken).ConfigureAwait(false);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            return RekognitionErrorMapper.Map(ex);
        }

        if (response.FaceMatches is not { Count: > 0 })
        {
            return RekognitionErrorMapper.NoMatchesReturned();
        }

        // Max rather than [0]. The service documents descending order and taking the first would work today;
        // Max costs nothing and cannot be wrong. Per FR-005a this is the answer when several faces match —
        // where AuraFace would refuse to choose at all.
        var similarity = response.FaceMatches.Max(match => match.Similarity);

        return FaceComparisonResult.Success(Math.Clamp(similarity, 0f, 100f), ProviderName);
    }

    /// <summary>
    /// Buffers a stream, or returns null if it exceeds the cap.
    /// </summary>
    /// <remarks>
    /// The SDK requires a <see cref="MemoryStream"/>, so buffering is not optional. Enforcing the cap here
    /// means an oversized image costs nothing: no round trip, and no billed request to be told what we already
    /// knew.
    /// </remarks>
    private async Task<MemoryStream?> BufferAsync(Stream source, CancellationToken cancellationToken)
    {
        var buffer = new MemoryStream();

        try
        {
            await source.CopyToAsync(buffer, cancellationToken).ConfigureAwait(false);

            if (buffer.Length > _options.MaxImageBytes)
            {
                await buffer.DisposeAsync().ConfigureAwait(false);
                return null;
            }

            buffer.Position = 0;
            return buffer;
        }
        catch
        {
            await buffer.DisposeAsync().ConfigureAwait(false);
            throw;
        }
    }

    private static void ValidateRegion(RekognitionOptions options)
    {
        // The only thing checkable without spending money, which is why this provider cannot validate at
        // startup the way the AuraFace provider does.
        if (string.IsNullOrWhiteSpace(options.Region))
        {
            throw new ArgumentException(
                $"{nameof(RekognitionOptions)}.{nameof(RekognitionOptions.Region)} is required. " +
                "Set it to an AWS region where Amazon Rekognition is available, for example 'us-east-1'.",
                nameof(options));
        }
    }
}
