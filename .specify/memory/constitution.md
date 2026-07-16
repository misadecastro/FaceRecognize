<!--
Sync Impact Report
==================
Version change: 1.0.0 → 1.0.1
Bump rationale: PATCH. Clarifies the previously open-ended target framework constraint by
pinning it to net8.0. No principle added, removed, or redefined; this resolves a slot that
was deliberately left vague at ratification.

Modified sections (1.0.1):
  - Technology & Platform Constraints → target framework pinned to net8.0 for core and
    provider packages; raising it now requires an amendment.

Prior report — 1.0.0 (initial ratification)
-------------------------------------------
Version change: (unversioned template) → 1.0.0
Bump rationale: Initial ratification. All placeholder tokens replaced with concrete,
testable governance for the Demarco.FaceRecognize .NET library.

Modified principles:
  - [PRINCIPLE_1_NAME] → I. Provider-Agnostic Core (NON-NEGOTIABLE)
  - [PRINCIPLE_2_NAME] → II. Result-Based Contract, Not Exceptions
  - [PRINCIPLE_3_NAME] → III. Test-First with Real Image Fixtures (NON-NEGOTIABLE)
  - [PRINCIPLE_4_NAME] → IV. Library-First & Host-Agnostic
  - [PRINCIPLE_5_NAME] → V. Observability & Semantic Versioning

Added sections:
  - [SECTION_2_NAME] → Technology & Platform Constraints
  - [SECTION_3_NAME] → Development Workflow & Quality Gates

Removed sections: none

Templates requiring updates:
  ✅ .specify/templates/plan-template.md — "Constitution Check" gate is generic
     ("[Gates determined based on constitution file]"); no edit required.
  ✅ .specify/templates/spec-template.md — no constitution-mandated sections added
     or removed; no edit required.
  ✅ .specify/templates/tasks-template.md — existing phases already cover the
     principle-driven task types (tests, logging, versioning); no edit required.
  ✅ .specify/templates/commands/*.md — directory does not exist in this repo; N/A.
  ✅ Runtime guidance docs (README.md, docs/quickstart.md) — do not exist yet; N/A.

Follow-up TODOs: none. RATIFICATION_DATE set to the date of this initial adoption.
-->

# Demarco.FaceRecognize Constitution

## Core Principles

### I. Provider-Agnostic Core (NON-NEGOTIABLE)

The public API MUST NOT expose any type, enum, exception, configuration key, or
transitive dependency that originates from a specific recognition backend. AuraFace is
the first implementation, not the design. Every backend (AuraFace, Amazon Rekognition,
Azure Face, a future local ONNX model) MUST sit behind the same core abstraction and be
selectable without recompiling or modifying consumer code.

Rules:

- The core package MUST define the comparison abstraction and MUST NOT reference any
  provider SDK. Each provider ships as a separate package that depends on core.
- Adding a new provider MUST require zero edits to the core package. If it does not, the
  abstraction is wrong and MUST be fixed before the provider is merged.
- Provider selection MUST happen through dependency injection registration or explicit
  construction — never through compile-time symbols, static singletons, or environment
  sniffing inside the core.
- Provider-specific tuning (thresholds, regions, credentials, model paths) MUST be
  carried in provider-owned options types, not in the shared contract.

Rationale: The stated business requirement is that swapping AuraFace for Amazon
Rekognition is easy. That is only true if the leak is prevented from day one; every
provider detail that reaches the public surface becomes a breaking change later.

### II. Result-Based Contract, Not Exceptions

A comparison MUST return a result object stating (a) whether the analysis succeeded and
(b) the similarity percentage between the detected faces. Expected analytical outcomes
MUST NOT be signalled by throwing.

Rules:

- Expected failures — no face detected in either image, multiple faces where one is
  required, unreadable or unsupported image, provider rejected the request — MUST be
  returned as an unsuccessful result carrying a stable, machine-readable failure reason
  code plus a human-readable message.
- Similarity MUST be reported on one documented, provider-independent scale (percentage,
  0–100). Providers that return other scales MUST normalize into it, and the mapping MUST
  be documented and unit-tested.
- Similarity MUST only be populated when the analysis succeeded. An unsuccessful result
  MUST NOT carry a default or fabricated score such as 0.
- Exceptions are reserved for programmer error (null arguments, misconfiguration at
  registration time) and genuinely exceptional infrastructure faults.
- The library MUST NOT decide whether two faces "are the same person". It reports the
  percentage; match thresholds belong to the caller.

Rationale: Callers integrate this into business flows where "no face found" is a normal
branch, not a crash. A uniform result shape also keeps provider swaps invisible.

### III. Test-First with Real Image Fixtures (NON-NEGOTIABLE)

Tests are written before implementation, MUST fail first, and MUST then pass unchanged.

Rules:

- Every provider MUST pass the same shared contract test suite, executed against the
  abstraction rather than the concrete type. A provider is not "done" until it is green
  on that suite.
- The contract suite MUST cover, at minimum: same-person pair, different-person pair, no
  face in image A, no face in image B, corrupted or non-image input, and empty input.
- Fixture images MUST be committed to the repository and MUST NOT depend on network
  access at test time. Fixtures MUST be synthetic, public-domain, or otherwise cleared
  for redistribution — never real customer or employee biometric data.
- Tests that require a paid or networked backend (e.g., Amazon Rekognition) MUST be
  isolated behind an explicit category/trait, MUST be skipped by default, and MUST NOT
  gate the default build.
- Assertions on similarity MUST use documented tolerance ranges, never exact float
  equality.

Rationale: Face recognition output is probabilistic and provider-dependent. A shared,
executable contract is the only way to prove that swapping providers preserves behavior.

### IV. Library-First & Host-Agnostic

This is a library consumed by .NET applications. It MUST behave like one.

Rules:

- The core MUST NOT depend on ASP.NET Core, any web host, any UI framework, or any
  logging implementation — abstractions only.
- No static mutable state and no hidden global configuration. All state MUST be reachable
  from the constructed instance or its injected options.
- Public entry points MUST be usable both via `IServiceCollection` registration and via
  direct construction (`new`), so consumers without a DI container are not blocked.
- Public asynchronous methods MUST be async end-to-end, MUST accept a
  `CancellationToken`, and MUST NOT block on synchronous waits internally.
- Types that own unmanaged or model resources MUST implement disposal correctly and MUST
  document expected instance lifetime (per-call, scoped, or singleton).
- Input MUST be accepted in at least a stream-based form; the library MUST NOT require
  callers to have files on disk.

Rationale: A recognition library gets embedded in APIs, workers, and desktop apps alike.
Any host assumption baked in here becomes a blocker for a consumer we cannot foresee.

### V. Observability & Semantic Versioning

Consumers MUST be able to diagnose a failed analysis without a debugger, and MUST be able
to upgrade with confidence.

Rules:

- The library MUST log through `Microsoft.Extensions.Logging.Abstractions` and MUST
  function normally when no logger is supplied.
- Logs MUST be structured and MUST record, per comparison: provider name, outcome, failure
  reason code when unsuccessful, and elapsed duration.
- Logs and exception messages MUST NEVER contain image bytes, embeddings, face vectors,
  or credentials. Biometric payloads MUST NOT be written to disk or telemetry by the
  library.
- Releases MUST follow SemVer (MAJOR.MINOR.PATCH). Any change to the public abstraction,
  the result shape, the similarity scale, or an existing failure reason code is MAJOR.
- New failure reason codes are MINOR; consumers MUST be able to handle unknown codes, and
  this expectation MUST be documented.
- Every provider package MUST document, in the repository, which backend version or model
  it was verified against.

Rationale: Biometric data is sensitive and recognition failures are opaque by nature.
Structured, payload-free logging and honest versioning are what make the library
supportable in production.

## Technology & Platform Constraints

- **Target framework**: The core library MUST target `net8.0`. Provider packages MUST
  target `net8.0` as well; a provider MAY additionally multi-target when a backend SDK
  requires it, and MUST state that constraint in its package metadata. Raising the target
  framework is a MAJOR change under Principle V and requires an amendment to this section.
- **Language**: C#, nullable reference types enabled, warnings-as-errors on the core and
  provider projects.
- **Package layout**: One core package holding the abstraction and shared result types;
  one package per provider. The default AuraFace provider MUST be a separate package from
  the core.
- **Credentials**: Provider credentials MUST be supplied by the consumer through options
  or the provider SDK's own credential chain. The library MUST NOT read credentials from
  hardcoded paths and MUST NOT persist them.
- **Data handling**: Images MUST be treated as transient. The library MUST NOT cache,
  persist, or transmit images anywhere other than the configured provider required to
  perform the requested comparison.
- **Dependencies**: New third-party dependencies on the core package require explicit
  justification in the PR. The core's dependency list is kept deliberately minimal.

## Development Workflow & Quality Gates

- **Definition of done** for any change: contract tests green, no new warnings, public API
  additions documented with XML doc comments, and the Constitution Check in the plan
  re-verified after design.
- **New provider checklist** (all MUST hold before merge):
  1. Lives in its own package, referencing core only.
  2. Zero modifications to the core package.
  3. Passes the shared contract test suite unmodified.
  4. Normalizes similarity to the documented 0–100 scale, with the mapping unit-tested.
  5. Maps its native errors onto the shared failure reason codes.
  6. Documents the backend version/model verified against.
- **Public API changes** MUST be called out explicitly in the PR description along with the
  SemVer impact. A MAJOR-level change requires a migration note.
- **Complexity** MUST be justified. If a design introduces an abstraction layer, cache, or
  process boundary not required by the current requirements, it is rejected by default;
  record the justification in the plan's Complexity Tracking table if it survives.
- **Reviews** MUST verify compliance with these principles. A reviewer citing a principle
  by number is a blocking comment until resolved or the constitution is amended.

## Governance

This constitution supersedes other practices and conventions in this repository. Where a
tool default, template, or habit conflicts with it, this document wins.

- **Amendments** require a PR that modifies this file, states the version bump and its
  rationale, and updates any dependent template or documentation in the same change.
- **Versioning policy** for this constitution follows semantic versioning:
  - MAJOR — a principle is removed or redefined in a backward-incompatible way.
  - MINOR — a principle or section is added, or existing guidance is materially expanded.
  - PATCH — clarifications, wording, and non-semantic refinements.
- **Compliance review**: every PR and review MUST verify compliance. The Constitution
  Check gate in `.specify/templates/plan-template.md` MUST be evaluated before Phase 0
  research and re-evaluated after Phase 1 design.
- **Violations** are resolved one of two ways: fix the change, or amend the constitution.
  Silent exceptions are not permitted.

**Version**: 1.0.1 | **Ratified**: 2026-07-15 | **Last Amended**: 2026-07-15
