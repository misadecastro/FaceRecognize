namespace Demarco.FaceRecognize;

/// <summary>
/// Compares the faces in two images and reports how similar they are.
/// </summary>
/// <remarks>
/// <para>
/// This is the only type consuming code needs. Which recognition backend answers is decided by
/// registration, so code that depends on this interface does not change when the backend changes.
/// </para>
/// <para>
/// This interface reports a percentage; it never decides whether two faces belong to the same person.
/// The threshold for that decision depends on your risk tolerance, so it belongs to you.
/// </para>
/// </remarks>
public interface IFaceComparer
{
    /// <summary>
    /// Compares the faces found in two images.
    /// </summary>
    /// <param name="firstImage">The first image. The caller retains ownership and is responsible for disposal.</param>
    /// <param name="secondImage">The second image. The caller retains ownership and is responsible for disposal.</param>
    /// <param name="cancellationToken">Cancels the comparison.</param>
    /// <returns>
    /// The outcome. Expected analytical outcomes — no face found, an unreadable image, a backend
    /// failure — are reported as an unsuccessful <see cref="FaceComparisonResult"/>, never as an
    /// exception.
    /// </returns>
    /// <exception cref="ArgumentNullException">
    /// <paramref name="firstImage"/> or <paramref name="secondImage"/> is <see langword="null"/>.
    /// A null image is a bug in the caller, not an analysis outcome.
    /// </exception>
    /// <exception cref="OperationCanceledException">The operation was cancelled.</exception>
    Task<FaceComparisonResult> CompareAsync(
        Stream firstImage,
        Stream secondImage,
        CancellationToken cancellationToken = default);
}
