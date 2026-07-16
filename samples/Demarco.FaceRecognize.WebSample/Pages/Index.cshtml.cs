using System.ComponentModel.DataAnnotations;
using Demarco.FaceRecognize;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Demarco.FaceRecognize.WebSample.Pages;

/// <summary>
/// Consumes the library exactly as any external application would: through <see cref="IFaceComparer"/>
/// and nothing else. It has no idea which backend answers.
/// </summary>
public class IndexModel : PageModel
{
    private const long MaxImageBytes = 5 * 1024 * 1024;

    private readonly IFaceComparer _comparer;

    public IndexModel(IFaceComparer comparer) => _comparer = comparer;

    [BindProperty]
    [Required(ErrorMessage = "Choose a first image.")]
    public IFormFile? FirstImage { get; set; }

    [BindProperty]
    [Required(ErrorMessage = "Choose a second image.")]
    public IFormFile? SecondImage { get; set; }

    public ComparisonView? View { get; private set; }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        ValidateSize(FirstImage, nameof(FirstImage), "first");
        ValidateSize(SecondImage, nameof(SecondImage), "second");

        // FR-023: a missing image is answered here. The library is never asked a question the form
        // already knows is malformed.
        if (!ModelState.IsValid)
        {
            return Page();
        }

        await using var first = FirstImage!.OpenReadStream();
        await using var second = SecondImage!.OpenReadStream();

        try
        {
            var result = await _comparer.CompareAsync(first, second, cancellationToken);
            View = ComparisonView.From(result);
        }
        catch (OperationCanceledException)
        {
            throw;
        }
        catch (Exception ex)
        {
            // FR-026: the harness shows what went wrong rather than an error page. A real consumer would
            // log this; here, being able to read it on the page is the point.
            View = ComparisonView.Error($"The comparison could not be performed: {ex.Message}");
        }

        return Page();
    }

    private void ValidateSize(IFormFile? file, string key, string label)
    {
        if (file is not null && file.Length > MaxImageBytes)
        {
            ModelState.AddModelError(
                key,
                $"The {label} image is too large. The limit is {MaxImageBytes / 1024 / 1024}MB.");
        }
    }

    /// <summary>What the page renders. Flattens the result so the view holds no branching logic.</summary>
    public sealed record ComparisonView(
        bool IsSuccess,
        string Headline,
        string? Detail,
        string? ProviderName,
        double? SimilarityPercentage,
        double? DurationMs)
    {
        public static ComparisonView From(FaceComparisonResult result) => result.IsSuccess
            ? new ComparisonView(
                IsSuccess: true,
                Headline: "Analysis completed",
                Detail: null,
                ProviderName: result.ProviderName,
                SimilarityPercentage: result.SimilarityPercentage,
                DurationMs: result.Duration.TotalMilliseconds)
            : new ComparisonView(
                IsSuccess: false,
                Headline: "Analysis could not be completed",
                Detail: Explain(result.FailureReason),
                ProviderName: result.ProviderName,
                SimilarityPercentage: null,
                DurationMs: result.Duration.TotalMilliseconds);

        public static ComparisonView Error(string message) =>
            new(false, "Something went wrong", message, null, null, null);

        private static string Explain(FaceComparisonFailureReason? reason) => reason switch
        {
            FaceComparisonFailureReason.NoFaceDetectedInFirstImage =>
                "No face was found in the first image.",
            FaceComparisonFailureReason.NoFaceDetectedInSecondImage =>
                "No face was found in the second image.",
            FaceComparisonFailureReason.MultipleFacesDetected =>
                "More than one face was found. Please use images with a single face.",
            FaceComparisonFailureReason.InvalidImage =>
                "One of the files could not be read as an image.",
            FaceComparisonFailureReason.ProviderFailure =>
                "The recognition backend was unavailable. Please try again.",

            // Required, not optional. New reason codes ship in MINOR releases, and without this arm this
            // page would compile today and throw the day one arrives.
            _ => "The comparison could not be completed.",
        };
    }
}
