namespace Demarco.FaceRecognize.AuraFace;

/// <summary>
/// The AuraFace model files could not be used. Thrown at construction, never during a comparison.
/// </summary>
/// <remarks>
/// Deliberately an exception rather than a <see cref="FaceComparisonFailureReason"/>. A missing or broken
/// model file is the operator's problem to fix, not an answer about the faces in an image — surfacing it as
/// a failure result would make "you forgot to configure me" indistinguishable from "no face found", and the
/// caller would handle it in the wrong place.
/// </remarks>
public sealed class AuraFaceModelException : Exception
{
    /// <summary>Initializes a new instance of the <see cref="AuraFaceModelException"/> class.</summary>
    /// <param name="message">What went wrong, and how to fix it.</param>
    public AuraFaceModelException(string message)
        : base(message)
    {
    }

    /// <summary>Initializes a new instance of the <see cref="AuraFaceModelException"/> class.</summary>
    /// <param name="message">What went wrong, and how to fix it.</param>
    /// <param name="innerException">The underlying failure — typically a model that would not load.</param>
    public AuraFaceModelException(string message, Exception innerException)
        : base(message, innerException)
    {
    }
}
