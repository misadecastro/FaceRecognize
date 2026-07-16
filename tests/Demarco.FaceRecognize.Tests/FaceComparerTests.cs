using Demarco.FaceRecognize.Simulation;
using Demarco.FaceRecognize.Tests.Doubles;

namespace Demarco.FaceRecognize.Tests;

public class FaceComparerTests
{
    private static Stream AnyImage() => new MemoryStream([1, 2, 3]);

    private static FaceComparer ComparerOver(IFaceComparisonProvider provider) => new(provider);

    [Fact]
    public async Task Null_first_image_is_a_programmer_error()
    {
        var comparer = ComparerOver(new StandInFaceComparisonProvider());

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => comparer.CompareAsync(null!, AnyImage()));
    }

    [Fact]
    public async Task Null_second_image_is_a_programmer_error()
    {
        var comparer = ComparerOver(new StandInFaceComparisonProvider());

        await Assert.ThrowsAsync<ArgumentNullException>(
            () => comparer.CompareAsync(AnyImage(), null!));
    }

    [Fact]
    public async Task Null_image_never_reaches_the_provider()
    {
        // Guards run before the provider is asked anything — a provider author should never have to
        // defend against nulls the core already rejected.
        var provider = new StandInFaceComparisonProvider();
        var comparer = ComparerOver(provider);

        await Assert.ThrowsAsync<ArgumentNullException>(() => comparer.CompareAsync(null!, AnyImage()));

        Assert.Equal(0, provider.CallCount);
    }

    [Fact]
    public async Task Cancellation_surfaces_to_the_caller()
    {
        var comparer = ComparerOver(new StandInFaceComparisonProvider(delay: TimeSpan.FromSeconds(5)));
        using var cts = new CancellationTokenSource();
        await cts.CancelAsync();

        await Assert.ThrowsAnyAsync<OperationCanceledException>(
            () => comparer.CompareAsync(AnyImage(), AnyImage(), cts.Token));
    }

    [Fact]
    public async Task Result_identifies_the_provider_that_answered()
    {
        var comparer = ComparerOver(new StandInFaceComparisonProvider("a-distinctive-name"));

        var result = await comparer.CompareAsync(AnyImage(), AnyImage());

        Assert.Equal("a-distinctive-name", result.ProviderName);
    }

    [Fact]
    public async Task Duration_is_stamped_by_the_core()
    {
        // The provider reports TimeSpan.Zero; a non-zero duration can only have come from the core.
        var comparer = ComparerOver(new StandInFaceComparisonProvider(delay: TimeSpan.FromMilliseconds(20)));

        var result = await comparer.CompareAsync(AnyImage(), AnyImage());

        Assert.True(
            result.Duration > TimeSpan.Zero,
            $"Expected the core to stamp a duration, got {result.Duration}.");
    }

    [Fact]
    public async Task Duration_is_stamped_on_failures_too()
    {
        var failure = FaceComparisonResult.Failure(
            FaceComparisonFailureReason.ProviderFailure, "backend down", "stand-in");
        var comparer = ComparerOver(
            new StandInFaceComparisonProvider(result: failure, delay: TimeSpan.FromMilliseconds(20)));

        var result = await comparer.CompareAsync(AnyImage(), AnyImage());

        Assert.False(result.IsSuccess);
        Assert.True(result.Duration > TimeSpan.Zero);
    }

    [Fact]
    public async Task An_unreadable_stream_does_not_throw()
    {
        // SC-005: a non-null but unusable stream is an analysis outcome, not a crash. The line between
        // this and the null-argument tests above is the whole of Principle II.
        var closed = new MemoryStream([1, 2, 3]);
        await closed.DisposeAsync();

        var comparer = ComparerOver(new StandInFaceComparisonProvider());

        var result = await comparer.CompareAsync(closed, AnyImage());

        Assert.NotNull(result);
    }

    [Fact]
    public async Task The_core_does_not_consume_the_streams_before_the_provider_sees_them()
    {
        var provider = new StandInFaceComparisonProvider();
        var comparer = ComparerOver(provider);
        using var first = new MemoryStream([1, 2, 3]);
        using var second = new MemoryStream([4, 5, 6]);

        await comparer.CompareAsync(first, second);

        Assert.Same(first, provider.LastStreams.First);
        Assert.Same(second, provider.LastStreams.Second);
        Assert.Equal(0, first.Position);
    }

    [Fact]
    public void A_null_provider_is_a_programmer_error()
    {
        Assert.Throws<ArgumentNullException>(() => new FaceComparer(null!));
    }

    [Fact]
    public async Task Works_without_a_container()
    {
        // FR-018: consumers without a DI container are not blocked.
        IFaceComparer comparer = new FaceComparer(new SimulationFaceComparisonProvider());

        var result = await comparer.CompareAsync(AnyImage(), AnyImage());

        Assert.True(result.IsSuccess);
    }
}
