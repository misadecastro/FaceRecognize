# Phase 0 Research: Initial Library Skeleton

**Feature**: `001-library-skeleton` | **Date**: 2026-07-15

The Technical Context had no NEEDS CLARIFICATION markers left after `/speckit.specify` — net8.0 is
pinned by the constitution and the two open scope questions were resolved by user decision. This
document therefore records the design decisions the skeleton forces us to make now, because each one
becomes expensive to reverse once consumers exist.

---

## D1: The simulated provider ships as `Simulation`, not as `AuraFace`

**Decision**: The provider package is `Demarco.FaceRecognize.Simulation`, and it reports its provider
identity as `"simulation"`. The name `Demarco.FaceRecognize.AuraFace` is reserved, unused, for the
first package that performs real AuraFace recognition.

**Rationale**: FR-014 requires the simulation to be impossible to mistake for real recognition. A
package named `.AuraFace` that always returns 87.5% is exactly the thing that ends up in a production
`csproj` and is believed. The name is the cheapest and most durable warning we can ship. It also keeps
the eventual real package free to take the obvious name without a rename or a major version bump.

**Alternatives considered**:
- `Demarco.FaceRecognize.AuraFace` with a stub inside — rejected: squats the name real recognition
  will want, and the warning lives only in a doc comment nobody reads at 2am.
- `AuraFaceProvider` class inside the core — rejected: violates Principle I (core must not reference or
  name a specific backend) and the constitution's package layout section.

---

## D2: Two interfaces — `IFaceComparer` for consumers, `IFaceComparisonProvider` for backends

**Decision**: Consumers inject `IFaceComparer`. Backends implement `IFaceComparisonProvider`. The core
ships one concrete `FaceComparer` that wraps the registered provider and owns argument guards, timing,
provider stamping, and logging.

**Rationale**: FR-015 requires every comparison to log provider, outcome, reason code, and duration;
FR-016 forbids leaking image bytes. If providers implement the consumer-facing interface directly, then
every provider re-implements timing and logging, and every provider is one careless log line away from
breaking FR-016. Centralising it means a new provider author cannot get it wrong, and it gives the core
an actual reason to exist beyond holding contracts. It costs one small class.

**Alternatives considered**:
- Single `IFaceComparer` implemented directly by providers — rejected: duplicates cross-cutting concerns
  into every provider and makes FR-015/FR-016 a matter of provider discipline rather than structure.
  This is the simpler option and was seriously considered given the skeleton-only scope; it was rejected
  because the cost of the extra class is one file today, while the cost of retrofitting it later is a
  breaking change to every provider.
- A DI decorator chain around a single interface — rejected: more machinery than a direct wrapper, and
  needs container features that direct construction (FR-018) does not have.

---

## D3: Failure reasons are an enum

**Decision**: `FaceComparisonFailureReason` is an enum. Consumers are documented as required to handle
unrecognised values.

**Rationale**: Idiomatic in .NET, cheap, and adding a member is a source-compatible MINOR change as
Principle V requires. C# enums can legally hold values outside the declared set, so unknown future codes
remain representable and FR-010 holds.

**Trade-off accepted**: a consumer's `switch` expression without a discard arm will throw when a future
code arrives. This is a documentation obligation (FR-010), not a structural guarantee. A closed
string-keyed struct would make it structural but costs more than a skeleton should spend.

**Alternatives considered**:
- `readonly record struct` wrapping a string with well-known statics — rejected for now: more surface,
  more ceremony, and reversible later only at MAJOR cost. Revisit if consumers report the switch problem.
- Raw `string` codes — rejected: no discoverability, no compiler help, invites typos.

---

## D4: Images enter as `Stream`

**Decision**: `CompareAsync(Stream firstImage, Stream secondImage, CancellationToken)`. The library never
takes a file path.

**Rationale**: FR-001 forbids requiring files on disk. `Stream` is the lowest common denominator every
source (upload, blob, byte array, file) can produce, and `IFormFile.OpenReadStream()` makes the web
harness trivial. Ownership rule: the caller owns the streams; the library does not dispose them.

**Alternatives considered**:
- A `FaceImage` wrapper type — rejected for the skeleton: adds a type that carries nothing yet. It can be
  introduced later as an overload without breaking the `Stream` signature.
- `byte[]` — rejected: forces callers to buffer whole images in memory, and rules out streaming backends.

---

## D5: The fixed similarity percentage is `87.5`

**Decision**: The simulation always returns exactly `87.5`.

**Rationale**: FR-012/FR-013 require one fixed documented value. 87.5 is plausible enough to look right in
a demo yet has a decimal place, which forces the web harness and any consumer formatting to handle
non-integer percentages from day one — a real backend will certainly return them. A value like `100` or
`0` would let formatting bugs hide until the real provider lands.

---

## D6: The web harness is ASP.NET Core Razor Pages

**Decision**: One Razor Page with a two-file upload form, posting to itself and rendering the result
server-side. No JavaScript, no API layer, no client framework.

**Rationale**: SC-001 gives a newcomer 10 minutes from checkout to a result in the browser. Razor Pages
renders the outcome with no fetch code, no JSON contract, and no build step beyond `dotnet run`. The
harness exists to exercise the library (FR-024), so every layer it adds is a layer that can fail for
reasons unrelated to the library.

**Alternatives considered**:
- Minimal API + static HTML + fetch — rejected: introduces a JSON contract that is not the library's
  contract, giving us a second thing to keep in sync for no gain.
- Minimal API + Swagger only — rejected: SC-001 asks for a result displayed in a browser by a person, and
  a Swagger form for two file uploads is a poor demo.
- Blazor — rejected: far more machinery than a two-field form justifies.

---

## D7: Tests use xUnit

**Decision**: xUnit, one test project.

**Rationale**: The default for new .NET libraries, first-class `async` support, and the framework the
`dotnet new` templates ship. No project constraint argues for anything else.

**Alternatives considered**: NUnit and MSTest — both viable, neither better here; picking the ecosystem
default reduces onboarding friction (SC-001).

---

## D8: Logging via `Microsoft.Extensions.Logging.Abstractions`, no-op by default

**Decision**: `FaceComparer` takes an optional `ILogger<FaceComparer>`, defaulting to
`NullLogger<FaceComparer>.Instance` when none is supplied.

**Rationale**: Principle IV forbids depending on a logging implementation and Principle V requires the
library to work with no logger supplied. The abstractions package is the constitution's named choice and
carries no implementation.

---

## Deferred deliberately

- **Shared provider contract suite and image fixtures** (Principle III) — deferred to the first real
  backend, per the accepted deviation in the spec. The simulation cannot fail, so a suite asserting
  failure behaviour would have nothing to run against.
- **Image format validation** — the simulation does not decode images; this is a real-backend concern.
- **Performance targets** — measuring a stub tells us nothing about the eventual system.
