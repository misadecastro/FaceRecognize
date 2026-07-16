namespace Demarco.FaceRecognize;

/// <summary>
/// Identifies why a face comparison could not produce a similarity percentage.
/// </summary>
/// <remarks>
/// <para>
/// These are expected analytical outcomes, not errors. A comparison that cannot find a face has not
/// failed — it has answered. Programmer errors (such as a null image) are signalled with exceptions
/// instead; see <see cref="IFaceComparer.CompareAsync"/>.
/// </para>
/// <para>
/// <strong>Handle unrecognised values.</strong> New members may be added in MINOR releases, so a
/// <c>switch</c> over this enum must always include a discard arm:
/// </para>
/// <code>
/// var text = result.FailureReason switch
/// {
///     FaceComparisonFailureReason.NoFaceDetectedInFirstImage => "No face in the first photo.",
///     FaceComparisonFailureReason.InvalidImage               => "That file could not be read.",
///     _                                                      => "Comparison unavailable.",
/// };
/// </code>
/// <para>
/// Without the discard arm your code compiles today and throws the day a new reason ships.
/// </para>
/// </remarks>
public enum FaceComparisonFailureReason
{
    // No zero member on purpose: a defaulted value is meaningless, and leaving 0 undefined makes an
    // accidental `default(FaceComparisonFailureReason)` obvious instead of silently reading as a real reason.

    /// <summary>No face was detected in the first image.</summary>
    NoFaceDetectedInFirstImage = 1,

    /// <summary>No face was detected in the second image.</summary>
    NoFaceDetectedInSecondImage = 2,

    /// <summary>More than one face was detected where exactly one was required.</summary>
    MultipleFacesDetected = 3,

    /// <summary>An image was unreadable, corrupt, or in an unsupported format.</summary>
    InvalidImage = 4,

    /// <summary>The recognition backend itself failed — for example a network fault, a quota, or a model that would not load.</summary>
    ProviderFailure = 5,
}
