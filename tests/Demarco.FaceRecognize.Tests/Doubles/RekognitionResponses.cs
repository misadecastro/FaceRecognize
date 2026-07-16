using Amazon.Rekognition.Model;

namespace Demarco.FaceRecognize.Tests.Doubles;

/// <summary>
/// Realistic <see cref="CompareFacesResponse"/> shapes, built the way the service documents them.
/// </summary>
/// <remarks>
/// FR-029 requires the fake to be driven by realistic responses. A fake fed shapes the service would never
/// produce tests nothing — it just agrees with whatever we imagined.
/// </remarks>
public static class RekognitionResponses
{
    /// <summary>One target face matched, at <paramref name="similarity"/> percent.</summary>
    public static CompareFacesResponse SingleMatch(float similarity) => new()
    {
        SourceImageFace = new ComparedSourceImageFace { Confidence = 99.9f },
        FaceMatches = [Match(similarity)],
        UnmatchedFaces = [],
    };

    /// <summary>
    /// Several target faces matched. The service documents these as ordered by similarity descending; the
    /// provider must not depend on that, so tests deliberately pass them out of order.
    /// </summary>
    public static CompareFacesResponse MultipleMatches(params float[] similarities) => new()
    {
        SourceImageFace = new ComparedSourceImageFace { Confidence = 99.9f },
        FaceMatches = similarities.Select(Match).ToList(),
        UnmatchedFaces = [],
    };

    /// <summary>
    /// No matches at all. At <c>SimilarityThreshold = 0</c> the service should never return this — every
    /// detected face carries some score — so it means it did something we did not model.
    /// </summary>
    public static CompareFacesResponse NoMatches() => new()
    {
        SourceImageFace = new ComparedSourceImageFace { Confidence = 99.9f },
        FaceMatches = [],
        UnmatchedFaces = [],
    };

    private static CompareFacesMatch Match(float similarity) => new()
    {
        Similarity = similarity,
        Face = new ComparedFace
        {
            Confidence = 99.9f,
            BoundingBox = new BoundingBox { Left = 0.1f, Top = 0.1f, Width = 0.3f, Height = 0.4f },
        },
    };
}
