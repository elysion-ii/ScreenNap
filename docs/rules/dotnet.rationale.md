# .NET Standards — Rationale

Reasons for the rules in `dotnet.md`. Each heading below matches the heading of the same
name in `dotnet.md`, and each labeled entry gives the reason for the rule with the same
label there. This file states no obligation of its own: the rules are in `dotnet.md`.

Most rules here are the .NET means of a property a shared rule file states; the reason for
the property itself is in that file's rationale (for example `standard.rationale.md`), and
the entries below give the .NET-specific reason for the means.

## Enforcement Matrix

The matrix tells an AUDIT reader which rules a build or analyzer gate already checks and
which need a person, so manual effort goes where no gate looks. A rule is marked `Enforced`
only when the gate checks all of it, because a partially guarded rule marked `Enforced`
would never be checked by hand; a missing mechanism downgrades a rule to `AUDIT` because
the gate the row relies on is not there.

## FORMAT: Code Formatting

The property is consistent automated formatting (`standard.md` Build Hygiene and Static
Analysis): formatting noise kept out of diffs keeps review on the substance.

- **Single root configuration**: One root `.editorconfig` makes every file follow the same settings; per-file deviations reintroduce exactly the inconsistency the formatter removes.
- **Pass check mode before completion**: `--verify-no-changes` proves the committed code is formatted without changing anything, so it can serve as a gate.

## ANALYZERS: Static Analysis

The property is recommended analysis with zero warnings and centralized prohibited APIs
(`standard.md` Build Hygiene and Static Analysis): defects the analyzers can see fail the
build immediately.

- **Keep gates enabled**: These three properties are what make analyzer findings fail the build; weakening any of them turns every rule into a suggestion.
- **Suppress only at the narrowest permitted scope**: A suppression wider than its diagnostic hides future violations of the same rule elsewhere; a stated current reason lets a later reader judge whether the suppression still applies. A whole project is the narrowest scope only when the diagnostic concerns every file in it, as a naming convention the whole test project follows does.
- **Match suppression scope to the diagnostic target**: A `[SuppressMessage]` on a declaration moves with that declaration when code is refactored, where a line pragma would be left behind or end up covering the wrong code; folder rules suit generated code because regeneration would overwrite anything placed inside it.
- **Keep NuGet vulnerability auditing on**: Restore then reports packages with known vulnerabilities on every build, which is the regular check for known-vulnerable dependencies.
- **No repository-wide suppression or exempted banned APIs**: A global downgrade silences a rule everywhere at once. `BannedSymbols.txt` is enforced by the build, which cannot judge whether a particular call is the legitimate one; suppressing `RS0030` would let any call through under an exemption nobody re-examines, so an API with a legitimate use leaves the list (see `standard.rationale.md`, Centralized prohibited-API enforcement).

## UNUSED: Unreachable Code

The property is that no vestiges of earlier designs remain (`standard.md` Leave No
Vestiges).

- **Delete compiler- and analyzer-reported dead symbols**: Dead locals, members, and parameters make readers analyze code that does nothing; updating callers removes an unused parameter properly instead of leaving a misleading signature.
- **External-signature exemption**: When an interface, delegate, or framework fixes the parameter list, the parameter cannot be removed, so the suppression names the contract that forces it.

## NAMESPACE: Namespaces and Folder Alignment

- **File-scoped namespaces only**: The modern C# form removes one redundant level of indentation from every source file, keeping code and diffs easier to read.
- **Match folder hierarchy**: The namespace then locates the file and the folder names the namespace (`standard.md` Code Organization).

## ORG: Source File Organization

- **One top-level type per `.cs` file**: Every type can be found from file names alone (`standard.md` Code Organization); framework-paired partial files are exempt because the framework requires the pairing.

## ASYNC: Asynchronous Code

The properties are asynchronous I/O and no blocking on asynchronous work (`standard.md`
Synchronous vs Asynchronous).

- **Use async BCL I/O APIs**: The synchronous BCL equivalents block a thread for the whole wait.
- **Never block on tasks**: `.Result`, `.Wait()`, and `.GetAwaiter().GetResult()` deadlock when the awaited continuation needs the blocked thread, as on a UI dispatcher, and exhaust the thread pool under load; the narrow exception covers a synchronous framework contract that cannot deadlock and has no asynchronous alternative.
- **Return completed tasks synchronously without `async`**: An `async` method with no real wait adds a state machine for nothing, and awaiting an already completed task suggests a wait that never happens.
- **Framework `void` event handlers**: A framework that mandates a `void` signature leaves `async void` as the only way to await; an exception escaping an `async void` method crashes the process, so the handler must catch it.

## DEFERRED: Deferred Execution (LINQ)

Because a deferred query runs when it is enumerated, not where it is written, side effects
inside it run unpredictably or repeatedly, and exceptions it throws escape a `try` placed
around its construction.

- **No side effects inside queries**: Side effects in a deferred operator run once per enumeration, possibly never or several times; inside a loop over materialized or streamed data they run exactly once per item.
- **Materialize before re-enumerating**: Each enumeration of a deferred query reruns the whole query, repeating its work and possibly returning different data each time.
- **Catch exceptions at enumeration**: The query throws when it executes, which is at enumeration, so a `try` around its construction catches nothing.

## VISIBILITY: Accessibility Modifiers

The property is minimal visibility (`standard.md` Minimal Visibility): visibility that
matches the real callers.

- **Keep application types `internal`**: Types in an executable project have no callers outside it, so `public` would claim callers that do not exist.
- **Always state explicit modifiers**: An explicit modifier makes visibility a deliberate, reviewable choice; an implicit C# default is easy to overlook in review.
- **Keep members on `internal` types `internal` or narrower**: A `public` member on an `internal` type claims a reach the type does not have; the listed callers are the real requirements for `public`, and binder options that reach non-public members would expose every such member at once.
- **Grant test access via `InternalsVisibleTo`**: Tests reach internal code without widening production declarations, which would invite production code to depend on them.
- **xUnit visibility**: xUnit requires `public` test classes (`xUnit1000`); `internal` test methods can take `internal` application types as `[Theory]` parameters, which a `public` method cannot (`CS0051`).

## VAR: Type Inference

- **Allow `var` only when the exact type is named on the right-hand side**: Readers outside an IDE — in code review, for example — cannot hover to see an inferred type, and misreading `Task<T>`, a deferred sequence, or a numeric width causes real defects; where the type is written on the right-hand side, `var` hides nothing.

## STRING: String Comparison

- **Always pass `StringComparison`**: BCL defaults are inconsistent — `StartsWith`, `EndsWith`, and `IndexOf` default to `CurrentCulture` while `Contains` and `Equals` default to `Ordinal` — so code without an explicit comparison behaves differently on machines with different cultures, silently. Identifiers and paths need ordinal comparison; linguistic matching is a specified choice.

## CANCEL: Cancellation Token Propagation

The property is cancellation propagated end to end (`standard.md` Synchronous vs
Asynchronous).

- **Accept and forward a defaulted `CancellationToken` parameter**: Adding tokens later forces signature changes through every helper and all their callers; a defaulted parameter costs callers nothing today and makes cancellation available everywhere. Passing `CancellationToken.None` inside would silently cut the chain.
- **Permitted omissions**: Completion steps must not be interrupted, and signatures fixed by external contracts cannot take the parameter; forwarding a token from the enclosing context keeps cancellation working where one exists.

## CLOCK: Current Time

- **Read the clock in the shell**: Time passed as an argument lets decision code be tested with any moment, without infrastructure (`standard.md` Functional Core, Imperative Shell); `TimeProvider` is the platform's own abstraction for the cases one argument cannot cover, so no custom clock is needed.

## FILEPATH: File Paths

The property is explicitly anchored, deterministic application paths (`standard.md`
Application-Owned Paths).

- **Anchor application paths in code**: The listed APIs resolve to a base the application controls; the current directory and bare relative strings depend on how the process was started, which is why the two current-directory APIs are banned outright.
- **Avoid hash- or version-keyed settings providers**: `LocalFileSettingsProvider` writes `user.config` into directories keyed by URL and version hashes, so settings disappear on update or relocation and operators cannot find them.

## DESERIALIZE: Safe Deserialization

- **Use concrete-type deserialization only**: `BinaryFormatter` and type-name handling let the payload choose which types are instantiated, which leads to arbitrary code execution (`standard.md` Values Never Become Code); deserializing into static DTO types gives the payload no such choice.

## CONSTANTS: Constants

- **Define constants on owning types**: A constant on its owning type keeps the knowledge with the code that uses it (`standard.md` Named Constants); `static readonly` is needed where `const` cannot hold the type.

## COMMENTS: Code Comments

- **Inline comments vs XML docs**: XML documentation comments exist to generate API documentation for external callers; on internal members they invite boilerplate that restates the code and goes stale, which `standard.md` Code Comments forbids.

## TESTNAME: xUnit Test Naming

- **Name pattern**: The official .NET unit-testing convention puts the target, the condition, and the expected result in the test name, so a failure log shows all three at a glance. `CA1707` flags the underscores the convention requires, so it is suppressed for the test project with that reason.

## REQCOV: Requirement Coverage

- **Tag tests with `[Trait("Requirement", "<ID>")]`**: A trait makes the link machine-readable — `dotnet test --filter "Requirement=<ID>"` runs a requirement's tests — and a comment covers code where an attribute cannot be placed (`testing.md` Requirement Coverage).

## VERSION: Version Management

The property is a single version definition (`standard.md` Version Display).

- **Define `<Version>` solely in `Directory.Build.props`**: A version in an individual project file overrides the shared one and drifts from it; an MSBuild-compatible numeric form is what the toolchain derives assembly versions from.
- **Read displayed version from assembly metadata**: The informational version is derived from `<Version>` at build time, so the displayed value always matches the built artifact.

## OUTPUT: Build Outputs

- **No manual distributables or tracked outputs**: Running `dotnet publish` directly skips the gates the build script runs, and files placed by hand in output directories ship unverified (`standard.md` Build Hygiene and Static Analysis).

## CONFIGFILE: Configuration Files

- **Track `<name>.template.<ext>` (e.g., `appsettings.template.json`)**: .NET developers routinely edit `appsettings.json` locally; tracking a differently named template keeps those local edits from being committed (`configuration.md` Configuration Files in the Repository).

## SERIAL: Sequential Command Execution

- **Never run build-state `dotnet` commands concurrently**: MSBuild does not coordinate concurrent access to `obj` and `bin`, so parallel runs fail with file locks on Windows or hang indefinitely on macOS.

## DB: Database Means

- **Avoid implicit parameter typing (`AddWithValue`)**: `AddWithValue` infers the type and length from each value, causing implicit conversions that disable indexes and a separate cached plan per length (`db.md` Query Shape and Parameters).
- **Handle parameter limits cleanly**: SQL Server and other engines cap the number of parameters per command; table-valued parameters, bulk APIs, and fixed-size chunks keep variable-length input under that cap.
- **Stream large results**: `DbDataReader` and `IAsyncEnumerable<T>` read rows as they arrive instead of materializing the whole result in memory.

## FILEEX: File Exchange and Staging Means

- **Canonical path containment check**: `Path.GetFullPath` resolves `..` segments, and the trailing separator keeps a sibling directory whose name merely starts with the base name from passing; the comparison follows the filesystem's case sensitivity (`file-exchange.md` Path Containment).
- **Explicit strict encodings**: Omitting the encoding picks a platform default, and the default decoders replace invalid bytes silently; a throwing encoding surfaces corrupt input (`file-exchange.md` Encoding and Structured Formats).
- **Stage network file transfers under `Path.GetTempPath()`**: The temporary directory is local and writable, an application-owned prefix or folder makes leftovers identifiable for crash recovery, and `finally` runs the cleanup on every exit path.

## VALUES: Precision, Invariant Formatting, and Temporal Means

- **Exact numeric types and rounding**: `double` and `float` are binary floating point; `decimal` is base 10. `Math.Round` defaults to banker's rounding, which surprises anyone expecting half-up, so the mode is always passed (`values.md` Money and Exact Quantities).
- **Culture-invariant machine formatting**: `Parse`, `TryParse`, and `ToString` use the current culture by default, so machine-facing text changes with the machine's locale (`values.md` Machine-Readable Formatting).
- **Explicit temporal types**: `DateOnly` cannot shift to an adjacent day across time zones, and `DateTimeOffset` or UTC `DateTime` carries the offset an instant needs (`values.md` Time and Dates).

## HTTP: Outbound HTTP Means

- **Reuse pooled clients**: A new `HttpClient` per call exhausts sockets; a pooled connection lifetime lets DNS changes take effect (`remote-calls.md` Connection Reuse).
- **Explicit connection and request timeouts**: `ConnectTimeout` defaults to infinite, and the overall timeout alone does not cover every case, so each layer is bounded explicitly (`remote-calls.md` Timeouts and Cancellation).

## SECURITY: Security Means

- **Cryptographic randomness**: `System.Random` is predictable; `RandomNumberGenerator` is the platform's cryptographically secure generator (`security.md` Passwords and Cryptographic Randomness).

## CLOUD: Cloud Storage and Identity Means

- **Use `DefaultAzureCredential` or provider workload-identity chains**: These chains resolve managed and workload identities without a stored secret, where account keys and shared-key credentials are long-lived secrets that leak (`cloud.md` Short-Lived and Managed Cloud Identities).
- **Scope SAS and pre-signed URL builders cleanly**: Narrow permissions and short expiry limit what a leaked URL allows, a user delegation key can be revoked without rotating the account key, and container-wide tokens grant far more than one object (`cloud.md` Short-Lived Signed Transfer URLs).

## WEBAPI: Web API Means

- **Wire ASP.NET Core `ProblemDetails` middleware**: The middleware produces one consistent error format for every endpoint and failure, and the developer exception page would leak internals in deployed builds (`web-api.md` Uniform Error Format and Status Codes).
- **Configure Kestrel/endpoint limits and `AddRateLimiter`**: These are ASP.NET Core's built-in means of bounding request sizes and request rates before requests consume memory and capacity (`web-api.md` Request Size and Rate Limits).
