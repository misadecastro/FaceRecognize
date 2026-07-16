using Demarco.FaceRecognize.AuraFace.Imaging;
using Demarco.FaceRecognize.Tests.Fixtures;

namespace Demarco.FaceRecognize.Tests.AuraFace;

/// <summary>
/// The decode boundary — where an unreadable file becomes <c>InvalidImage</c> rather than an exception.
/// </summary>
public class SkiaImageLoaderTests
{
    [Fact]
    public void A_valid_photograph_decodes()
    {
        using var stream = FixtureImages.Open(FixtureImages.PersonA1);

        using var bitmap = SkiaImageLoader.TryDecode(stream);

        Assert.NotNull(bitmap);
        Assert.True(bitmap!.Width > 0);
        Assert.True(bitmap.Height > 0);
    }

    [Fact]
    public void A_truncated_jpeg_returns_null_rather_than_throwing()
    {
        // This is Principle II's line: an unreadable file is an analysis outcome the caller gets told about,
        // not an exception they have to catch.
        using var stream = FixtureImages.Open(FixtureImages.Corrupt);

        using var bitmap = SkiaImageLoader.TryDecode(stream);

        Assert.Null(bitmap);
    }

    [Fact]
    public void An_empty_file_returns_null_rather_than_throwing()
    {
        using var stream = FixtureImages.Open(FixtureImages.Empty);

        using var bitmap = SkiaImageLoader.TryDecode(stream);

        Assert.Null(bitmap);
    }

    [Fact]
    public void A_stream_of_random_bytes_returns_null()
    {
        using var stream = new MemoryStream([0x00, 0x11, 0x22, 0x33, 0x44, 0x55]);

        using var bitmap = SkiaImageLoader.TryDecode(stream);

        Assert.Null(bitmap);
    }

    [Fact]
    public void A_disposed_stream_returns_null_rather_than_throwing()
    {
        var stream = new MemoryStream([1, 2, 3]);
        stream.Dispose();

        using var bitmap = SkiaImageLoader.TryDecode(stream);

        Assert.Null(bitmap);
    }

    [Fact]
    public void Decoded_pixels_are_rgba_so_channel_order_is_known()
    {
        // The models want RGB. If the decode leaves us in BGRA on one platform and RGBA on another, the
        // pipeline works on one machine and silently degrades on the other.
        using var stream = FixtureImages.Open(FixtureImages.PersonA1);

        using var bitmap = SkiaImageLoader.TryDecode(stream);

        Assert.Equal(SkiaSharp.SKColorType.Rgba8888, bitmap!.ColorType);
    }
}
