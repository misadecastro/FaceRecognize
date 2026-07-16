using Demarco.FaceRecognize.Rekognition;
using Demarco.FaceRecognize.Tests.Doubles;

namespace Demarco.FaceRecognize.Tests.Contract;

/// <summary>
/// Rekognition against the universal contract.
/// </summary>
/// <remarks>
/// <para>
/// It deliberately does <strong>not</strong> inherit <see cref="RealRecognitionContractTests"/> — the suite
/// feature 002 built precisely so the next backend would inherit it. The next backend cannot, because it is
/// never really called.
/// </para>
/// <para>
/// The SDK client is faked (spec Q3). "Do two photographs of the same person score higher than two of
/// different people?" has no meaning against a fake: it returns whatever the test told it to. Inheriting the
/// suite and programming the fake to answer "correctly" would produce a green tick asserting that our fake
/// returns what our test said — worse than an honest gap, because it looks like coverage.
/// </para>
/// <para>
/// <strong>So: with a faked client, Rekognition sits in the simulation's test tier, not AuraFace's.</strong>
/// AuraFace remains the only provider whose recognition this repository actually verifies. That is a recorded
/// Principle III deviation, and it ends when something here calls the real service.
/// </para>
/// </remarks>
public class RekognitionContractTests : FaceComparisonProviderContractTests
{
    protected override IFaceComparisonProvider CreateProvider() =>
        new RekognitionComparisonProvider(
            FakeAmazonRekognition.Returning(RekognitionResponses.SingleMatch(64.5f)),
            new RekognitionOptions { Region = "us-east-1" });
}
