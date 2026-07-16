using System.Collections.Concurrent;
using SkiaSharp;

namespace Demarco.FaceRecognize.AuraFace.Detection;

/// <summary>Anchor centre generation for SCRFD's feature pyramid.</summary>
internal static class ScrfdAnchors
{
    private static readonly ConcurrentDictionary<(int InputSize, int Stride, int Anchors), SKPoint[]> Cache = new();

    /// <summary>
    /// The centre of every anchor, in detector input coordinates, row-major.
    /// </summary>
    /// <remarks>
    /// The <c>anchorsPerLocation</c> anchors sharing a grid cell sit <strong>consecutively</strong>, not
    /// interleaved across the grid — the model's outputs are laid out that way, and decoding against the
    /// wrong centre would misplace every second detection while still producing face-shaped boxes.
    /// </remarks>
    public static SKPoint[] Generate(int inputSize, int stride, int anchorsPerLocation) =>
        Cache.GetOrAdd((inputSize, stride, anchorsPerLocation), static key =>
        {
            var (size, stride, anchors) = key;
            var cellsPerSide = size / stride;
            var centres = new SKPoint[cellsPerSide * cellsPerSide * anchors];
            var index = 0;

            for (var row = 0; row < cellsPerSide; row++)
            {
                for (var column = 0; column < cellsPerSide; column++)
                {
                    var centre = new SKPoint(column * stride, row * stride);

                    for (var anchor = 0; anchor < anchors; anchor++)
                    {
                        centres[index++] = centre;
                    }
                }
            }

            return centres;
        });
}
