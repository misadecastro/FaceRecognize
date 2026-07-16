# Demarco.FaceRecognize.Simulation

**A fake. It performs no face recognition.**

`SimulationFaceComparisonProvider` always returns success with a similarity of exactly **87.5%**, no matter
what you give it. It does not read, decode, or look at the images at all. Two photographs of different
people score 87.5%. So do two photographs of a cat, or two empty files.

## Why you would want that

So that consumer code can be written, tested, and demonstrated before a real recognition backend exists.
The contract it implements is the real one, so code written against this provider keeps working unchanged
when a real backend replaces it.

## Why you would not

Never register it anywhere a result is trusted. It cannot tell you anything about the faces in your images,
because it never looks at them.

```csharp
services.AddFaceRecognize().AddSimulationProvider(); // development and demos only
```

The provider reports its name as `"simulation"` — in every result and every log entry — precisely so that a
result from it can never be mistaken for real recognition.

## Backend version verified against

**None.** No recognition backend is used, so there is no version, model, or SDK to record. This section
exists because the project constitution requires every provider to state what it was verified against, and
the honest answer here is "nothing" rather than a blank.

## What it does honour

- **Cancellation.** Even with no work to interrupt, so consumers can rely on it before a real backend lands.
- **Determinism.** The same value every call, every process, every input.
- **The contract.** Results come back through the same type and the same rules as any other provider.

## Limitations that are not bugs

- It never fails, so no `FaceComparisonFailureReason` is reachable through it. Write your failure handling
  anyway — a real backend will produce them.
- It ignores image format entirely. Format validation arrives with the first backend that decodes images.
