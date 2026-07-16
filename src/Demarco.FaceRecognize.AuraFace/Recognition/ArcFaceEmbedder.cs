using Microsoft.ML.OnnxRuntime;
using Microsoft.ML.OnnxRuntime.Tensors;
using SkiaSharp;

namespace Demarco.FaceRecognize.AuraFace.Recognition;

/// <summary>Turns an aligned face into an AuraFace embedding.</summary>
internal sealed class ArcFaceEmbedder : IDisposable
{
    private const int InputSize = 112;

    /// <summary>
    /// Recogniser normalisation.
    /// </summary>
    /// <remarks>
    /// The standard deviation is <c>127.5</c> here and <c>128.0</c> in the detector. That asymmetry is real —
    /// the two models came from different training pipelines — and it looks exactly like a typo somebody
    /// should tidy up. Do not tidy it up.
    /// </remarks>
    private const float Mean = 127.5f;
    private const float StandardDeviation = 127.5f;

    private readonly InferenceSession _session;
    private readonly string _inputName;

    public ArcFaceEmbedder(string modelPath)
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
    }

    public void Dispose() => _session.Dispose();

    /// <summary>
    /// Produces the L2-normalised embedding of an aligned face.
    /// </summary>
    /// <remarks>
    /// <strong>This is biometric data.</strong> It never reaches a log, a disk, or another process, and it is
    /// not retained past the comparison. An embedding is not less sensitive than the photograph it came
    /// from — it is more portable.
    /// </remarks>
    public float[] Embed(SKBitmap alignedFace, CancellationToken cancellationToken)
    {
        cancellationToken.ThrowIfCancellationRequested();

        var tensor = BuildInputTensor(alignedFace);

        using var outputs = _session.Run([NamedOnnxValue.CreateFromTensor(_inputName, tensor)]);
        var embedding = outputs.First().AsTensor<float>().ToArray();

        return Normalise(embedding);
    }

    /// <summary>
    /// Cosine similarity between two L2-normalised embeddings.
    /// </summary>
    /// <remarks>
    /// Both being unit-length is what makes this dot product exactly the cosine — which is the quantity
    /// ArcFace's training objective optimises. Skip the normalisation and this returns an unbounded dot
    /// product that still looks like a number.
    /// </remarks>
    public static float CosineSimilarity(float[] a, float[] b)
    {
        double sum = 0;

        for (var i = 0; i < a.Length; i++)
        {
            sum += a[i] * b[i];
        }

        return (float)sum;
    }

    private static float[] Normalise(float[] embedding)
    {
        double sumOfSquares = 0;

        foreach (var value in embedding)
        {
            sumOfSquares += value * value;
        }

        var norm = Math.Sqrt(sumOfSquares);

        if (norm < 1e-9)
        {
            return embedding;
        }

        var normalised = new float[embedding.Length];

        for (var i = 0; i < embedding.Length; i++)
        {
            normalised[i] = (float)(embedding[i] / norm);
        }

        return normalised;
    }

    private static DenseTensor<float> BuildInputTensor(SKBitmap alignedFace)
    {
        var pixels = alignedFace.GetPixelSpan();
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
