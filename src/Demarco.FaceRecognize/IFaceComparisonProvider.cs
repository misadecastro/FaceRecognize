namespace Demarco.FaceRecognize;

/// <summary>
/// A face recognition backend. Implement this once per backend; consumers never inject it directly.
/// </summary>
/// <remarks>
/// <para>
/// Deliberately separate from <see cref="IFaceComparer"/>. Argument guards, timing, and logging live
/// in the core so that every backend gets them identically and no implementer can forget them.
/// </para>
/// <para>Implementations MUST:</para>
/// <list type="bullet">
///   <item><description>
///     Return an unsuccessful <see cref="FaceComparisonResult"/> for expected analytical outcomes —
///     never throw for them.
///   </description></item>
///   <item><description>
///     Never log, cache, or persist image bytes, face data, or credentials.
///   </description></item>
///   <item><description>
///     Leave <see cref="FaceComparisonResult.Duration"/> alone. The core measures and stamps it.
///   </description></item>
///   <item><description>
///     Normalise similarity onto the 0–100 scale, whatever scale the backend natively reports.
///   </description></item>
/// </list>
/// </remarks>
public interface IFaceComparisonProvider
{
    /// <summary>
    /// Gets the name identifying this backend on every result it produces and in every log entry.
    /// </summary>
    string ProviderName { get; }

    /// <summary>
    /// Performs the comparison.
    /// </summary>
    /// <param name="firstImage">The first image. Already checked to be non-null by the core.</param>
    /// <param name="secondImage">The second image. Already checked to be non-null by the core.</param>
    /// <param name="cancellationToken">Cancels the comparison.</param>
    /// <returns>The outcome, without <see cref="FaceComparisonResult.Duration"/> set.</returns>
    Task<FaceComparisonResult> CompareAsync(
        Stream firstImage,
        Stream secondImage,
        CancellationToken cancellationToken = default);
}
