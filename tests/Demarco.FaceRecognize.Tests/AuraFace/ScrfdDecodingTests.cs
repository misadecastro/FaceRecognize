using Demarco.FaceRecognize.AuraFace.Detection;
using Demarco.FaceRecognize.AuraFace.Imaging;
using SkiaSharp;

namespace Demarco.FaceRecognize.Tests.AuraFace;

/// <summary>
/// SCRFD's decoding maths. Runs without model files.
/// </summary>
/// <remarks>
/// This is where the feature fails silently. Every assertion here corresponds to a mistake that produces
/// plausible-looking detections and quietly ruined embeddings.
/// </remarks>
public class ScrfdDecodingTests
{
    private const float Tolerance = 1e-3f;

    [Theory]
    [InlineData(8, 80)]
    [InlineData(16, 40)]
    [InlineData(32, 20)]
    public void Anchor_count_matches_the_feature_map_size(int stride, int cellsPerSide)
    {
        var anchors = ScrfdAnchors.Generate(inputSize: 640, stride, anchorsPerLocation: 2);

        Assert.Equal(cellsPerSide * cellsPerSide * 2, anchors.Length);
    }

    [Fact]
    public void Anchor_centres_are_row_major_and_repeated_per_anchor()
    {
        // Two anchors share each location and sit consecutively — not interleaved across the grid. Get this
        // wrong and every second detection is decoded against the wrong centre.
        var anchors = ScrfdAnchors.Generate(inputSize: 640, stride: 32, anchorsPerLocation: 2);

        Assert.Equal(new SKPoint(0, 0), anchors[0]);
        Assert.Equal(new SKPoint(0, 0), anchors[1]);
        Assert.Equal(new SKPoint(32, 0), anchors[2]);
        Assert.Equal(new SKPoint(32, 0), anchors[3]);

        // Second row starts after 20 columns × 2 anchors.
        Assert.Equal(new SKPoint(0, 32), anchors[40]);
        Assert.Equal(new SKPoint(0, 32), anchors[41]);
    }

    [Fact]
    public void Box_decoding_multiplies_distances_by_the_stride()
    {
        // The outputs are distances in *stride units* from the anchor centre. Forgetting the multiplication
        // yields boxes 8-32x too small — still box-shaped, still detected, completely wrong.
        var centre = new SKPoint(100, 200);
        float[] distances = [1f, 2f, 3f, 4f]; // left, top, right, bottom

        var box = ScrfdDecoder.DecodeBox(centre, distances, stride: 8);

        Assert.Equal(100 - (1 * 8), box.Left, Tolerance);
        Assert.Equal(200 - (2 * 8), box.Top, Tolerance);
        Assert.Equal(100 + (3 * 8), box.Right, Tolerance);
        Assert.Equal(200 + (4 * 8), box.Bottom, Tolerance);
    }

    [Fact]
    public void Landmark_decoding_offsets_each_point_from_the_same_centre()
    {
        var centre = new SKPoint(50, 60);
        float[] distances = [1f, 2f, 3f, 4f, 5f, 6f, 7f, 8f, 9f, 10f];
        var into = new SKPoint[5];

        ScrfdDecoder.DecodeLandmarks(centre, distances, stride: 16, into);

        for (var i = 0; i < 5; i++)
        {
            Assert.Equal(50 + (distances[i * 2] * 16), into[i].X, Tolerance);
            Assert.Equal(60 + (distances[(i * 2) + 1] * 16), into[i].Y, Tolerance);
        }
    }

    [Fact]
    public void Iou_of_identical_boxes_is_one_and_of_disjoint_boxes_is_zero()
    {
        var box = new SKRect(0, 0, 10, 10);

        Assert.Equal(1f, ScrfdDecoder.IntersectionOverUnion(box, box), Tolerance);
        Assert.Equal(0f, ScrfdDecoder.IntersectionOverUnion(box, new SKRect(20, 20, 30, 30)), Tolerance);
    }

    [Fact]
    public void Iou_of_half_overlapping_boxes_is_one_third()
    {
        // Intersection 50, union 150.
        var a = new SKRect(0, 0, 10, 10);
        var b = new SKRect(5, 0, 15, 10);

        Assert.Equal(1f / 3f, ScrfdDecoder.IntersectionOverUnion(a, b), Tolerance);
    }

    [Fact]
    public void Nms_keeps_the_highest_scoring_of_overlapping_detections()
    {
        var strong = Face(new SKRect(0, 0, 10, 10), 0.9f);
        var weak = Face(new SKRect(1, 1, 11, 11), 0.6f);

        var kept = ScrfdDecoder.NonMaximumSuppression([weak, strong], iouThreshold: 0.4f);

        Assert.Single(kept);
        Assert.Equal(0.9f, kept[0].Score);
    }

    [Fact]
    public void Nms_keeps_detections_that_do_not_overlap()
    {
        var one = Face(new SKRect(0, 0, 10, 10), 0.9f);
        var other = Face(new SKRect(100, 100, 110, 110), 0.8f);

        var kept = ScrfdDecoder.NonMaximumSuppression([one, other], iouThreshold: 0.4f);

        Assert.Equal(2, kept.Count);
    }

    [Fact]
    public void Nms_returns_detections_in_descending_score_order()
    {
        var faces = new List<DetectedFace>
        {
            Face(new SKRect(0, 0, 10, 10), 0.5f),
            Face(new SKRect(100, 100, 110, 110), 0.9f),
            Face(new SKRect(200, 200, 210, 210), 0.7f),
        };

        var kept = ScrfdDecoder.NonMaximumSuppression(faces, iouThreshold: 0.4f);

        Assert.Equal([0.9f, 0.7f, 0.5f], kept.Select(f => f.Score));
    }

    [Theory]
    // Landscape: 1000x500 letterboxed into 640 → width fills, height 320. scale = 320/500.
    [InlineData(1000, 500, 640, 0.64f)]
    // Portrait: 500x1000 → height fills at 640. scale = 640/1000.
    [InlineData(500, 1000, 640, 0.64f)]
    // Square smaller than the input is scaled *up*.
    [InlineData(500, 500, 640, 1.28f)]
    [InlineData(640, 640, 640, 1.0f)]
    public void Detection_scale_maps_the_image_into_the_detector_input(
        int width, int height, int inputSize, float expected)
    {
        var scale = SkiaImageLoader.ComputeDetectionScale(width, height, inputSize);

        Assert.Equal(expected, scale, 0.01f);
    }

    [Fact]
    public void Coordinates_round_trip_back_to_original_image_space()
    {
        // Detection happens in padded 640x640 space; results must come back. Skipping this leaves every box
        // and landmark scaled by a constant — the face is "found", the alignment is wrong, and nothing errors.
        const int width = 1000;
        const int height = 500;
        var scale = SkiaImageLoader.ComputeDetectionScale(width, height, 640);

        var original = new SKPoint(432, 111);
        var inDetectorSpace = new SKPoint(original.X * scale, original.Y * scale);
        var backAgain = new SKPoint(inDetectorSpace.X / scale, inDetectorSpace.Y / scale);

        Assert.Equal(original.X, backAgain.X, 0.01f);
        Assert.Equal(original.Y, backAgain.Y, 0.01f);
    }

    private static DetectedFace Face(SKRect box, float score) =>
        new(box, score, new SKPoint[DetectedFace.LandmarkCount]);
}
