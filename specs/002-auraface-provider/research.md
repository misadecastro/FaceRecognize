# Phase 0 Research: Real Face Recognition via AuraFace

**Feature**: `002-auraface-provider` | **Date**: 2026-07-15

Feature 001 had almost nothing to research — it was a stub. This one is the opposite: AuraFace ships models,
not code, and the Python tooling that normally surrounds them does not exist for .NET. Most of what follows
is deciding what we build versus what we take.

---

## D1: Image decoding and warping uses SkiaSharp, not ImageSharp

**Decision**: `SkiaSharp` (MIT) for decoding, resizing, and the affine warp used in alignment.

**Rationale**: This is a licensing decision more than a technical one. ImageSharp is the obvious .NET choice
and is pure-managed, but it ships under the Six Labors Split License: Apache 2.0 only if the consumer is
open-source, a transitive consumer, a non-profit, or a for-profit under **1M USD annual gross revenue**.
Above that, a direct package dependency needs a paid commercial licence.

That threshold is exactly the trap this project already decided to avoid. AuraFace's entire reason to exist
is that the original ArcFace weights are non-commercial and AuraFace is Apache 2.0 — the model was chosen
*for* its commercial usability. Introducing an image library with a revenue-gated licence would reintroduce,
one layer down, the constraint the model choice removed. SkiaSharp is MIT with no threshold and no question
to answer.

SkiaSharp also does the warp natively: alignment needs a similarity transform applied to an image, which is
`SKCanvas.SetMatrix` + `DrawBitmap` rather than hand-rolled resampling.

**Cost accepted**: SkiaSharp carries per-RID native binaries. That would matter if it were the first native
dependency, but ONNX Runtime already is — the deployment story does not get worse.

**Alternatives considered**:
- **ImageSharp** — rejected on licence, not merit. Reconsider only if the library is published under an
  open-source licence, which would make ImageSharp Apache 2.0 for us. Note the repository currently has **no
  LICENSE file at all**, so this is not currently a question we can answer in ImageSharp's favour.
- **OpenCvSharp** — the reference C# SCRFD implementations use it, so it would shorten D2. Rejected: it drags
  in the whole of OpenCV (~40 MB+ native per RID) to decode a JPEG and warp a 112×112 crop. Enormous surface
  for what we use.
- **Magick.NET** — same objection, larger.

---

## D2: The SCRFD pipeline is implemented here, not taken from a package

**Decision**: Implement detection post-processing in C# against the reference implementation
(`insightface/detection/scrfd/tools/scrfd.py`).

**Rationale**: Existing .NET face packages (FaceONNX, ViewFaceCore) bundle their *own* models and are built
around them. We need these specific AuraFace weights; adopting a package would mean fighting it to inject
foreign models, and inheriting its abstractions on top of ours. The post-processing itself is well-defined
and small — the difficulty is precision, not volume.

**What has to be built** (each step is a place to be subtly wrong):

| Step | Detail |
|------|--------|
| Preprocess | Letterbox to 640×640 preserving aspect, RGB, `(pixel - 127.5) / 128.0`, NCHW |
| Inference | 9 outputs: `[score, bbox, kps]` × strides `[8, 16, 32]` |
| Anchors | 2 per location per stride; centres cached per input size |
| Decode boxes | `distance2bbox` — outputs are distances from anchor centre, scaled by stride |
| Decode landmarks | `distance2kps` — 5 points, same scheme |
| Filter | Score threshold, then greedy NMS at IoU 0.4 |
| Un-letterbox | Map coordinates back to original image space |

**The trap**: the decoded outputs are *distances scaled by stride*, and the boxes and keypoints use the same
scheme. Getting the stride multiplication or the letterbox offset wrong produces detections that look
plausible — faces are found, boxes are roughly face-shaped — but landmarks land slightly off, alignment
skews, and embeddings degrade quietly. It fails as *reduced accuracy*, not as an exception. This is why
SC-001's clean separation between same-person and different-person pairs is the real acceptance test for
this decision: a subtly broken pipeline still detects faces and still returns numbers.

**Alternatives considered**:
- **FaceONNX / ViewFaceCore** — rejected: model-coupled, and we would be importing an abstraction to hide
  behind our own.
- **Python sidecar running InsightFace** — rejected outright: FR-016 forbids requiring a Python toolchain,
  and shipping a process boundary and an interpreter to a .NET consumer would be a worse product than the
  work it saves.

---

## D3: Alignment is a 5-point Umeyama similarity transform to the ArcFace reference

**Decision**: Compute a similarity transform (rotation + uniform scale + translation, via Umeyama) from the
detector's 5 landmarks onto ArcFace's canonical 112×112 reference points, and warp.

**Rationale**: Non-negotiable, not a preference. `glintr100` was trained on faces aligned exactly this way;
feeding it a plain crop produces embeddings from a distribution it never saw. The reference points are fixed
constants from InsightFace (`arcface_dst`):

```text
(38.2946, 51.6963)  (73.5318, 51.5014)  (56.0252, 71.7366)  (41.5493, 92.3655)  (70.7299, 92.2041)
```

A *similarity* transform specifically — not affine. Affine has 6 degrees of freedom and would shear the face
to force a landmark fit; similarity has 4 and preserves shape, which is what the training pipeline used.

**Alternatives considered**:
- **Crop the bounding box and resize** — rejected: no rotation correction, no canonical eye position. Cheap,
  and quietly wrong for any face that is not upright and frontal.
- **Full affine via least squares** — rejected: shears. Matches landmarks better and embeddings worse.

---

## D4: Recognition — glintr100 at 112×112, L2-normalised, cosine, clamped

**Decision**: Feed the aligned 112×112 RGB crop, normalised `(pixel - 127.5) / 127.5`, to `glintr100.onnx`.
Take the 512-d output, L2-normalise it, take the dot product of the two, clamp at 0, multiply by 100.

**Rationale**: This is the mapping the spec fixed in FR-004. L2-normalising makes the dot product exactly the
cosine, which is what ArcFace's training objective optimises.

**Naming trap worth recording**: the AuraFace recognition model is the file named **`glintr100.onnx`**. That
is not a leftover from another model — fal.ai kept `antelopev2`'s filenames deliberately so AuraFace is a
drop-in replacement. The file name says glint; the weights are AuraFace. Anyone auditing this later will
otherwise conclude we shipped the wrong model.

**Note on preprocessing**: the detector uses `/128.0` and the recogniser `/127.5`. That asymmetry is real,
comes from the two training pipelines, and looks like a typo. It is not.

---

## D5: Only two of the seven model files are used

**Decision**: Require `scrfd_10g_bnkps.onnx` (16.9 MB) and `glintr100.onnx` (261 MB). Ignore `1k3d68.onnx`
(144 MB), `2d106det.onnx`, and `genderage.onnx`.

**Rationale**: This library compares two faces. 3D landmarks, dense 106-point landmarks, and gender/age
estimation serve none of it, and `1k3d68` alone is 144 MB the consumer would download for nothing. The
`bnkps` detector variant already emits the 5 keypoints alignment needs.

**Consequence**: the documented download is ~278 MB of the 428 MB release, and validation must not demand
files we never load.

---

## D6: One `InferenceSession` per model, singleton, explicitly disposable

**Decision**: Load both models once at construction. `InferenceSession.Run` is thread-safe, so the provider is
registered as a singleton and shared across concurrent comparisons. The provider implements `IDisposable`.

**Rationale**: 261 MB of weights must be loaded once, not per comparison — this is the single largest
performance and memory decision in the feature, and getting it wrong is not subtle. ORT's `Run` is documented
thread-safe, so a singleton needs no locking around inference.

**What this changes from feature 001**: the simulation was stateless and disposal was moot. This provider owns
native resources, so the lifetime table in feature 001's data model — which said "a future provider holding a
loaded model may need different lifetime and disposal" — is exactly this case arriving. The DI registration
must let the container own disposal.

**Per-call state**: tensors and crops are per-call locals. Nothing mutable is shared beyond the sessions.

---

## D7: Model location is explicit configuration, validated at startup

**Decision**: `AuraFaceOptions.ModelDirectory` is required. Registration validates that the directory exists
and that both required files are present and loadable, and throws there.

**Rationale**: FR-013/FR-014, and the spec's line that a missing model is misconfiguration rather than an
analysis outcome. Validation must distinguish four cases with different fixes — unconfigured, directory
missing, a specific file missing, file present but unloadable — because "it didn't work" is what a user can
already see.

**Deliberately not doing**: no filesystem probing of conventional locations, no environment-variable fallback,
no download. Per Q1 → A, where the models live is stated, never guessed. Also no checksum: the spec accepted
that a same-shaped substitute would load and silently score differently.

**Loadability is proven by loading**, at startup, once — which we need to do anyway. Failing here costs the
consumer seconds at boot and saves them a mystery later.

---

## D8: Test fixtures are NASA public-domain astronaut portraits

**Decision**: Source same-person and different-person pairs from NASA astronaut photography.

**Rationale**: The constitution requires committed fixtures cleared for redistribution and forbids real
customer or employee biometric data. NASA imagery is public domain as a US federal work, high-resolution,
frontal, well-lit, and — critically — the same astronaut is photographed multiple times across years, which
is exactly a same-person pair.

**Alternatives considered**:
- **Historical public-domain portraits** (19th-century figures) — attractive on licensing, rejected on
  fitness: period photographic processes, plate grain, and unusual poses are far outside AuraFace's training
  distribution. SC-001 demands clean separation, and fixtures that fail for reasons unrelated to our code
  would make a green suite meaningless and a red one uninformative.
- **Synthetic GAN faces** — licence provenance for generated-face datasets is muddier than it first appears,
  and same-person pairs are hard to produce honestly.
- **Team photographs** — forbidden by the constitution, and rightly.

**Fixture set needed**: two photos of astronaut A, one of astronaut B, a landscape (no face), a crew photo
(multiple faces), a truncated JPEG (invalid), and a zero-byte file (empty).

---

## D9: Model-dependent tests are trait-gated and skipped by default

**Decision**: Tests requiring the 278 MB of models carry an xUnit trait and are excluded from the default run.
`dotnet test` on a fresh clone stays green and offline.

**Rationale**: Constitution Principle III requires the default build to need no network, and SC-005 requires it
to pass with no models present. Nobody should have to download 278 MB to run the contract tests for the
simulation.

**The honest cost**: the tests that prove this feature actually works are the ones that do not run by default.
That is a real gap, mitigated by making the gated suite trivially runnable (one documented command) and by
CI — but a plan that pretended otherwise would be lying. The shared contract suite (FR-023) is written so it
runs against *any* provider, so the simulation exercises its structure on every build even while AuraFace
exercises its substance only when models are present.

---

## D10: The shared contract suite lands here (Principle III deviation expires)

**Decision**: Build `FaceComparisonProviderContractTests` as an abstract xUnit base class that any provider
can be run through, covering: same person, different people, no face in first, no face in second, multiple
faces, corrupt input, empty input.

**Rationale**: FR-023–FR-027 discharge the deviation feature 001 recorded. The suite is written against
`IFaceComparisonProvider`, so a future Amazon Rekognition provider inherits it by subclassing.

**The complication feature 001 created**: the simulation cannot pass this suite — it always succeeds and
never inspects input. Resolution: the suite declares its expectations per case, and the simulation runs only
the subset it can meaningfully answer, explicitly marked. This is not the suite bending to accommodate a stub
— it is the stub being honestly excluded from cases it was designed not to have. AuraFace runs all of it.

---

## Open risk carried into implementation

**The pipeline can be wrong without failing.** D2's decoding and D3's alignment both degrade silently when
subtly incorrect: faces are still detected, embeddings are still produced, percentages are still returned.
Only the *separation* between same-person and different-person pairs reveals it. SC-001 and SC-008a are
therefore not routine acceptance criteria — they are the only detector we have for the most likely defect in
this feature, and they should be run early, against real fixtures, rather than at the end.
