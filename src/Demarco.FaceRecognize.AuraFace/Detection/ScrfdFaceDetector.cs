using Demarco.FaceRecognize.AuraFace.Imaging;
using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SkiaSharp;

namespace Demarco.FaceRecognize.AuraFace.Detection;

/// <summary>SCRFD face detection: find every face and its five landmarks.</summary>
internal sealed class ScrfdFaceDetector : IDisposable
{
    private const int InputSize = 640;
    private const int AnchorsPerLocation = 2;
    private const float NmsIouThreshold = 0.4f;

    /// <summary>Feature pyramid strides. The model emits one score/box/landmark triple per stride.</summary>
    private static readonly int[] Strides = [8, 16, 32];

    /// <summary>Detector normalisation. Note the 128.0 — the recogniser uses 127.5. That is not a typo.</summary>
    private const float Mean = 127.5f;
    private const float StandardDeviation = 128.0f;

    private readonly InferenceSession _session;
    private readonly string _inputName;
    private readonly float _scoreThreshold;

    public ScrfdFaceDetector(string modelPath, float scoreThreshold)
    {
        try
        {
            _session = new InferenceSession(modelPath);
        }
        catch (Exception ex)
        {
            throw AuraFaceModelFiles.Unloadable(modelPath, ex);
        }

        _inputName = _session.InputMetadata.Keys.First();
        _scoreThreshold = scoreThreshold;
    }

    public void Dispose() => _session.Dispose();

    /// <summary>Detects faces, returning them in <strong>original image</strong> coordinates.</summary>
    public IReadOnlyList<DetectedFace> Detect(SKBitmap image, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var scale = SkiaImageLoader.ComputeDetectionScale(image.Width, image.Height, InputSize);
        var tensor = BuildInputTensor(image, scale);

        cancellationToken.ThrowIfCancellationRequested();

        using var outputs = _session.Run([NamedOnnxValue.CreateFromTensor(_inputName, tensor)]);
        var results = outputs.ToArray();

        var candidates = new List<DetectedFace>();

        for (var level = 0; level < Strides.Length; level++)
        {
            // Output layout: all scores, then all boxes, then all landmarks — one per stride, in stride order.
            var scores = results[level].AsTensor<float>();
            var boxes = results[level + Strides.Length].AsTensor<float>();
            var landmarks = results[level + (Strides.Length * 2)].AsTensor<float>();

            CollectLevel(Strides[level], scores, boxes, landmarks, scale, candidates);
        }

        return ScrfdDecoder.NonMaximumSuppression(candidates, NmsIouThreshold);
    }

    private void CollectLevel(
        int stride,
        Tensor<float> scores,
        Tensor<float> boxes,
        Tensor<float> landmarks,
        float scale,
        List<DetectedFace> into)
    {
        var centres = ScrfdAnchors.Generate(InputSize, stride, AnchorsPerLocation);
        var count = Math.Min(centres.Length, scores.Dimensions[0]);

        var boxDistances = new float[4];
        var landmarkDistances = new float[DetectedFace.LandmarkCount * 2];

        for (var i = 0; i < count; i++)
        {
            var score = scores[i, 0];

            if (score < _scoreThreshold)
            {
                continue;
            }

            for (var d = 0; d < 4; d++)
            {
                boxDistances[d] = boxes[i, d];
            }

            for (var d = 0; d < landmarkDistances.Length; d++)
            {
                landmarkDistances[d] = landmarks[i, d];
            }

            var box = ScrfdDecoder.DecodeBox(centres[i], boxDistances, stride);
            var points = new SKPoint[DetectedFace.LandmarkCount];
            ScrfdDecoder.DecodeLandmarks(centres[i], landmarkDistances, stride, points);

            // Back to original image space. Detection ran on a scaled, bottom-right-padded copy; the padding
            // is anchored at the top-left, so undoing it is a division and nothing else. Skip this and every
            // box is still a box, every landmark is still a landmark, and the alignment is silently wrong.
            into.Add(new DetectedFace(
                new SKRect(box.Left / scale, box.Top / scale, box.Right / scale, box.Bottom / scale),
                score,
                points.Select(p => new SKPoint(p.X / scale, p.Y / scale)).ToArray()));
        }
    }

    private static DenseTensor<float> BuildInputTensor(SKBitmap image, float scale)
    {
        var scaledWidth = image.Width * scale;
        var scaledHeight = image.Height * scale;

        using var padded = new SKBitmap(
            new SKImageInfo(InputSize, InputSize, SKColorType.Rgba8888, SKAlphaType.Unpremul));

        using (var canvas = new SKCanvas(padded))
        {
            canvas.Clear(SKColors.Black);

            using var paint = new SKPaint { FilterQuality = SKFilterQuality.Low, IsAntialias = false };
            canvas.DrawBitmap(image, new SKRect(0, 0, scaledWidth, scaledHeight), paint);
        }

        var pixels = padded.GetPixelSpan();
        var tensor = new DenseTensor<float>([1, 3, InputSize, InputSize]);
        var plane = InputSize * InputSize;
        var buffer = tensor.Buffer.Span;

        for (var i = 0; i < plane; i++)
        {
            var offset = i * 4;

            buffer[i] = (pixels[offset] - Mean) / StandardDeviation;
            buffer[plane + i] = (pixels[offset + 1] - Mean) / StandardDeviation;
            buffer[(plane * 2) + i] = (pixels[offset + 2] - Mean) / StandardDeviation;
        }

        return tensor;
    }
}
