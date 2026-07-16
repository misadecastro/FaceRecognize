using Demarco.FaceRecognize.Simulation;

namespace Demarco.FaceRecognize.Tests.Contract;

/// <summary>
/// The simulation against the universal contract.
/// </summary>
/// <remarks>
/// <para>
/// It deliberately does <strong>not</strong> inherit <see cref="RealRecognitionContractTests"/>. The
/// simulation always succeeds and never reads its input, so "no face detected" and "corrupt image" have no
/// answer it could give — a subclass would fail every one of those tests, and making them pass would mean
/// teaching the stub to lie more convincingly.
/// </para>
/// <para>
/// This is the stub being honestly excluded from cases it was designed not to have, not the suite being bent
/// to accommodate it. What it <em>can</em> honour — result shape, provider identity, cancellation, who stamps
/// the duration, determinism — it honours here, on every build, with no models required.
/// </para>
/// </remarks>
public class SimulationContractTests : FaceComparisonProviderContractTests
{
    protected override IFaceComparisonProvider CreateProvider() => new SimulationFaceComparisonProvider();
}
