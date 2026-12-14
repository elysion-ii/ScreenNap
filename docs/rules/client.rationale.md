# Client Distribution and Desktop Standards — Rationale

Reasons for the rules in `client.md`. Each heading below matches the heading of the same
name in `client.md`, and each labeled entry gives the reason for the rule with the same
label there. This file states no obligation of its own: the rules are in `client.md`.

An application installed on user and operator machines runs where its developers cannot
watch it, often unattended and for years; what it leaves on those machines and how it
behaves during updates is the operators' burden unless the application handles it itself.

## Packaging and Distributable Footprint

- **Avoid unneeded dependencies, self-extraction that leaves files behind, and debug symbols**: Unneeded dependencies inflate the package; a self-extracting bundle that does not clean up leaves unpacked files in shared temporary folders on every launch, accumulating on users' machines; shipped debug symbols expose internal details. Symbols ship only when the application rules ask for them, because field crash diagnosis is a deliberate trade-off one application may choose.
- **Include every runtime dependency from the verified build**: A hand-maintained file list silently drops side-by-side runtime files the build produced, and the package then fails on machines that lack them.
- **Derive package version from the single source**: A version number duplicated in packaging definitions drifts from the application's own version.

## Installation, Update, and Removal

- **Detect running processes on update and uninstall**: Files held open by a running instance cannot be replaced or deleted, leaving partial removals and failed overwrites.
- **Offer graceful close without forced termination**: Forced termination discards the user's unsaved work; the user is the one who can decide to close.
- **Close gracefully during unattended runs**: A failed deployment can be rerun later, but work lost to forced termination cannot be recovered; a failure exit code tells the deployment tooling that the run did not complete, where hanging tells it nothing.
- **Never block uninstall on detector failure**: A broken detector must not leave users unable to remove the application at all.
- **Preserve operator configuration across updates**: An update that overwrites configuration or user data erases site settings and users' work on every release.

## Logs on the Host Machine

- **Bounded rotation and automatic retention**: On unattended machines nobody deletes old logs, so without rotation and retention they grow until the disk is full.
- **Delete only application-owned log files**: A cleanup that sweeps a shared directory deletes other applications' files.
- **Best-effort log cleanup**: A stale log that cannot be deleted is harmless; stopping startup or primary work over it turns a housekeeping problem into an outage.

## Leave No Debris on the Host Machine

- **Bound and clean transient local state**: Caches and extracted files that accumulate without bound exhaust the disk, and a cleanup that touches other applications' files destroys their data; cleanup must also survive crashes because crashed runs are where debris comes from.

## Responsive UI for Large Lists

- **Keep UI virtualization enabled on scrollable lists**: Materializing a control for every row exhausts memory and freezes the UI as the item count grows; containers that grant unbounded height disable virtualization silently, so the problem appears only with real data volumes.
