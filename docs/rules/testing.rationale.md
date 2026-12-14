# Testing — Rationale

Reasons for the rules in `testing.md`. Each heading below matches the heading of the same
name in `testing.md`, and each labeled entry gives the reason for the rule with the same
label there. This file states no obligation of its own: the rules are in `testing.md`.

The ideals are stack-agnostic because what makes a test trustworthy does not depend on the
framework; the frameworks and runners that realize them belong to stack rules and
repositories.

## Test Layers

Assigning each test to a layer by what it executes through makes the layer a fact about the
test, not a matter of opinion, so every reader classifies the same test the same way.

- **Explicit command per layer**: Fast unit and boundary tests can then run on every change, while slow end-to-end tests run on their own schedule without slowing the development cycle.
- **Add end-to-end tests once behavior is externally observable**: Unit tests alone miss defects in entry points, wiring, and configuration that appear only when the built application runs.
- **Keep exhaustive input cases in unit (or boundary) tests**: Exhausting every input branch end to end makes the suite slow and unstable; end-to-end tests are kept for confirming that the wiring works.

## Environment Independence

- **No dependence on ambient uncontrolled state**: A test whose outcome depends on locale, time, time zone, existing data, or network health passes on one machine and fails on another; tests that control their whole environment are reproducible anywhere, at any time. Behavior that does not vary today may start varying tomorrow.
- **Inject environment inputs explicitly**: Values passed in are controlled by the test; where an end-to-end test cannot control an input, a lower layer verifies the dependent behavior so it is still covered.
- **Never call external third-party services**: Their availability, state, and rate limits lie outside the test's control, so tests that contact them fail for reasons unrelated to the code.

## Self-Sufficient Test Data

Tests that build their own data neither interfere with each other nor depend on the order
they run in, and seeding through production paths tests those paths too.

- **Construct minimal local data**: Minimal data makes clear which values the behavior under test depends on, and changes elsewhere do not break the test.
- **No shared mutable fixtures**: Shared data changed by one test alters the outcome of others, making failures depend on execution order; read-only fixtures cannot interfere.
- **Isolate unkeyed state**: Operations that scan whole stores see every other test's data, regardless of keys, so only an isolated store keeps them independent.
- **Seed baseline data through production paths**: Running the real installer, migrator, or setup script in tests catches defects in that script, which data copied from a running instance would hide.

## Table-Driven Tests

- **Parameterize input-to-output checks**: Near-identical test methods multiply maintenance, and a missing case is easier to add as one row than as one more method.
- **Systematic row order**: A consistent order makes a missing edge case stand out at a glance.
- **Self-describing cases**: Rows that name their condition and expected outcome let the table document the specified cases, so a reader can check coverage without reading the test code.

## Tests Accompany the Change

- **Test new or modified decisions**: Pinning changed outcomes in tests catches regressions automatically on later changes.
- **Reproduce defects first**: A test that fails before the fix proves it reproduces the defect, and keeps the fixed defect from returning silently.
- **Test new or modified requirements**: A requirement without a verifying test is a requirement in name only.
- **Retrofitting IDs brings tests**: An ID claims traceability to tests; adding the ID without the tests would make that claim false.

## Boundary Tests

- **Exercise the real boundary**: Mocking a database, file format, or wire protocol leaves query syntax, schema alignment, and serialization unverified — exactly the parts that fail in production.
- **Build test stores from repository definitions**: A store built from a backup or a live environment hides differences between it and the versioned migrations and schema, so defects in those definitions go undetected. A schema owned elsewhere is built from its owner's definitions because those are the versioned truth for it.

## End-to-End Tests

- **Drive the built artifact from outside**: Defects specific to the built artifact appear only when the real artifact runs; test-only code paths would test something that never ships. Test values for ordinary settings run the same code production runs, whereas a setting key that exists only for tests is itself a test-only path.
- **Isolated test-owned environment**: Pointing the application at shared resources would let tests corrupt other environments and be disturbed by them.
- **Assert the durable outcome**: An acknowledgment can claim success while the effect never landed; checking where it landed rules out that false positive.
- **Condition-based waits**: Fixed sleeps are too short on slow machines and waste time on fast ones; waiting for an observable condition with a timeout is both reliable and quick.
- **Parallel-safe test-owned data**: Tests that cannot interfere can run in any order and in parallel, which keeps the suite fast and its failures meaningful.
- **Clean up completely**: Processes and environments left behind make later runs fail and consume machine resources.

## Requirement Coverage

Linking tests to requirement IDs makes it traceable that every requirement in the
specification is backed by a test that actually runs.

- **Link tests to requirement IDs**: A stable reference lets tooling and reviewers find the tests behind each requirement.
- **A verifying test fails if behavior breaks**: A test that keeps passing when the behavior is removed proves nothing about the requirement, however it is named.
- **Partial supporting tests may also reference the ID**: Sub-case tests are useful evidence, and referencing the ID keeps them discoverable alongside the full verifying test.
- **Verify every IDed requirement**: An IDed requirement without a verifying test is unverified, and externally observable requirements need an end-to-end test because only that layer exercises the wiring users rely on — except where the requirement depends on an input an end-to-end test cannot control, which a lower layer can control and verify.
- **No dangling test references**: A test citing a retired requirement claims to verify something that is no longer required, and misleads coverage tracking.
- **Un-IDed legacy requirements**: Coverage can be traced only for requirements with IDs, so the obligation starts when the ID is assigned.

## When Tests Run

Running fast tests constantly and the full suite before sharing gives quick daily feedback
and a reliable check before changes are integrated.

- **Unit and boundary tests**: They are fast enough to run at every AUDIT, and running them before anything is produced for distribution keeps an artifact from being built on code nobody tested.
- **End-to-end tests**: They are slow, so they run where the change is about to be shared and integrated, instead of at every task.
