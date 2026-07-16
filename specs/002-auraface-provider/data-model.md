# Phase 1 Data Model: Real Face Recognition via AuraFace

**Feature**: `002-auraface-provider` | **Date**: 2026-07-15

Nothing is persisted. The types below are the pipeline's internal stages plus the one options type that
crosses the public boundary. The result contract itself is unchanged from feature 001 — that is the point.

---

## AuraFaceOptions *(public)*

The only new public data. Everything else here is internal.

| Field | Type | Required | Notes |
|-------|------|----------|-------|
| `ModelDirectory` | `string` | **yes** | Where the consumer put the model files. Never guessed, never probed, never downloaded (D7). |
| `DetectionScoreThreshold` | `float` | no, default `0.5` | Below this, a candidate is not a face. |

**Validation, at startup, in this order** — the order matters because each case has a different fix, and
collapsing them into "it didn't work" is what the spec forbids (FR-015):

1. `ModelDirectory` null/empty → *which setting to set*
2. Directory does not exist → *the path we looked at*
3. A required file is missing → *which file, and where to get it*
4. A file exists but will not load → *corrupt or wrong file*, distinct from missing

Case 4 is proven by loading, not inspecting. We must load anyway (D6), so validation is the load.

**Deliberately absent**: no checksum. The spec accepted that a same-shaped ArcFace substitute would load and
score differently in silence; verifying 261 MB at every boot costs more than it protects.

---

## AuraFaceModelFiles *(internal)*

| Constant | File | Size | Purpose |
|----------|------|------|---------|
| `Detector` | `scrfd_10g_bnkps.onnx` | 16.9 MB | Detection + 5 keypoints |
| `Recognizer` | `glintr100.onnx` | 261 MB | The AuraFace embedding model |

**Only these two.** `1k3d68.onnx` (144 MB), `2d106det.onnx`, and `genderage.onnx` are in the AuraFace release
and are not used (D5). Validation must not demand files we never load — a consumer who downloaded only what we
documented must not be told something is missing.

**The name is a lie and the code must say so**: `glintr100.onnx` contains AuraFace weights. fal.ai kept
`antelopev2`'s filenames so AuraFace drops in without config changes. Anyone auditing this later reads
"glint" and concludes we shipped the wrong model unless the constant is commented.

---

## DetectedFace *(internal)*

Output of detection, input to alignment.

| Field | Type | Notes |
|-------|------|-------|
| `Box` | `SKRect` | In **original image** coordinates, un-letterboxed |
| `Score` | `float` | Detector confidence |
| `Landmarks` | `SKPoint[5]` | Left eye, right eye, nose, left mouth, right mouth — **this order**, in original image coordinates |

**Invariants**:

1. Landmarks are always exactly 5, always in that order. The Umeyama solve maps them positionally onto the
   ArcFace reference; a swapped pair produces a rotated alignment and quietly degraded embeddings rather than
   an error.
2. Coordinates are in original image space, not letterboxed 640×640 space. Mixing the two is the single
   easiest way to break this feature without breaking a test — the boxes stay face-shaped either way.

**Count decides the outcome** (FR-005, FR-006):

| Faces found | Result |
|-------------|--------|
| 0 in image 1 | `NoFaceDetectedInFirstImage` |
| 0 in image 2 | `NoFaceDetectedInSecondImage` |
| >1 in either | `MultipleFacesDetected` — never "pick the biggest", which would be guessing intent |
| exactly 1 in both | proceed |

---

## Embedding *(internal)*

`float[512]`, L2-normalised, from `glintr100`.

**This is biometric data.** It never appears in a log, never touches disk, never leaves the process, and is
not held after the comparison returns (FR-019, FR-020). An embedding is not less sensitive than the photo it
came from — it is more portable.

L2-normalisation is not a tidy-up: it makes the dot product exactly the cosine, which is what ArcFace's
objective optimises.

---

## Similarity mapping

```text
cosine  = dot(embeddingA, embeddingB)        // both unit-length, so this is the cosine
percent = max(cosine, 0) * 100
```

| Input | Output | And |
|-------|--------|-----|
| cosine ≤ 0 | `0` | `IsSuccess == true` |
| cosine = 1 | `100` | `IsSuccess == true` |

**The zero row is the trap.** "These faces are completely dissimilar" is a *successful analysis*. Returning a
failure there would be the most natural mistake in this feature and would break Principle II — hence FR-004b
asserting it explicitly.

Monotonic, documented, and not a probability. The clamp makes strangers read low instead of near 50%; it
calibrates nothing (FR-004a).

---

## Pipeline stages

```text
Stream → decode ─────────────► SKBitmap        │ fails ⇒ InvalidImage (not an exception)
       → letterbox 640×640 ──► tensor          │ (pixel − 127.5) / 128.0
       → SCRFD ──────────────► candidates      │ 9 outputs: [score, bbox, kps] × strides 8/16/32
       → decode + NMS ───────► DetectedFace[]  │ distances × stride from anchor centres; IoU 0.4
       → un-letterbox ───────► original coords │ ← forget this and everything still "works"
       → count ──────────────► 0 / >1 ⇒ failure result
       → Umeyama + warp ─────► 112×112 crop    │ similarity transform, not affine
       → glintr100 ──────────► float[512]      │ (pixel − 127.5) / 127.5, then L2-normalise
       → cosine, clamp ──────► 0–100
```

**Two normalisations, two constants**: the detector divides by `128.0`, the recogniser by `127.5`. This looks
like a typo and is not — the two models were trained by different pipelines. Expect a future reader to
"fix" it.

**Where this fails silently**: un-letterboxing and landmark ordering. Both produce plausible output when
wrong. The only signal is same-person and different-person pairs failing to separate (SC-001, SC-008a).

---

## Lifetimes

Feature 001's data model said "a future provider holding a loaded model or an SDK client may need different
lifetime and disposal — that is a per-provider decision it must document". This is that provider.

| Type | Lifetime | Why |
|------|----------|-----|
| `AuraFaceComparisonProvider` | Singleton, `IDisposable` | Owns 278 MB of native sessions. Loading per call would be absurd; the container disposes it. |
| `InferenceSession` ×2 | Owned by the provider, loaded once | `Run` is thread-safe, so no locking around inference. |
| Tensors, bitmaps, crops | Per-call locals, disposed | The only mutable state, and it never escapes the call. |

The provider is thread-safe by holding nothing mutable across calls. Feature 001's core needs no change to
accommodate any of this — the container's disposal of a singleton is enough, which is the first real evidence
that the abstraction survives a backend with native resources.
