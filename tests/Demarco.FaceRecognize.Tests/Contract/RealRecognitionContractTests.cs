using Demarco.FaceRecognize.Tests.Fixtures;

namespace Demarco.FaceRecognize.Tests.Contract;

/// <summary>
/// The contract a provider that actually looks at images must honour, on top of
/// <see cref="FaceComparisonProviderContractTests"/>.
/// </summary>
/// <remarks>
/// <para>
/// This is the suite feature 001 deferred. Every case here was unreachable then, because the only provider
/// always succeeded and never inspected its input. Principle III's deviation expires with this class.
/// </para>
/// <para>
/// Amazon Rekognition, or any future backend, inherits all of it by subclassing.
/// </para>
/// </remarks>
public abstract class RealRecognitionContractTests : FaceComparisonProviderContractTests
{
    [Fact]
    public async Task Two_photographs_of_the_same_person_are_recognised_as_similar()
    {
        var result = await CompareFixturesAsync(FixtureImages.PersonA1, FixtureImages.PersonA2);

        Assert.True(result.IsSuccess, $"Expected success, got {result.FailureReason}: {result.FailureMessage}");
        Assert.NotNull(result.SimilarityPercentage);
    }

    [Fact]
    public async Task An_image_compared_with_itself_scores_near_the_top_of_the_scale()
    {
        var result = await CompareFixturesAsync(FixtureImages.PersonA1, FixtureImages.PersonA1);

        Assert.True(result.IsSuccess);
        Assert.True(
            result.SimilarityPercentage >= 99d,
            $"An identical image should be ~100% similar to itself, got {result.SimilarityPercentage}.");
    }

    [Fact]
    public async Task No_face_in_the_first_image_names_the_first_image()
    {
        var result = await CompareFixturesAsync(FixtureImages.NoFace, FixtureImages.PersonA1);

        Assert.False(result.IsSuccess);
        Assert.Equal(FaceComparisonFailureReason.NoFaceDetectedInFirstImage, result.FailureReason);
        Assert.Null(result.SimilarityPercentage);
    }

    [Fact]
    public async Task No_face_in_the_second_image_names_the_second_image()
    {
        // The pair with the test above is the point: a generic "no face found" would pass both and tell the
        // caller nothing about which photograph to retake.
        var result = await CompareFixturesAsync(FixtureImages.PersonA1, FixtureImages.NoFace);

        Assert.False(result.IsSuccess);
        Assert.Equal(FaceComparisonFailureReason.NoFaceDetectedInSecondImage, result.FailureReason);
        Assert.Null(result.SimilarityPercentage);
    }

    [Fact]
    public async Task More_than_one_face_is_an_error_rather_than_a_guess()
    {
        // Silently picking the largest face would be inventing an intent the caller never expressed.
        var result = await CompareFixturesAsync(FixtureImages.MultipleFaces, FixtureImages.PersonA1);

        Assert.False(result.IsSuccess);
        Assert.Equal(FaceComparisonFailureReason.MultipleFacesDetected, result.FailureReason);
        Assert.Null(result.SimilarityPercentage);
    }

    [Fact]
    public async Task A_corrupt_image_is_a_result_and_not_an_exception()
    {
        var result = await CompareFixturesAsync(FixtureImages.Corrupt, FixtureImages.PersonA1);

        Assert.False(result.IsSuccess);
        Assert.Equal(FaceComparisonFailureReason.InvalidImage, result.FailureReason);
    }

    [Fact]
    public async Task An_empty_file_is_a_result_and_not_an_exception()
    {
        var result = await CompareFixturesAsync(FixtureImages.Empty, FixtureImages.PersonA1);

        Assert.False(result.IsSuccess);
        Assert.Equal(FaceComparisonFailureReason.InvalidImage, result.FailureReason);
    }

    [Fact]
    public async Task A_corrupt_second_image_is_also_reported_as_invalid()
    {
        var result = await CompareFixturesAsync(FixtureImages.PersonA1, FixtureImages.Corrupt);

        Assert.False(result.IsSuccess);
        Assert.Equal(FaceComparisonFailureReason.InvalidImage, result.FailureReason);
    }
}
