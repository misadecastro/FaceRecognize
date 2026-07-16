using SkiaSharp;

namespace Demarco.FaceRecognize.AuraFace.Imaging;

/// <summary>Decoding images, and the scale mapping between original and detector coordinates.</summary>
internal static class SkiaImageLoader
{
    /// <summary>
    /// Decodes a stream into an RGBA bitmap, or returns <see langword="null"/> if it is not a readable image.
    /// </summary>
    /// <remarks>
    /// Returns null rather than throwing because an unreadable file is an analysis outcome the caller is told
    /// about — <c>InvalidImage</c> — not an exception they must catch. That is Principle II's line.
    /// </remarks>
    public static SKBitmap? TryDecode(Stream stream)
    {
        try
        {
            using var decoded = SKBitmap.Decode(stream);

            if (decoded is null || decoded.Width <= 0 || decoded.Height <= 0)
            {
                return null;
            }

            if (decoded.ColorType == SKColorType.Rgba8888)
            {
                return decoded.Copy();
            }

            // Normalise the channel order once, here. The models want RGB; leaving this to the platform's
            // default would make the pipeline correct on one machine and quietly degraded on another.
            var rgba = new SKBitmap(new SKImageInfo(decoded.Width, decoded.Height, SKColorType.Rgba8888, SKAlphaType.Unpremul));

            if (!decoded.CopyTo(rgba, SKColorType.Rgba8888))
            {
                rgba.Dispose();
                return null;
            }

            return rgba;
        }
        catch (Exception)
        {
            // SkiaSharp signals malformed input by returning null, but a disposed or unreadable stream throws
            // before it ever gets to look. Both are the same answer to the caller.
            return null;
        }
    }

    /// <summary>
    /// The factor mapping original image coordinates into the detector's square input.
    /// </summary>
    /// <remarks>
    /// The image is scaled to fit while preserving aspect, then padded to the bottom-right — the content is
    /// anchored at the top-left corner, so there is no offset to undo, only this scale. Divide detector-space
    /// coordinates by it to get back to the original image.
    /// </remarks>
    public static float ComputeDetectionScale(int imageWidth, int imageHeight, int inputSize)
    {
        var imageRatio = (float)imageHeight / imageWidth;

        // The detector input is square, so its own ratio is 1.
        var scaledHeight = imageRatio > 1f
            ? inputSize
            : (int)(inputSize * imageRatio);

        return (float)scaledHeight / imageHeight;
    }
}
