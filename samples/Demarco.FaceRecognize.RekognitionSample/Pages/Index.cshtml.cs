using System.ComponentModel.DataAnnotations;
using Demarco.FaceRecognize;
using Microsoft.AspNetCore.Mvc;
using Microsoft.AspNetCore.Mvc.RazorPages;

namespace Demarco.FaceRecognize.RekognitionSample.Pages;

/// <summary>
/// Consumes the library exactly as any external application would: through <see cref="IFaceComparer"/> and
/// nothing else.
/// </summary>
/// <remarks>
/// Cloned in shape from the AuraFace harness rather than shared with it. The duplication is deliberate:
/// sharing would mean editing that project, which this feature forbids and verifies by diff.
/// <para>
/// Note what did <strong>not</strong> change in the clone: the call to <c>CompareAsync</c> and everything that
/// reads the result. The provider is a different company's remote service and the consuming code is the same
/// consuming code.
/// </para>
/// </remarks>
public class IndexModel : PageModel
{
    private const long MaxImageBytes = 5 * 1024 * 1024;

    private readonly IFaceComparer? _comparer;

    public IndexModel(IServiceProvider services) =>
        // Resolved leniently so the page can explain a missing region instead of failing to start.
        _comparer = services.GetService(typeof(IFaceComparer)) as IFaceComparer;

    /// <summary>Whether a region was configured at all.</summary>
    public bool IsConfigured => _comparer is not null;

    [BindProperty]
    [Required(ErrorMessage = "Choose a first image.")]
    public IFormFile? FirstImage { get; set; }

    [BindProperty]
    [Required(ErrorMessage = "Choose a second image.")]
    public IFormFile? SecondImage { get; set; }

    public ComparisonView? View { get; private set; }

    public async Task<IActionResult> OnPostAsync(CancellationToken cancellationToken)
    {
        if (_comparer is null)
        {
            View = ComparisonView.Error(
                "Rekognition is not configured. Set Rekognition:Region in appsettings.json, or the " +
                "Rekognition__Region environment variable, to an AWS region such as us-east-1.");

            return Page();
        }

        ValidateSize(FirstImage, nameof(FirstImage), "first");
        ValidateSize(SecondImage, nameof(SecondImage), "second");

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
                $"The {label} image is too large. Amazon Rekognition accepts at most " +
                $"{MaxImageBytes / 1024 / 1024}MB per image.");
        }
    }

    /// <summary>What the page renders.</summary>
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

                // Deliberately the provider's own message rather than a switch over the reason code, which is
                // what the AuraFace harness does. This provider's no-face message carries a caveat the code
                // cannot express — that the service did not say which image was at fault — and a switch would
                // throw exactly that sentence away.
                Detail: result.FailureMessage,
                ProviderName: result.ProviderName,
                SimilarityPercentage: null,
                DurationMs: result.Duration.TotalMilliseconds);

        public static ComparisonView Error(string message) =>
            new(false, "Something went wrong", message, null, null, null);
    }
}
