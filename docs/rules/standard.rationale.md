# Shared Engineering Standards (Core) — Rationale

Reasons for the rules in `standard.md`. Each heading below matches the heading of the same
name in `standard.md`, and each labeled entry gives the reason for the rule with the same
label there. This file states no obligation of its own: the rules are in `standard.md`.

## How to Use These Rules

Three tiers let a rule written for every application be narrowed by the stack an
application is built on and by the application's own circumstances, without editing the
shared text that every repository receives. Keeping reasons in a paired rationale file
keeps the rule files short enough to read in full before every change, while the reasons
stay complete and one step away when a judgment needs them.

- **Application rules**: Constraints that come from one product, organization, or repository layout bind only that repository, so they live in its own files rather than in text shared with every other repository.
- **Stack rules**: How a property is achieved depends on the toolchain; keeping the means in a stack file lets the shared ideals stay valid on every stack.
- **Shared rules**: Ideals that hold whatever the stack and product are written once, so every repository applies the same standard and improvements reach all of them.
- **Precedence on conflict**: An application's specific circumstances and a stack's technical constraints must be able to override a general ideal; a fixed precedence settles every conflict the same way instead of leaving each reader to pick a side.
- **No conflicts among shared rules**: When a reader silently picks one side of a contradiction, the other rule goes on being broken from then on without anyone noticing; reporting it gets the contradiction removed at its source.
- **Rule scope**: Judging applicability by what the current edit touches lets a change break a constraint the application as a whole is under — for example, a database rule skipped because the edit was "only UI code" while the change still alters what is written to the database.
- **Missing conditional rules**: A rule recalled from memory is not the rule the repository adopted and drifts from it; reporting the absent file gives the user the chance to adopt the domain's actual standard when the application first enters that domain.
- **Required reading**: Reading every reason before every change would crowd the rule text out of the reader's attention and spend context on background that most changes never need. The reasons still matter whenever the rule text alone is not enough — an unclear purpose, an unsettled boundary case, an exception, an override, a rule change, or writing a specification's reason for a rule-dictated answer — so they are read exactly then.
- **Completion requirement**: A task reported complete before AUDIT passes hands violations and specification gaps to whoever comes next, when they are hardest to trace back to the change that introduced them.

## Code Design

### Separation of Concerns

- **Split by feature first**: Grouping the code of one feature together confines the effect of a change to that feature, so a feature can be fixed or replaced without edits rippling into other features.
- **Separate decisions from I/O inside a feature**: Decision logic interleaved with presentation or I/O can be tested only by standing up screens, databases, or networks, so in practice it goes untested and defects accumulate in it. Kept apart, decisions are tested directly; as a side effect, each part also changes for only one reason.
- **Delegate from UI handlers**: Business decisions embedded in UI event handlers cannot be tested or reused without driving the screen.
- **Keep presentation decisions testable**: Choices among visible alternatives are decisions with branches (which message, which state); computed in code a test can call, those branches are verified by unit tests without rendering a screen. A fixed display constant has no branch to verify.

### Dependency Direction

- **One-way dependencies**: Mutually dependent code sends every change in either part back into the other, so ripple effects never settle, and working around a cycle breeds pass-through layers (`No Lasagna Code`). One-way flow is what remains once mutual dependency is refused. When a new need would point a dependency the wrong way, creating a new piece where the direction holds keeps it, whereas forcing the need into existing code reverses it — hence redesigning before implementing.
- **No required inversion**: Inverting a dependency through an interface when nothing needs to be substituted adds an indirection layer and more code to maintain, and buys nothing in return.

### Build for Current Requirements

- **No provisions for unrequested change**: Unused abstractions and extension points add maintenance and reading cost now, and the future they anticipate rarely matches the requirement that actually arrives, so they tend to be rewritten anyway. A test substitute and a provision another rule demands are real, present uses.

### Minimal Visibility

A declaration visible wider than its callers claims callers that do not exist and invites
new code to depend on it; every such dependency makes the declaration harder to change.

- **Narrowest enclosing scope**: Visibility that matches the existing callers states truthfully who depends on a declaration, so the impact of changing it can be judged from the declaration itself.
- **Match enclosing reach**: A member declared more visible than its enclosing type or module claims a reach it cannot actually have, misleading readers about who may call it.
- **Frameworks count as callers without widening defaults**: A framework really does call or bind the code it requires, so it counts as a caller; configuring it to reach non-public members broadly exposes every such member at once, which is the unintended dependency this section prevents.
- **Tests never widen visibility**: A declaration widened for a test looks available to production code, which then comes to depend on it.

### Functional Core, Imperative Shell

- **Separate decisions from I/O**: Decisions computed on in-memory data can be tested without databases, files, or networks; decisions interleaved with live reads and writes can be tested only against that infrastructure.
- **Pure decision functions**: A function that takes data and returns results is tested with data alone and gives the same answer every time.
- **Side effects stay in the shell**: Diagnostic log entries change no domain state or result, so they do not compromise testing; a persistent or external write inside decision logic would put the infrastructure back into every decision test.
- **Pass ambient values as inputs**: Time, randomness, and environment values read inside decision code make results depend on the machine and the moment; passed as arguments, they are controlled by the test. A clock or provider abstraction is added only where an argument cannot carry the value, because otherwise it is a provision no requirement needs.

### Declared Mutation

So that a call changes only what its name and signature declare, and state changes only
where mutation is required: a reader then knows from the call site what a call changes,
without reading the callee, and state that cannot change cannot be changed by mistake.

- **No hidden argument mutation**: A callee that changes an argument without declaring it surprises the caller, who still holds the object and goes on using it as if unchanged.
- **Immutable by default**: Values that cannot be reassigned or modified rule out a whole class of accidental-change defects and tell readers which values can change.
- **Framework-constructed objects**: Mutability is tolerated only where the framework leaves no other way; where the framework can populate immutable members, mutable state buys nothing.

### Declarative Where It Removes Machinery

- **Declarative pipelines**: A pipeline removes control-flow machinery the reader would otherwise trace — accumulators, indices, nested loops — while staying readable.
- **Imperative loops**: Forcing such logic into a pipeline needs more machinery than the loop it replaces, so the loop is the form with less to trace.
- **Measure before complicating**: An optimization based on a guess may not help, yet its harder-to-read code costs maintenance indefinitely; a measurement shows whether it pays and when it can be removed.

### Snapshot Before Mutate

- **Materialize before mutating**: Changing a source while lazily iterating over it skips entries, processes items twice, or fails, depending on how the source tracks its position; iterating a snapshot isolates the iteration from the change. Bounded chunks keep the snapshot within memory when the whole list is too large (`Resource and Lifetime Discipline`).

### No Lasagna Code

A layer that only wraps another is not shared code but a distortion of the design — the
product of unnecessary layering, excessive abstraction, a dependency inversion, or avoiding
an update to callers. It adds tracing cost to every reading and debugging session without
adding behavior.

- **No pass-through wrappers**: Such a wrapper is exactly the layer described above. Placing cross-cutting concerns in the working layer or one shared mechanism keeps them from becoming the sole excuse for a wrapper layer.
- **Adapters add substitution**: Substituting an external dependency during tests is real behavior — the test runs without that dependency — so the adapter earns its layer.
- **Call extracted logic directly**: A forwarding wrapper left behind after an extraction is a layer with no behavior that keeps two names for one operation.

### One Home per Piece of Knowledge

Duplicating a business rule, calculation, or mechanism lets one copy go stale when a
change arrives; conversely, merging code that only looks alike couples independent reasons
for change, so a change made for one silently changes the other.

- **Search before writing**: Most duplication happens because the existing code was not found; the code map is the lookup that finds it.
- **Keep the code map current**: An outdated code map sends the search to the wrong place, and duplication follows.
- **One home per mechanism**: Two copies of an operational mechanism drift apart, and a fix applied to one leaves the other broken; caller-specific parameters cover the differences without a second copy.
- **Share domain knowledge inside its boundary**: Promoting knowledge across domains before a second domain needs it couples the domains on a guess about future need.
- **Group by reason to change, not surface similarity**: Fragments owned by different authorities change at different times; merged, a change demanded by one authority silently changes the other's policy.
- **Library calls alone are not duplicated knowledge**: The platform owns the knowledge behind a standard API call; wrapping each such call to remove "duplication" adds layers without removing any duplicated application knowledge.

### Shared Algorithm, Local Data

- **Extract invariant steps only**: When the shared code takes in details that differ per caller, it grows with every change and becomes fragile.
- **Stop sharing when flags proliferate**: Each new mode flag couples another caller to the shared code, until a fix made for one caller breaks another.

### Change as Addition

- **Single branch point per variation**: Adding a variation then updates one location; with branches scattered across the code, each new variation needs edits in many places, and a missed one is a silent defect.

### Leave No Vestiges

Code and names left over from earlier designs are noise when establishing the current
design and behavior: a reader cannot tell whether a remnant still matters.

- **Delete superseded code completely**: Version control already keeps history; dead code left in the tree makes every reader analyze code that never runs.
- **No relational naming**: A name relative to its predecessor describes history, becomes wrong when the next replacement arrives, and leaves readers guessing which version is current. Published interface identifiers are the exception because external callers select a version by that name.
- **External compatibility exception**: Consumers outside the repository cannot be updated in the same change, so removing a path they use breaks them; callers inside the repository can be updated, so they keep no legacy path. A domain rule may forbid compatibility aliases where its own trade-off differs (`cli.md`, when present).
- **Document retained compatibility**: Without the dependent and the retirement condition named at the site, a retained path either looks like a vestige and gets deleted while still needed, or lives on after its last dependent is gone.

### Enforce Invariants in Code

- **Make invalid states unrepresentable**: Invalid usage then fails at compile time or construction time, next to its cause, rather than at run time somewhere downstream, where the symptom is far from the cause.
- **Validate at every entry to a constrained type**: One unchecked path — a default constructor, a setter — is enough for an invalid instance to exist, and then the guarantee holds for no code downstream.
- **Trust validated types downstream**: Rechecking a guaranteed invariant adds code that can never fail and obscures which checks actually matter.
- **Fail fast on silent program contract breaks**: A contract break that proceeds silently surfaces later as an unrelated error, far from its cause; an immediate error naming the violated rule points straight at it.

### Named Constants

- **Name non-evident or synchronized literals**: A number whose meaning is not visible obstructs reading, and copies of one value at several sites drift apart silently when only some are changed. Defining the constant in its owning module keeps the knowledge with the code it belongs to, which a catch-all constants file does not.

### Resource and Lifetime Discipline

- **Release owned resources deterministically**: Handles, connections, and locks left unreleased — on failure paths as much as on success — exhaust their pools and system limits and block other work.
- **Unsubscribe shorter-lived listeners**: A publisher that outlives a subscriber keeps a reference to it, so the dead subscriber stays in memory and may still be invoked.
- **Resource use stays bounded whatever the input size**: Memory, time, or kept state that grows without limit with a large input or a long run eventually stops the process. A named limit with a specified outcome makes the boundary a deliberate, testable decision instead of an accident.

### Writes That Hold Together

- **Atomic units**: A failure partway through a group of writes that are valid only together would leave state that was never valid.
- **Safe to re-run**: Whoever re-runs an interrupted operation cannot tell how far the previous attempt got, so only an operation that converges on the same valid end state can be retried safely.
- **Detect concurrent updates**: Silently overwriting a concurrent write loses it without anyone knowing.

### Synchronous vs Asynchronous

- **Async I/O, sync compute**: Waiting synchronously on I/O occupies a thread — or freezes a UI — for the whole wait; giving CPU-bound code an asynchronous signature adds overhead and suggests a wait that does not happen. Where long computation would freeze a UI, the caller may move it to a background thread, which keeps the computation itself honest about not waiting.
- **Propagate async end-to-end**: Blocking on asynchronous work risks deadlock, when the awaited continuation needs the blocked thread, and exhausts threads under load.
- **No empty async**: An asynchronous signature with no asynchronous work costs overhead and misleads readers into expecting a wait.
- **Propagate cancellation end-to-end**: Callers can abort work cleanly only if every cancellable operation receives the signal. The four completion steps are exempt because interrupting them would lose diagnostics, leave a failed transaction open, leave behind what cleanup exists to remove, or leave committed state inconsistent.

## Code Organization

- **Predictable file-to-symbol mapping**: Every symbol can then be found from file names alone, without searching.
- **Logical modules match folder layout**: When logical names and filesystem paths never diverge, either one locates the other.
- **Organize folders by business feature**: Keeping a feature's code in one folder minimizes the cost of investigating how far a change reaches, which top-level technical-layer folders scatter across the whole repository. The layout does not by itself prevent code in one feature from referencing another; it makes each feature's extent visible so such references stand out.

## Code Comments

A comment is the last resort for context code cannot carry; what a blank-slate reader
cannot recover from the code is why its current shape, order, or guard is required.

- **Explain current non-obvious constraints**: Constraints the code cannot show are exactly what a future change would otherwise break. Citing measurements keeps a performance-driven shape verifiable and removable when conditions change.
- **One constraint at the site; offload deep context**: Long rationale at the code site buries the code and goes stale; one ADR or reference document holds it once, and the comment points there.
- **No restatements, history, or unmotivated claims**: Restatements drift from the code they repeat, history belongs to version control, and a prohibition or performance claim without a current reason cannot be re-evaluated, so it is either obeyed blindly or ignored.

## Specifications

- **Spec-first**: A specification written after implementing only ratifies whatever the code happens to do, and the ambiguities and design mistakes a review before implementing would have caught are already built in.

## Version Display

Establishing which release produced a behavior or failure comes first in diagnostics and
support.

- **Users can learn the version**: Users and operators can report the release they run only when the application tells them.
- **Single version definition**: Artifacts and displayed values derived from one source cannot drift apart; a hardcoded fallback would display a wrong version and misdirect diagnosis.

## Application-Owned Paths

- **Anchor application-owned paths explicitly**: The current working directory changes with the shortcut, scheduler, service manager, or parent process that starts the application, so a path resolved against it reads and writes different places on different launches. A relative path a caller supplies on the command line expresses that caller's intent, so it resolves against the caller's directory.
- **Keep persistent paths deterministic and stable**: Hash- or version-keyed folders disconnect an update or relocation from existing state, leave orphaned folders behind, and keep operators from finding or backing up the data. Transient files and specification-defined item identifiers are not locations an operator needs to find again.

## External Input

- **Validate at the boundary**: Inner code that receives only validated types never repeats boundary checks, and no check is missed because it was scattered through the code.
- **Canonicalize, then validate**: Canonicalizations defined by the format are part of the format; anything beyond them guesses at intended values and turns malformed data into values nobody sent.
- **Reject, never repair**: A silently altered value looks as if someone submitted it, so the error is hidden from both the sender and the application; an error stating what failed lets the sender correct it.

## Values Never Become Code

- **Pass values as data**: Concatenating a value into executable or interpreted text lets the value become code — SQL injection, command injection, script injection.
- **Whitelist fixed structural choices**: Where no binding mechanism exists, a fixed set of code-defined alternatives is the only way to keep input from becoming structure.
- **Forbid type-polymorphic deserialization of untrusted data**: Type metadata inside a payload lets its author choose which types are instantiated during parsing, which leads to arbitrary code execution.

## Failure Handling and Reporting

- **Never swallow failures**: A silently ignored failure goes undetected, and the processing after it produces corruption or misbehavior whose cause nobody can find.
- **Never expose raw internal errors**: Stack traces, internal paths, and connection strings shown to end users leak information and confuse them without helping them act.
- **Log each failure once**: Logging at every rethrow fills logs with duplicate entries, burying the failures and obscuring where each one actually occurred.
- **Unattended failures reach a person**: A failure written only to a local file nobody checks leaves a stopped batch or service unnoticed indefinitely.
- **Attended failures guide the user**: An unexplained exit or crash leaves the user unable to tell what failed or what to do next.

## Build Hygiene and Static Analysis

- **Consistent automated formatting**: Formatting that differs by person or editor fills diffs with unrelated noise and pulls review attention away from the substance.
- **Recommended static analysis with zero warnings**: Warnings treated as errors make a defect the analyzer can see fail the check immediately, instead of joining a backlog of ignored warnings.
- **Centralized prohibited-API enforcement**: A mechanical gate can only enforce a ban that holds everywhere: one list without exemptions makes every listed call fail the build, so every entry means "never call this" and nobody has to judge exceptions. An exemption would require that judgment per call site, which a gate cannot make and reviewers stop questioning once the exemption exists. An API with a legitimate use therefore leaves the list.
- **Keep generated build outputs out of version control**: Committed outputs bring stale or machine-specific artifacts into the repository's history.
- **Known-vulnerable dependencies are found**: Checking advisories regularly finds critical and high-severity vulnerabilities before the application ships and runs with them for long.
- **Gated distributable builds**: An artifact produced outside the gated pipeline can ship without passing the format check or the tests.

## AUDIT

The AUDIT gate makes sure the violations and specification mismatches a change introduces
are found and fixed before the change is reported complete, not discovered later by
someone without its context.

1. **Reload the rules**: Rules read at the start of a session fade or change during long work; reloading checks the result against the rules as they are now. A file read in full during the same session and unchanged since is exempt because nothing in it can have changed. Rationale files are left out because the check needs the rules themselves; a reason is consulted during AUDIT in the same cases as at any other time (`Required reading`).
2. **Identify target files**: Inspecting every target file in full finds violations a sampled read misses, including those the change made worse in parts it did not touch.
3. **Verify target files against rules and specifications**: Each rule set and the specification is checked explicitly, so no category of obligation is skipped because another one passed.
   - **Shared rules in every target file**: Shared rules bind every application, so every target file is checked against all of them.
   - **Missing conditional domain coverage**: A change that enters a domain without its rule file would otherwise go unchecked against that domain's standard.
   - **No duplicated knowledge repository-wide**: Duplication is visible only against the whole repository, never within the changed files alone.
   - **Stack rules in every target file**: Only `AUDIT` rows and rows whose gate is missing lack a mechanical check, so a person must check them.
   - **Application rules in every target file**: Application rules carry the repository's own constraints and overrides, which no shared check covers.
   - **Specification alignment**: Behavior that departs from the specification is either a defect or an unrecorded decision; behavior already tracked in a ledger is excluded because it is already recorded — as an open question or a deferred violation — and is resolved through the ledger.
4. **Run mechanical gates**: Mechanical gates catch what reading misses, and an exit code is evidence a reader can verify.
5. **Fix and report**: Fixing pre-existing violations inside the change would hide the change's own behavior in review, so they are reported separately and fixed only on the user's decision. Recording deferred items keeps them from being forgotten.
