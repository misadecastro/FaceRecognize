using Demarco.FaceRecognize;

namespace Demarco.FaceRecognize.Tests;

/// <summary>
/// The five invariants from data-model.md. These are the contract every real backend will be held to,
/// so they are asserted directly on the result type rather than through any provider.
/// </summary>
public class FaceComparisonResultTests
{
    private const string AnyProvider = "test-provider";

    public static TheoryData<FaceComparisonFailureReason> AllFailureReasons()
    {
        var data = new TheoryData<FaceComparisonFailureReason>();

        // Enumerated rather than listed, so a reason added later is covered without touching this test.
        foreach (var reason in Enum.GetValues<FaceComparisonFailureReason>())
        {
            data.Add(reason);
        }

        return data;
    }

    // Invariant 1
    [Fact]
    public void Success_reports_success_and_carries_no_failure_detail()
    {
        var result = FaceComparisonResult.Success(87.5, AnyProvider);

        Assert.True(result.IsSuccess);
        Assert.Equal(87.5, result.SimilarityPercentage);
        Assert.Null(result.FailureReason);
        Assert.Null(result.FailureMessage);
    }

    // Invariant 2 — the reason SimilarityPercentage is nullable rather than a plain double.
    // A 0 here would be indistinguishable from a genuine zero-similarity answer (FR-004).
    [Theory]
    [MemberData(nameof(AllFailureReasons))]
    public void Failure_carries_no_similarity_and_specifically_not_zero(FaceComparisonFailureReason reason)
    {
        var result = FaceComparisonResult.Failure(reason, "some message", AnyProvider);

        Assert.False(result.IsSuccess);
        Assert.Null(result.SimilarityPercentage);
        Assert.NotEqual(0d, result.SimilarityPercentage ?? -1d);
    }

    // Invariant 3 — SC-002: every reason code is reachable and produces a well-formed failure.
    [Theory]
    [MemberData(nameof(AllFailureReasons))]
    public void Failure_carries_its_reason_and_a_message(FaceComparisonFailureReason reason)
    {
        var result = FaceComparisonResult.Failure(reason, "some message", AnyProvider);

        Assert.Equal(reason, result.FailureReason);
        Assert.False(string.IsNullOrWhiteSpace(result.FailureMessage));
    }

    // Invariant 4
    [Theory]
    [InlineData(0d)]
    [InlineData(50d)]
    [InlineData(100d)]
    public void Success_accepts_the_full_zero_to_one_hundred_scale(double percentage)
    {
        var result = FaceComparisonResult.Success(percentage, AnyProvider);

        Assert.Equal(percentage, result.SimilarityPercentage);
    }

    [Theory]
    [InlineData(-0.1)]
    [InlineData(100.1)]
    [InlineData(double.NaN)]
    public void Success_rejects_percentages_outside_the_scale(double percentage)
    {
        Assert.Throws<ArgumentOutOfRangeException>(
            () => FaceComparisonResult.Success(percentage, AnyProvider));
    }

    // Invariant 5
    [Fact]
    public void Every_result_identifies_its_provider()
    {
        Assert.Equal(AnyProvider, FaceComparisonResult.Success(50d, AnyProvider).ProviderName);
        Assert.Equal(
            AnyProvider,
            FaceComparisonResult.Failure(FaceComparisonFailureReason.InvalidImage, "m", AnyProvider).ProviderName);
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Provider_name_is_required(string? providerName)
    {
        Assert.ThrowsAny<ArgumentException>(() => FaceComparisonResult.Success(50d, providerName!));
        Assert.ThrowsAny<ArgumentException>(
            () => FaceComparisonResult.Failure(FaceComparisonFailureReason.InvalidImage, "m", providerName!));
    }

    [Theory]
    [InlineData(null)]
    [InlineData("")]
    [InlineData("   ")]
    public void Failure_message_is_required(string? message)
    {
        Assert.ThrowsAny<ArgumentException>(
            () => FaceComparisonResult.Failure(FaceComparisonFailureReason.InvalidImage, message!, AnyProvider));
    }

    [Fact]
    public void Duration_is_zero_until_the_core_stamps_it()
    {
        // Providers do not set Duration; FaceComparer stamps it on the way out. A provider-built
        // result therefore starts at zero rather than at some value the provider invented.
        Assert.Equal(TimeSpan.Zero, FaceComparisonResult.Success(50d, AnyProvider).Duration);
    }
}
