# Demarco.FaceRecognize Development Guidelines

Auto-generated from all feature plans. Last updated: 2026-07-16

## Active Technologies
- C# 12 on .NET 8 (`net8.0`, pinned by Constitution v1.0.1) + `Microsoft.ML.OnnxRuntime` (MIT) for inference; `SkiaSharp` (MIT) for decode and (002-auraface-provider)
- N/A. Images and embeddings are transient; the model files are read-only inputs the consumer owns. (002-auraface-provider)
- C# 12 on .NET 8 (`net8.0`, pinned by Constitution v1.0.1) + `AWSSDK.Rekognition` (Apache 2.0) in the provider package only. No image library — (003-rekognition-provider)
- N/A. Images are transient and forwarded to a third party; nothing is persisted locally. (003-rekognition-provider)

- C# 12 on .NET 8 (`net8.0`, pinned by Constitution v1.0.1) + Core — `Microsoft.Extensions.Logging.Abstractions`, (001-library-skeleton)

## Project Structure

```text
backend/
frontend/
tests/
```

## Commands

# Add commands for C# 12 on .NET 8 (`net8.0`, pinned by Constitution v1.0.1)

## Code Style

C# 12 on .NET 8 (`net8.0`, pinned by Constitution v1.0.1): Follow standard conventions

## Recent Changes
- 003-rekognition-provider: Added C# 12 on .NET 8 (`net8.0`, pinned by Constitution v1.0.1) + `AWSSDK.Rekognition` (Apache 2.0) in the provider package only. No image library —
- 002-auraface-provider: Added C# 12 on .NET 8 (`net8.0`, pinned by Constitution v1.0.1) + `Microsoft.ML.OnnxRuntime` (MIT) for inference; `SkiaSharp` (MIT) for decode and

- 001-library-skeleton: Added C# 12 on .NET 8 (`net8.0`, pinned by Constitution v1.0.1) + Core — `Microsoft.Extensions.Logging.Abstractions`,

<!-- MANUAL ADDITIONS START -->
<!-- MANUAL ADDITIONS END -->
