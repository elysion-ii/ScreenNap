# Documentation — Rationale

Reasons for the rules in `documentation.md`. Each heading below matches the heading of the
same name in `documentation.md`, and each labeled entry gives the reason for the rule with
the same label there. This file states no obligation of its own: the rules are in
`documentation.md`.

## Principles

- **Valid documents only in active paths**: When retired documents sit beside active ones, readers take an outdated specification or rule for the current one and act on it.
- **Classify by role**: A reader looks for a document by what it is for — a rule, a procedure, a decision — so one place per role makes every document of that role findable; feature-area folders mix roles and hide them.
- **Flat active folders**: Readers and agents can then discover every active document for a role or application by listing one directory, without guessing at ad-hoc topic subfolders. `current/` and `active/` add nothing because every active folder already holds only valid documents; lifecycle folders are the exception because there the folder itself records the state.
- **Archive vs delete**: History that helps trace past incidents or decisions is kept; documents with no reference value are deleted so the archive does not fill with clutter nobody will read.

## Document Responsibilities

One responsibility per category keeps each document's authority clear: when one file
mixes roles, nobody can tell which part is the source to follow.

- **Input/output test vectors belong in tests**: Exhaustive input-to-output tables in prose go stale silently, while the same table in executed test code fails the moment it disagrees with the behavior.

## Writing

A document is read later by people and agents with none of the writer's context: an AI
agent or a newly assigned maintainer has no implicit knowledge, so a document resting on
unstated assumptions makes its readers fill gaps by guessing, and two readers then reach
different conclusions.

- **Current facts and purpose first**: Readers act on the current state; history and abandoned alternatives in the text make them work out which parts still hold, and version control already keeps the history. Reasons are the exception: often the clearest reason for a rule is what goes wrong with the alternative it rules out, so ADRs and rationale files may say so.
- **State the property, not a proxy or temporary tool**: The means of achieving a purpose are rarely unique and change over time. A document that fixes one means excludes other valid ones, and when assumptions or the environment change, it drifts from reality and the purpose it served is lost. Stated first, the property lets a reader recognize any means that satisfies it. A number is a requirement only when the number itself is enforced; otherwise it pretends to precision nobody checks.
- **Normative requirements (`docs/rules/`, `docs/specs/`, `docs/adr/`, acceptance criteria)**: These documents decide what is compliant, so their wording must settle verdicts rather than invite interpretation.
  - **Checkable criteria and boundaries**: Vague adjectives and lists of unclear extent let implementers and reviewers read the same text differently; observable conditions and stated boundaries make the verdict the same for every reader.
  - **State the reason, not just provenance**: A reader facing an edge case or a future change needs to know what must be preserved; without the reason they can only guess. Writers judge a reason obvious from context future readers lack, so "obvious" reasons are the ones that go missing. Provenance records where a decision came from, not why it holds, and often points outside the repository. Each category keeps its reasons where its readers need them: rule files state the property each rule protects, because that is what a reader must comply with, while why it matters waits in a paired rationale file; that keeps the rule files short enough to read in full before every change, while the reasons stay complete instead of being squeezed into one line; a specification keeps its reasons inline because each reason is part of the decision it records (`specs.md`). Deep context goes to an ADR so it is recorded once rather than repeated.
  - **Explicit interaction on overlaps**: Two requirements on the same artifact with no stated interaction leave the reader to pick one, and different readers pick differently.

### Requirement IDs

An ID ties a requirement to the tests that verify it and the reviews that cite it, one to
one, and keeps a retired requirement from being confused with a current one.

- **Every requirement carries an ID**: Tests and reviews can reference only what has a stable name, and a heading boundary makes the extent of each requirement unambiguous.
- **ID syntax**: One syntax lets tooling find every ID (e.g., a requirement-coverage check) and lets readers recognize one at a glance.
- **Unique and non-reusable**: A reused ID would make old test references and review notes silently point at a different requirement.
- **Legacy migration**: Assigning IDs on first touch brings a specification under coverage gradually without a separate migration project.

### Procedure Design

An executor unfamiliar with the environment must be able to follow a procedure safely
without guessing.

- **Explicit start, context, and confirmation**: Executors make mistakes where a procedure leaves the starting state, the context of a step, or the evidence of success implicit; an observable confirmation tells them a step really worked before they build on it.
- **Order by real dependencies**: Steps ordered by what they depend on cannot run before their prerequisites; workarounds for a broken order become steps of their own that nobody understands later.
- **Separate automation from human gates**: Scripts repeat mechanical work identically, and marking irreversible steps and judgment calls makes executors stop exactly where a mistake cannot be undone.

## Directory Layout

One fixed layout lets every repository's documents be found in the same places, by people
and tooling alike; added categories follow the same rules so the layout stays predictable.

## Application Scope

One scope rule shared by single- and multi-application repositories lets documents be
found, ADRs be numbered, and applications be retired the same way everywhere.

- **Exact application identifier**: The same identifier everywhere lets every document of an application be found by one name; casing is preserved because the identifier usually mirrors a project name.
- **Mandatory rules/specs pair**: Declaring both paths in the router makes it impossible to change an application without finding its rules and its specification.
- **Independent ADR numbering**: Separate sequences let each application's ADRs be numbered without coordinating with other applications.
- **Retiring an application**: The authored files keep historical value, so they move to the archive with their rationale; managed rule files are copies of dev-standards, whose history already keeps them.

## Placement Decision Table

A single table answers "where does this go" the same way for every writer, so documents
of one kind do not scatter across folders.

## Category Notes

- **`AGENTS.md` (router)**: The router is read first and in full by every agent; rule text in it would duplicate `docs/rules/` and drift from it.
- **`docs/rules/`**: One home per rule keeps rules from contradicting their own copies.
- **Rule and rationale pairs in `docs/rules/`**: Rule files are read in full before every change, so keeping them to norms keeps that regular reading short and the norms prominent. Reasons are needed less often but must stay complete — when a purpose is unclear, for edge cases, exceptions, overrides, rule changes, and specifications restating why a rule's answer holds — so they live in a file of their own rather than being compressed into the rule text. Placing the pair side by side under the same name makes the correspondence obvious and keeps folders flat (`Principles`). The rationale file states no obligation so the rule file stays the only place a reader must check for what is required.
- **`docs/specs/`**: A specification describes what the system must do, not how it is built, so it stays valid when the implementation changes. Its reasons stay inline because they belong to the individual decisions it records (`specs.md`).
- **`docs/adr/`**: A fixed structure records the context and consequences every later reader needs; superseded ADRs keep their own archive so decision history stays in one place.
- **`docs/guides/`**: Generic procedures already documented elsewhere drift from their source when copied; guides carry only what is specific to the repository.
- **`docs/references/`**: Facts that cannot be recovered from source would otherwise be rediscovered at every task.
- **`docs/investigations/`**: Separating ongoing from finished work tells readers which conclusions hold; promoting findings puts each one where its readers will look.
- **`docs/notes/` vs `docs/inbox/`**: Separating unclassified items from deliberate lightweight notes keeps "for now" documents from passing as valid ones.
- **`docs/archive/`**: Mirroring the active categories lets a retired document be found by the same role it had while active, and keeping ADRs out keeps decision history in one place.
- **`docs/plans/`**: Plans are working material that goes stale quickly; keeping them out of version control by default keeps history free of abandoned plans.

## Code Map

New code duplicates existing knowledge mostly because the existing code was not found; the
code map is what lets it be found before new code is written.

- **Location**: One known path lets every reader and tool find the map; the router keeps no copy because a copy would drift.
- **Content**: Folder-level entries do not change when a type is added inside an existing folder, so the map stays current without constant edits.

## Front Matter

Front matter keeps a document's lifecycle state and authoring date inside the file, so
readers, full-text searches, and moved or copied files show whether a document is current
without inspecting directory trees or version-control history, which can obscure original
dates across renames and squashes. The exemptions cover files whose readers expect
Markdown from the first line (root entry files and routers read directly by external tools
and agent harnesses), working files not yet worth the metadata (plans in progress), ADRs,
whose append-only number already shows decision order and whose commits show exact
dates, and managed copies, which are distributed verbatim, so front matter added in a
consuming repository would make them differ from their source.

### `status` Vocabulary

A fixed vocabulary keeps lifecycle state consistent across searches and tooling without
synonyms drifting in (e.g., `deprecated` versus `obsolete`), and distinguishes superseded,
rejected, and withdrawn ADRs inside the ADR archive. A fixed set of optional fields keeps
metadata keys uniform instead of fragmenting across synonyms such as `tags` and `topics`.

## Naming

- **Lowercase kebab-case**: Spaces break shell commands and Markdown links, mixed case causes collisions between case-insensitive and case-sensitive filesystems, and mixing `snake_case`, `camelCase`, and hyphens makes names hard to search; content-free names say nothing about what the file holds.
- **Application identifiers exempt**: The identifier must match itself in every category, and it usually mirrors a project name whose casing matters.
- **No sequential numbers for general docs**: Sequence numbers collide when branches add documents in parallel and clutter titles, while front matter and history already record chronology.
- **ADR sequential IDs**: ADRs are cited by number and read in decision order, so their number is identity; renumbering would break every citation.
- **Retirement-date prefix in `docs/archive/`**: Documents with the same role are replaced over generations, so the same filename can be archived more than once; the date prefix keeps those generations apart — leaving only a same-day repeat to be told apart by name — and shows in a directory listing when each document was retired, without opening it. The prefix is applied in the same move that changes the document's path anyway, so it breaks no link the move itself would not. ADRs already carry a unique number.
- **Directory casing**: Fixed documentation paths then resolve identically on case-sensitive and case-insensitive filesystems and in automation.

## Lifecycle

Moving one stage at a time keeps a step such as promoting an investigation's findings or
deciding whether to archive from being skipped; retiring a document as soon as it is
superseded keeps outdated documents from being followed. Updating `status` with each move
keeps a moved or copied file from presenting itself as current wherever it is read.

## Archive vs Delete

Keeping documents that help trace past incidents and decisions preserves history worth
having, while deleting duplicates and spent notes keeps the archive from filling with
documents nobody will read.

## Source of Truth

- **Current code and its tests are the facts**: What reaches users is what the running code does, verified by its tests; however correct a document is, behavior the code does not have is invisible to users. Mistaking a document for the facts leads to decisions made on outdated text.
- **Resolve divergences; never assume a document describes the code**: A divergence left in place misleads every later reader. A specification states intent rather than fact, so a disagreement with it is either a defect in the code or a decision nobody has confirmed, and `specs.md` gives the decision maker the choice of fixing or recording it. Other documents describe the system and are corrected to the facts, or retired when what they describe is gone; a guide or reference cannot decide behavior on its own, so an intended behavior it reveals is settled by the decision maker in the specification like any other behavior change.
- **Ledgers and snapshot tests**: Ledgers record behavior deliberately kept out of the specification, so reading them as intended behavior would ratify what is unconfirmed or violating; a recorded target for a deferred violation becomes binding only when the decision maker puts it in the specification. A snapshot test records whatever the output was when it was taken, so it shows that behavior changed, not which behavior is right.
