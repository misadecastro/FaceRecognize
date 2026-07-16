namespace Demarco.FaceRecognize.Tests.Fixtures;

/// <summary>
/// Access to the committed fixture images. Provenance and licensing: <c>Images/PROVENANCE.md</c>.
/// </summary>
public static class FixtureImages
{
    private static readonly string Directory =
        Path.Combine(AppContext.BaseDirectory, "Fixtures", "Images");

    /// <summary>Michael S. Hopkins, earlier portrait.</summary>
    public const string PersonA1 = "person-a-1.jpg";

    /// <summary>Michael S. Hopkins, 2020 portrait — same person as <see cref="PersonA1"/>, years apart.</summary>
    public const string PersonA2 = "person-a-2.jpg";

    /// <summary>Jasmin Moghbeli — a different person.</summary>
    public const string PersonB1 = "person-b-1.jpg";

    /// <summary>Jonny Kim — a different person again.</summary>
    public const string PersonC1 = "person-c-1.jpg";

    /// <summary>Mars surface. No face.</summary>
    public const string NoFace = "no-face.jpg";

    /// <summary>ISS Expedition 73 crew. Seven faces.</summary>
    public const string MultipleFaces = "multiple-faces.jpg";

    /// <summary>A truncated JPEG.</summary>
    public const string Corrupt = "corrupt.jpg";

    /// <summary>A zero-byte file.</summary>
    public const string Empty = "empty.jpg";

    /// <summary>Opens a fixture for reading. Caller disposes.</summary>
    public static Stream Open(string name)
    {
        var path = Path.Combine(Directory, name);

        if (!File.Exists(path))
        {
            throw new FileNotFoundException(
                $"Fixture '{name}' was not found at '{path}'. Fixtures are copied to the output directory by " +
                "the test project; if this fails, the Content glob in the csproj is wrong.",
                path);
        }

        return File.OpenRead(path);
    }
}
