using Demarco.FaceRecognize.AuraFace.Alignment;
using SkiaSharp;

namespace Demarco.FaceRecognize.Tests.AuraFace;

/// <summary>
/// The 5-point solve that aligns a detected face onto ArcFace's canonical frame.
/// </summary>
/// <remarks>
/// Runs without model files, which makes it one of the few places this feature's substance is covered by the
/// default build.
/// </remarks>
public class SimilarityTransformTests
{
    private const float Tolerance = 1e-3f;

    private static readonly SKPoint[] Square =
    [
        new(0, 0), new(10, 0), new(10, 10), new(0, 10)
    ];

    private static SKPoint[] Apply(Func<SKPoint, SKPoint> f) => Square.Select(f).ToArray();

    [Fact]
    public void Identity_maps_points_to_themselves()
    {
        var t = SimilarityTransform.Solve(Square, Square);

        Assert.Equal(1f, t.Scale, Tolerance);
        Assert.Equal(0f, t.RotationRadians, Tolerance);
        Assert.Equal(0f, t.Tx, Tolerance);
        Assert.Equal(0f, t.Ty, Tolerance);
    }

    [Fact]
    public void Pure_translation_is_recovered()
    {
        var moved = Apply(p => new SKPoint(p.X + 5, p.Y - 3));

        var t = SimilarityTransform.Solve(Square, moved);

        Assert.Equal(1f, t.Scale, Tolerance);
        Assert.Equal(0f, t.RotationRadians, Tolerance);
        Assert.Equal(5f, t.Tx, Tolerance);
        Assert.Equal(-3f, t.Ty, Tolerance);
    }

    [Fact]
    public void Pure_scale_is_recovered()
    {
        var scaled = Apply(p => new SKPoint(p.X * 2.5f, p.Y * 2.5f));

        var t = SimilarityTransform.Solve(Square, scaled);

        Assert.Equal(2.5f, t.Scale, Tolerance);
        Assert.Equal(0f, t.RotationRadians, Tolerance);
    }

    [Fact]
    public void Pure_rotation_is_recovered()
    {
        const float angle = 0.4f;
        var (sin, cos) = MathF.SinCos(angle);
        var rotated = Apply(p => new SKPoint(p.X * cos - p.Y * sin, p.X * sin + p.Y * cos));

        var t = SimilarityTransform.Solve(Square, rotated);

        Assert.Equal(1f, t.Scale, Tolerance);
        Assert.Equal(angle, t.RotationRadians, Tolerance);
    }

    [Fact]
    public void Scale_rotation_and_translation_together_are_recovered()
    {
        const float angle = -0.7f;
        const float scale = 1.75f;
        var (sin, cos) = MathF.SinCos(angle);
        var moved = Apply(p => new SKPoint(
            scale * (p.X * cos - p.Y * sin) + 12,
            scale * (p.X * sin + p.Y * cos) - 4));

        var t = SimilarityTransform.Solve(Square, moved);

        Assert.Equal(scale, t.Scale, Tolerance);
        Assert.Equal(angle, t.RotationRadians, Tolerance);

        foreach (var (source, expected) in Square.Zip(moved))
        {
            var actual = t.Map(source);
            Assert.Equal(expected.X, actual.X, Tolerance);
            Assert.Equal(expected.Y, actual.Y, Tolerance);
        }
    }

    [Fact]
    public void The_transform_preserves_angles_and_therefore_cannot_shear()
    {
        // This is the whole reason for a similarity solve rather than an affine one. An affine fit would
        // match the sheared landmarks better and hand glintr100 a distorted face — better numbers here,
        // worse embeddings, no error anywhere.
        var sheared = Apply(p => new SKPoint(p.X + 0.5f * p.Y, p.Y));

        var t = SimilarityTransform.Solve(Square, sheared);

        // The solve must refuse to reproduce the shear: a right angle stays a right angle.
        var origin = t.Map(new SKPoint(0, 0));
        var alongX = t.Map(new SKPoint(1, 0));
        var alongY = t.Map(new SKPoint(0, 1));

        var vx = new SKPoint(alongX.X - origin.X, alongX.Y - origin.Y);
        var vy = new SKPoint(alongY.X - origin.X, alongY.Y - origin.Y);

        var dot = (vx.X * vy.X) + (vx.Y * vy.Y);
        Assert.Equal(0f, dot, Tolerance);

        var lengthX = MathF.Sqrt((vx.X * vx.X) + (vx.Y * vx.Y));
        var lengthY = MathF.Sqrt((vy.X * vy.X) + (vy.Y * vy.Y));
        Assert.Equal(lengthX, lengthY, Tolerance);
    }

    [Fact]
    public void The_matrix_agrees_with_Map()
    {
        var moved = Apply(p => new SKPoint((p.X * 1.3f) - (p.Y * 0.4f) + 7, (p.X * 0.4f) + (p.Y * 1.3f) - 2));
        var t = SimilarityTransform.Solve(Square, moved);
        var matrix = t.ToMatrix();

        foreach (var point in Square)
        {
            var viaMap = t.Map(point);
            var viaMatrix = matrix.MapPoint(point);

            Assert.Equal(viaMap.X, viaMatrix.X, Tolerance);
            Assert.Equal(viaMap.Y, viaMatrix.Y, Tolerance);
        }
    }

    [Fact]
    public void Mismatched_point_counts_are_rejected()
    {
        Assert.Throws<ArgumentException>(() =>
            SimilarityTransform.Solve(Square, Square.AsSpan(0, 3)));
    }

    [Fact]
    public void Fewer_than_two_points_are_rejected()
    {
        SKPoint[] single = [new(1, 1)];

        Assert.Throws<ArgumentException>(() => SimilarityTransform.Solve(single, single));
    }

    [Fact]
    public void Degenerate_input_where_every_point_is_identical_is_rejected()
    {
        // All-identical source points make the scale indeterminate — a division by zero waiting to produce
        // NaN coordinates and a silently black aligned crop.
        SKPoint[] same = [new(5, 5), new(5, 5), new(5, 5)];
        SKPoint[] target = [new(1, 1), new(2, 2), new(3, 3)];

        Assert.Throws<ArgumentException>(() => SimilarityTransform.Solve(same, target));
    }
}
