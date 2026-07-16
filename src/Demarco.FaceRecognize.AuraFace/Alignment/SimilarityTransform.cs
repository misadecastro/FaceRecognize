using SkiaSharp;

namespace Demarco.FaceRecognize.AuraFace.Alignment;

/// <summary>
/// A 2-D similarity transform: uniform scale, rotation, translation. No shear, no reflection.
/// </summary>
/// <remarks>
/// <para>
/// Represented as the four parameters of the matrix
/// <c>[[a, -b, tx], [b, a, ty]]</c>, where <c>a = scale·cos θ</c> and <c>b = scale·sin θ</c>. That shape is
/// what makes it a similarity transform by construction: shear and reflection are not expressible, so the
/// solve cannot produce them however badly the landmarks fit.
/// </para>
/// <para>
/// This is the Umeyama least-squares similarity fit. Because reflection is excluded a priori, the general
/// SVD formulation collapses to a closed form — the residual is linear in <c>(a, b, tx, ty)</c>, so the
/// normal equations solve directly. No SVD, no reflection special-case, no iteration.
/// </para>
/// </remarks>
internal readonly struct SimilarityTransform
{
    public SimilarityTransform(float a, float b, float tx, float ty)
    {
        A = a;
        B = b;
        Tx = tx;
        Ty = ty;
    }

    /// <summary>scale · cos θ.</summary>
    public float A { get; }

    /// <summary>scale · sin θ.</summary>
    public float B { get; }

    public float Tx { get; }

    public float Ty { get; }

    /// <summary>The uniform scale factor.</summary>
    public float Scale => MathF.Sqrt((A * A) + (B * B));

    /// <summary>The rotation, in radians.</summary>
    public float RotationRadians => MathF.Atan2(B, A);

    /// <summary>
    /// Finds the similarity transform that best maps <paramref name="source"/> onto
    /// <paramref name="destination"/> in the least-squares sense.
    /// </summary>
    /// <exception cref="ArgumentException">
    /// The point sets differ in length, hold fewer than two points, or the source points are all coincident
    /// (which leaves the scale indeterminate).
    /// </exception>
    public static SimilarityTransform Solve(ReadOnlySpan<SKPoint> source, ReadOnlySpan<SKPoint> destination)
    {
        if (source.Length != destination.Length)
        {
            throw new ArgumentException(
                $"Point sets must be the same length; got {source.Length} and {destination.Length}.",
                nameof(destination));
        }

        if (source.Length < 2)
        {
            throw new ArgumentException("At least two points are required.", nameof(source));
        }

        var (sourceCentre, destinationCentre) = (Centroid(source), Centroid(destination));

        // Centring absorbs the translation, leaving a and b as a plain least-squares fit.
        double sourceEnergy = 0;
        double dotProduct = 0;
        double crossProduct = 0;

        for (var i = 0; i < source.Length; i++)
        {
            double px = source[i].X - sourceCentre.X;
            double py = source[i].Y - sourceCentre.Y;
            double qx = destination[i].X - destinationCentre.X;
            double qy = destination[i].Y - destinationCentre.Y;

            sourceEnergy += (px * px) + (py * py);
            dotProduct += (px * qx) + (py * qy);
            crossProduct += (px * qy) - (py * qx);
        }

        if (sourceEnergy < 1e-12)
        {
            throw new ArgumentException(
                "Source points are coincident, so the scale is indeterminate.",
                nameof(source));
        }

        var a = (float)(dotProduct / sourceEnergy);
        var b = (float)(crossProduct / sourceEnergy);

        var tx = destinationCentre.X - ((a * sourceCentre.X) - (b * sourceCentre.Y));
        var ty = destinationCentre.Y - ((b * sourceCentre.X) + (a * sourceCentre.Y));

        return new SimilarityTransform(a, b, tx, ty);
    }

    public SKPoint Map(SKPoint point) => new(
        (A * point.X) - (B * point.Y) + Tx,
        (B * point.X) + (A * point.Y) + Ty);

    public SKMatrix ToMatrix() => new()
    {
        ScaleX = A,
        SkewX = -B,
        TransX = Tx,
        SkewY = B,
        ScaleY = A,
        TransY = Ty,
        Persp0 = 0,
        Persp1 = 0,
        Persp2 = 1,
    };

    private static SKPoint Centroid(ReadOnlySpan<SKPoint> points)
    {
        double x = 0;
        double y = 0;

        foreach (var point in points)
        {
            x += point.X;
            y += point.Y;
        }

        return new SKPoint((float)(x / points.Length), (float)(y / points.Length));
    }
}
