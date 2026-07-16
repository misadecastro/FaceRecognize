using Demarco.FaceRecognize.AuraFace;
using Demarco.FaceRecognize.Tests.Contract;
using Demarco.FaceRecognize.Tests.Fixtures;
using Xunit.Abstractions;

namespace Demarco.FaceRecognize.Tests.AuraFace;

/// <summary>
/// The only detector this feature has for a silently-wrong pipeline.
/// </summary>
/// <remarks>
/// <para>
/// Wrong un-letterboxing or swapped landmark order still detects faces, still produces embeddings, still
/// returns percentages. Nothing throws. The <em>only</em> observable symptom is same-person and
/// different-person pairs failing to separate — which is what this class measures.
/// </para>
/// <para>
/// If these fail, the bug is almost certainly in <c>ScrfdFaceDetector</c> (coordinates left in detector
/// space) or <c>FaceAligner</c> (landmark order), not here.
/// </para>
/// </remarks>
[Trait("Category", RequiresModels.Category)]
public class AuraFaceSeparationTests : IDisposable
{
    private readonly AuraFaceComparisonProvider _provider = new(
        new AuraFaceOptions { ModelDirectory = RequiresModels.ModelDirectory });

    private readonly ITestOutputHelper _output;

    public AuraFaceSeparationTests(ITestOutputHelper output) => _output = output;

    public void Dispose()
    {
        _provider.Dispose();
        GC.SuppressFinalize(this);
    }

    private async Task<double> ScoreAsync(string first, string second)
    {
        await using var a = FixtureImages.Open(first);
        await using var b = FixtureImages.Open(second);

        var result = await _provider.CompareAsync(a, b);

        Assert.True(result.IsSuccess, $"Expected success, got {result.FailureReason}: {result.FailureMessage}");

        // Logged on success too. When this suite fails it fails by a margin, and knowing the actual scores is
        // the difference between "the pipeline is broken" and "these two photographs are genuinely hard".
        _output.WriteLine($"{first} vs {second}: {result.SimilarityPercentage!.Value:F2}%");

        return result.SimilarityPercentage!.Value;
    }

    [Fact]
    public async Task Same_person_outscores_different_people_by_a_usable_margin()
    {
        // SC-001 and SC-008a. Ordering alone is not enough: clamping compresses the scale toward zero, so a
        // 25-point margin is what proves the scale is usable rather than merely monotonic.
        var samePerson = await ScoreAsync(FixtureImages.PersonA1, FixtureImages.PersonA2);

        var differentPeople = new[]
        {
            await ScoreAsync(FixtureImages.PersonA1, FixtureImages.PersonB1),
            await ScoreAsync(FixtureImages.PersonA1, FixtureImages.PersonC1),
            await ScoreAsync(FixtureImages.PersonA2, FixtureImages.PersonB1),
            await ScoreAsync(FixtureImages.PersonB1, FixtureImages.PersonC1),
        };

        var highestImposter = differentPeople.Max();

        Assert.True(
            samePerson - highestImposter >= 25d,
            $"Same-person scored {samePerson:F1}%, highest different-person pair scored {highestImposter:F1}%. " +
            $"Margin {samePerson - highestImposter:F1} points is below the 25 required. " +
            "The pipeline is probably subtly wrong — check un-letterboxing and landmark order.");
    }

    [Fact]
    public async Task Every_same_person_pair_beats_every_different_person_pair()
    {
        var samePerson = await ScoreAsync(FixtureImages.PersonA1, FixtureImages.PersonA2);

        foreach (var (first, second) in new[]
        {
            (FixtureImages.PersonA1, FixtureImages.PersonB1),
            (FixtureImages.PersonA1, FixtureImages.PersonC1),
            (FixtureImages.PersonA2, FixtureImages.PersonB1),
            (FixtureImages.PersonA2, FixtureImages.PersonC1),
            (FixtureImages.PersonB1, FixtureImages.PersonC1),
        })
        {
            var imposter = await ScoreAsync(first, second);

            Assert.True(samePerson > imposter, $"{first} vs {second} scored {imposter:F1}%, at or above the same-person pair's {samePerson:F1}%.");
        }
    }

    [Fact]
    public async Task An_image_against_itself_is_effectively_identical()
    {
        var score = await ScoreAsync(FixtureImages.PersonA1, FixtureImages.PersonA1);

        Assert.True(score >= 99d, $"An image compared with itself scored {score:F1}%, expected ~100%.");
    }

    [Fact]
    public async Task Scores_are_stable_across_repeated_runs()
    {
        // SC-007
        var first = await ScoreAsync(FixtureImages.PersonA1, FixtureImages.PersonA2);
        var second = await ScoreAsync(FixtureImages.PersonA1, FixtureImages.PersonA2);

        Assert.Equal(first, second, 4);
    }

    [Fact]
    public async Task Different_people_still_report_success()
    {
        // The clamp boundary, against a real model: "not the same person" is a successful analysis, not a
        // failure. Returning a failure here would be the most natural mistake in this feature.
        await using var a = FixtureImages.Open(FixtureImages.PersonB1);
        await using var b = FixtureImages.Open(FixtureImages.PersonC1);

        var result = await _provider.CompareAsync(a, b);

        Assert.True(result.IsSuccess);
        Assert.NotNull(result.SimilarityPercentage);
        Assert.InRange(result.SimilarityPercentage!.Value, 0d, 100d);
    }
}
