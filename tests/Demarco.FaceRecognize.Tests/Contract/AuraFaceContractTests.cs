using Demarco.FaceRecognize.AuraFace;

namespace Demarco.FaceRecognize.Tests.Contract;

/// <summary>
/// AuraFace against the full contract — every case, including the ones no stub could ever answer.
/// </summary>
/// <remarks>
/// Gated on the model files. Run with <c>dotnet test --filter Category=RequiresModels</c>.
/// </remarks>
[Trait("Category", RequiresModels.Category)]
public class AuraFaceContractTests : RealRecognitionContractTests
{
    protected override IFaceComparisonProvider CreateProvider() =>
        new AuraFaceComparisonProvider(new AuraFaceOptions { ModelDirectory = RequiresModels.ModelDirectory });
}
