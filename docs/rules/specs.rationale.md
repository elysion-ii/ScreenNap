# Specifications — Rationale

Reasons for the rules in `specs.md`. Each heading below matches the heading of the same
name in `specs.md`, and each labeled entry gives the reason for the rule with the same
label there. This file states no obligation of its own: the rules are in `specs.md`.

A decision left unspecified is settled silently by whoever writes the code. Formal defects
such as unmatched branches, check-then-act races, failed reads interpreted as negative
matches, and unverified boundary values arise from unstated decisions, and requirements
without decision authority or reasons leave future maintainers unable to tell what can
safely change. The verification method is left to the application because the questions,
not the tool used to answer them, are what prevents those defects.

## Scope

- **Decisions added or modified by a change**: The moment a decision is introduced or changed is when its questions are cheapest to answer and when an unstated answer would otherwise be settled silently by the code.
- **Complete coverage when specifying from existing code**: A specification reconstructed from code is written to describe the whole application; a partial one would pass the unexamined decisions off as specified.
- **Existing untouched decisions wait**: Requiring every legacy decision to be specified at adoption would make every existing repository non-compliant at once; a decision enters scope when it is specified from code or changed, which are the moments someone examines it anyway.
- **Uniform criterion before and after code**: The same questions apply whether the specification precedes the code or follows it, so a reconstructed specification is held to the same standard as one written first; only where the answers may come from differs.

## Decisions

- **Observable decision definition**: Only outcomes someone outside the process can observe affect users, data, or other systems, so they are what a specification must settle; diagnostic logs are excluded unless a requirement makes them part of the contract.
- **Non-decisions**: Choices with identical observable outcomes, and constants that never change an observable outcome, cannot affect anyone, so specifying them would add text without preventing any defect.
- **One decision per outcome**: Treating each code location as a separate decision splits one outcome's conditions across several entries, where their combinations go unexamined.
- **Decision inputs**: Every value that can change the outcome is a place where an unexamined value can reach an arbitrary branch, so all of them are named.

## Questions

- **Answered by requirements**: Requirements are the only part of a specification that tests verify and reviews cite, so an answer counts only when a requirement states it, wherever it sits in the document.
- **Answered or recorded**: An existing implementation often has behavior nobody has confirmed; recording it keeps the question visibly open instead of silently treating the code's behavior as the answer.
- **Classes state conditions, not examples**: Sample values do not say what happens to the values between and beyond them; conditions do. Concrete pairs belong in tests, which check them mechanically.
- **Heading IDs name questions**: A short stable identifier lets ledger entries and reviews refer to a question unambiguously.

Under each question below, the `Applies to` or `Applies when` item takes its reason from the
question's own entry — it marks where the hazard that entry describes can arise — and the
`Constraints from other rules` item names rules whose obligations already constrain the
answer, so that the specification's answer stays consistent with them; their own reasons are
in those rules' rationale files.

### Conditions and Settings

These questions concern how the values a decision reads select its outcome.

#### OUTCOMES: Every value has one outcome

Inputs falling outside enumerated cases reach arbitrary branches, and dead branches go
unnoticed.

- **Complete input class partitioning**: Invalid, missing, empty, zero, and negative values are the ones implementations forget; naming them as classes wherever the input can carry them forces each of them to an explicit outcome. A successfully read empty value is a value, not a failure, so it belongs here rather than under UNAVAILABLE.
- **Deterministic outcome per combination**: Two overlapping classes with no stated precedence leave the code's evaluation order to decide the outcome, silently.
- **Exact ordered boundaries**: Off-by-one and unit mistakes live at boundaries; stating the value, inclusivity, unit, and time zone leaves nothing to assume.
- **Ordered outputs**: Without a stated order, readers and tests assume whatever order the implementation happens to produce, and a later change breaks them silently; stating that order is unspecified is a decision too.

#### SETTINGS: Settings that empty or override each other

Combined settings can cancel every option out or leave one setting silently overridden by
another.

- **Empty-intersection combinations**: A configuration under which nothing can happen looks valid and silently disables the feature unless the specification decides whether to reject it.
- **Setting precedence**: When one setting renders another ineffective, the person who set the losing one believes it is in effect; stating the winner makes the outcome predictable.

#### FORMATS: Values in an earlier representation

Persisted data, settings, and messages often outlive the version that wrote them; reading
legacy formats under current assumptions changes meaning silently.

- **Explicit mapping or rejection**: Each legacy representation either keeps its meaning through a stated mapping or is refused explicitly; anything in between reinterprets old data under new assumptions.

### Concurrency and Time

These questions concern decisions whose inputs can change while, or after, they are read.

#### SHARED: State that other operations change at the same time

Separating a check from its write allows concurrent operations to both pass the check
against stale state and violate limits without error.

- **Excluded only by statement**: Assuming no concurrency is the usual cause of check-then-act races, so the exemption must be a deliberate, sourced statement rather than an omission.
- **Named invariant**: A named condition gives tests, reviews, and later requirements one thing to preserve and refer to.
- **Concurrent conflict outcome**: Without a stated outcome, which competing operation wins and what the loser sees is left to timing.
- **Admitted means counted**: An admitted operation not yet counted is invisible to the next decision, which then admits more than the limit allows.

#### STALE: Data older than the state it stands for

Reading a lagging copy allows decisions to break invariants without any concurrency.

- **Maximum staleness**: Every copy lags its source; only a stated tolerance says whether a given lag is acceptable and what happens when it is exceeded.
- **Invariants hold up to max age**: A tolerated staleness that breaks a named invariant would make the invariant false in exactly the cases it exists for.

#### PARTIAL: Reading while another writes

A reader intersecting an incomplete write sees fractured state that never validly existed.

- **Named atomic units**: Which values must appear together is a decision; unnamed, each implementation guesses differently.
- **All-or-nothing visibility**: A reader that sees half a unit acts on state that never existed, including after a crash leaves the write unfinished.

#### REPEAT: The same intent arriving more than once

Retries, duplicate deliveries, and repeated submissions execute the same action twice
unless they are identified as one intent.

- **Intent identity**: Only an identifier that stays the same across retries can recognize a retry; an identifier per attempt makes every retry look new.
- **Idempotent replay**: Returning the original outcome lets a sender that lost the first response learn the true result without causing the action again.
- **Distinguish from business uniqueness**: A uniqueness rule applied to re-deliveries would reject a retry of an operation that already succeeded, reporting a false failure.

#### LOOPS: Repetition that must end

Retry or polling loops bounded only by an external response or an optional caller deadline
run forever when that peer hangs.

- **Self-enforced bound**: Only a bound the application measures itself is guaranteed to end the loop; an external condition or a caller deadline may never arrive.

#### PROPAGATION: Changes that must reach another place

Fire-and-forget emission after a commit drops updates if the process stops between
committing and sending.

- **State invariant and deadline**: Stated as a condition with a deadline, propagation becomes something a test or monitor can check, rather than a send that is assumed to happen.
- **Crash recovery**: A process can stop at any instant after committing; only a guarantee that survives restart makes the condition true.

### Boundaries and Trust

These questions concern inputs that come from outside the decision's control.

#### UNAVAILABLE: Inputs that cannot be obtained

Treating read failures as "false" or "no match" flips behavior across negations and causes
combined guards to disagree.

- **Explicit failure class**: A failure folded into an obtained value's outcome hides that no value was obtained, and the folding flips when the condition is negated.
- **Post-combination visibility**: Negation, any-of, and all-of each treat a failed input differently; only the outcome after combination is what users see.
- **Consistent multi-guard outcome**: Several guards on one operation can each treat a failure differently, so the operation would be allowed by one path and stopped by another.

#### EMPTY: Empty sets

Vacuous truth turns empty universal conditions into "match everything" and empty
existential conditions into "match nothing".

- **Explicit empty outcome**: An outcome that emerges from quantifiers or loop defaults is an accident of the implementation, often the opposite of what anyone would choose.

#### ORIGIN: Who can set each input

Trusting caller-controlled fields or client-only checks lets callers forge identities,
roles, prices, or limits.

- **Declared origin**: Who can modify an input decides whether it can be trusted; undeclared, every input is implicitly trusted.
- **Trusted verification of protected effects**: A check that runs in an environment the caller controls can be skipped or altered by that caller.

#### REPRESENTATION: Values crossing a boundary

Mismatched units, precision, time zones, encodings, or code meanings silently corrupt data
across boundaries without raising parse errors.

- **Both sides specified**: A mismatch can be detected only when both sides are stated; one side alone hides it.
- **Out-of-capacity handling**: A value valid on one side and too large or too precise for the other is otherwise truncated or rounded silently.

## Where Answers and Reasons Come From

An answer settled silently by whoever writes the code, or a reason inferred from code, is
an unmade decision or a fabricated rationale; recorded as if decided, it misleads every
later change.

- **Shared, stack, and application rules (`docs/rules/`)**: Where the rules leave one compliant answer, the decision is already made; stating its property in the specification's own words keeps the specification valid when the rule files change. Where the rules leave a choice, only a person can make it. A rationale file explains rules but states no obligation, so it cannot settle what the rules leave open; it does tell the writer why a rule's answer holds, which the specification then states in its own words.
- **Human decision makers (`requester` or `developer` — collectively "the decision maker"; never an AI agent)**: Decisions need someone accountable who can be asked again; an AI agent proposing and accepting its own answer leaves the decision unmade.
  - **`requester`**: The party that defines what is wanted owns those decisions, so developers cannot change them alone without changing what was agreed.
  - **`developer`**: Choices the requester left open still need an accountable owner; approving an agent's proposal makes the developer that owner, and the stated reason tells later developers what a revision must preserve.
- **Existing code (candidate only)**: Code shows what was implemented, not whether anyone decided it; a comment shows what someone once wrote, not a confirmed reason.
- **Ask unanswered questions**: Code written before the answer exists settles the decision silently, which is exactly the defect this file prevents.

## Decision Authority and Reasons

- **Per-decision granularity**: One purpose sentence for a heading that combines several decisions hides which decisions have no reason. Enumerative layout and wording carry no constraint, so reasons there would be boilerplate.
- **Permitted reason states**: An omitted or invented reason cannot be distinguished from a real one, so each allowed state says explicitly what is and is not known.
  1. **`requester` constraint or goal**: Stating the requester's intent tells maintainers what a change must still achieve; saying explicitly that it was not disclosed keeps a missing reason from being mistaken for an unconstrained one.
  2. **`developer` protected property**: Naming the constraint or failure mode tells maintainers what a replacement must still prevent.
  3. **`developer` unconstrained default or simplification**: Stating that nothing depends on a default frees maintainers to change it; a new decision always has a known reason because the person deciding it is present to give it.
  4. **Unrecorded legacy history (existing-code reconstruction only)**: When the original owner and reason are gone, saying so is the only truthful record, and it marks the behavior for re-examination instead of inventing a justification.
- **Self-contained in the specification**: Rule files are updated or retired whenever the repository adopts a newer version of its shared rules, so a reason outsourced to them disappears when they change. Distinguishing authority at each choice shows which parts a developer may revise; a shared footer hides that. Delegating to a common requirement of the same specification keeps one reason in one place without leaving the document.

## Classifying an Implementation's Behavior

Three classes cover every observed behavior and decide what happens to it next; the first
matching class wins so a violation is never filed as merely unconfirmed.

1. **Violation**: Behavior that breaks a rule, an existing requirement, or a decision maker's answer must not be described as intended.
2. **Specified**: Behavior the rules force or a decision maker confirmed is a real decision and belongs in the specification.
3. **Unconfirmed**: Everything else is behavior nobody has decided yet; comments, tests, and guards show only what was previously written in the source, not a confirmed decision.

## Handling Each Class

- **Specified → requirement**: A confirmed answer becomes a requirement with its authority, reason, and tests, so it is verified like any other. Existing requirements missing authority or a reason were already specified; demoting them to a ledger would lose that.
- **Violation → decision maker decides fix or defer**: A fix changes behavior users may depend on, so the person accountable for the behavior decides when it happens.
- **Fixed violation**: Updating the specification and the code together keeps them in agreement at every commit.
- **Deferred violation**: Recording the target behavior keeps the defect visible; stating the violating behavior as a requirement would make it look intended.
- **Contradicted existing requirement**: A deferred requirement left in the specification reads as one the application meets, and every later AUDIT would report the same known violation; moving it to the violation ledger with its target behavior keeps the specification to the requirements the application is held to now and keeps the gap visible until the fix.
- **Unconfirmed → ask decision maker**: Only the decision maker can turn observed behavior into a decision, either confirmed or replaced.
- **Unanswered → record in unconfirmed ledger**: Leaving the code unchanged avoids deciding by accident, and the ledger keeps the open question from being forgotten.
- **Resolving ledger entries**: A change to recorded behavior is the moment its entry becomes outdated, so it is resolved in that same change.

## Ledgers

Ledgers hold behavior the code has but the specification does not confirm — with the target
behavior where a violation's fix is known — which is why they live beside the specification
in `docs/references/` and not inside it.

- **Ledger paths**: Fixed paths let every reader and tool find an application's ledgers without searching.
- **Read alongside specification**: The specification alone does not show which current behavior is unconfirmed or violating; a change made without the ledgers can silently ratify such behavior.
- **Entry structure**: One entry per decision and question, with the code location and what asserts it, lets someone resolve the entry without repeating the investigation.
- **Additional unconfirmed fields**: The exact question and the allowed options let the decision maker answer without reconstructing the context.
- **Additional violation fields**: Naming the violated rule and the target behavior makes the fix concrete when the decision to fix comes.
- **Retire when resolved**: Resolved entries left behind would show settled behavior as still open; an empty ledger file says nothing.
