using Amazon;
using Amazon.Rekognition;
using Amazon.Rekognition.Model;
using Amazon.Runtime;

namespace Demarco.FaceRecognize.Tests.Doubles;

/// <summary>
/// A stand-in for the Rekognition service. Every Rekognition test in this repository runs against this and
/// never against AWS.
/// </summary>
/// <remarks>
/// <para>
/// <strong>Read this before trusting a green Rekognition test.</strong> This fake returns whatever the test
/// tells it to. It verifies that a given service response becomes a given contract result — our mapping — and
/// verifies nothing whatsoever about Amazon Rekognition. If the real service behaves differently from this
/// project's reading of the API documentation, no test here will notice.
/// </para>
/// <para>
/// It subclasses <see cref="AmazonRekognitionClient"/> rather than implementing
/// <c>IAmazonRekognition</c> directly. The interface has 76 members, so a hand-written implementation would
/// be ~800 lines of stubs and — worse — would break the test project every time an SDK upgrade adds an API.
/// The SDK's client methods are virtual precisely so they can be overridden here.
/// </para>
/// <para>
/// The credentials are fabricated and the endpoint points at a closed port. Constructing the client makes no
/// network call, and if the provider ever calls something this fake does not override, the attempt fails
/// immediately against nothing rather than quietly reaching AWS.
/// </para>
/// </remarks>
public sealed class FakeAmazonRekognition : AmazonRekognitionClient
{
    private readonly Func<CompareFacesRequest, CompareFacesResponse> _respond;

    private FakeAmazonRekognition(Func<CompareFacesRequest, CompareFacesResponse> respond)
        : base(
            new BasicAWSCredentials("fake-access-key", "fake-secret-key"),
            new AmazonRekognitionConfig
            {
                RegionEndpoint = RegionEndpoint.USEast1,

                // Nothing is listening here. An un-overridden call fails at once instead of reaching AWS.
                ServiceURL = "http://localhost:1",
                MaxErrorRetry = 0,
            })
        => _respond = respond;

    /// <summary>The request the provider actually sent. The subject of the request-shape tests.</summary>
    /// <remarks>
    /// Its image streams are <strong>not</strong> readable after the call returns: the provider disposes its
    /// buffers on the way out, which is correct — they must not leak. Use <see cref="LastSourceLength"/> and
    /// <see cref="LastTargetLength"/>, captured while the streams were still alive.
    /// </remarks>
    public CompareFacesRequest? LastRequest { get; private set; }

    /// <summary>Bytes attached as the source image, captured during the call.</summary>
    public long LastSourceLength { get; private set; }

    /// <summary>Bytes attached as the target image, captured during the call.</summary>
    public long LastTargetLength { get; private set; }

    /// <summary>How many times the provider called the service. Proves a local rejection made no call.</summary>
    public int CallCount { get; private set; }

    /// <summary>Answers every comparison with <paramref name="response"/>.</summary>
    public static FakeAmazonRekognition Returning(CompareFacesResponse response) => new(_ => response);

    /// <summary>Throws <paramref name="exception"/> on every comparison.</summary>
    public static FakeAmazonRekognition Throwing(Exception exception) => new(_ => throw exception);

    /// <summary>Never answers — used to prove the provider rejected the input without calling out.</summary>
    public static FakeAmazonRekognition ThatMustNotBeCalled() =>
        new(_ => throw new InvalidOperationException(
            "The provider called the service when it should have rejected the input locally."));

    public override Task<CompareFacesResponse> CompareFacesAsync(
        CompareFacesRequest request,
        CancellationToken cancellationToken = default)
    {
        cancellationToken.ThrowIfCancellationRequested();

        CallCount++;
        LastRequest = request;

        // Captured now, while the streams are still open. The provider disposes its buffers when it returns.
        LastSourceLength = request.SourceImage?.Bytes?.Length ?? -1;
        LastTargetLength = request.TargetImage?.Bytes?.Length ?? -1;

        return Task.FromResult(_respond(request));
    }
}
