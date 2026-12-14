# .NET Client Standards — Rationale

Reasons for the rules in `dotnet-client.md`. Each heading below matches the heading of the
same name in `dotnet-client.md`, and each labeled entry gives the reason for the rule with
the same label there. This file states no obligation of its own: the rules are in
`dotnet-client.md`.

The properties these rules achieve are stated, with their reasons, in `client.md` and
`standard.md`; this file gives the .NET- and Windows-specific reasons for the means chosen.

## Enforcement Matrix

The matrix tells an AUDIT reader which rules a mechanical gate already checks and which
need a person, so effort goes where no gate looks; a rule counts as `Enforced` only when the
gate checks all of it, because a partially guarded rule marked `Enforced` would never be
checked by hand.

## XAML-VISIBILITY: XAML Entry Points

These rules apply `standard.md` Minimal Visibility (see `standard.rationale.md`) to XAML
types, whose generated partial classes must declare the same modifier as the code-behind or
the build fails (`CS0262`).

- **WPF**: `x:ClassModifier="internal"` makes the generated half match an `internal` code-behind, keeping application types internal; a XAML root instantiated through `Activator.CreateInstance` needs a `public` parameterless constructor because that activation path cannot reach a non-public one.
- **WinUI 3**: The WinUI 3 XAML compiler always generates `App` as `public` and offers no modifier to change it, so `App` is the one type that must stay `public`; the suppression records that constraint at the declaration. `NoTypeInfoCodeGen` would remove the generated type information that XAML type resolution depends on, breaking the application at run time.

## VIRTUALIZATION: List Virtualization

The reason is in `client.rationale.md` (Responsive UI for Large Lists): materializing a
control per row exhausts memory and freezes the UI as data grows.

- **Preserve panel virtualization**: In WPF and WinUI 3, virtualization is lost silently when it is switched off, when the items panel is replaced by a non-virtualizing one, or when the list sits inside a container that gives it unbounded height, because the list then believes every item is visible. `ItemsRepeater` has no scroll viewer of its own, so it virtualizes only inside a viewport-bounded one.

## NATIVEDEP: Native Dependencies and Publish Layout

The reason for a minimal footprint is in `client.rationale.md` (Packaging and Distributable
Footprint).

- **Forbid self-extracting publish properties**: These properties make the executable unpack native libraries or content into a shared temporary folder at every launch and never clean it up, filling users' disks; on WinUI 3, `PublishSingleFile` turns this behavior on implicitly.
- **Drop unneeded native assets**: Transitive native packages ship binaries for features the application never uses, inflating the package; the native binaries it does need must ship next to the executable because self-extraction is forbidden.
- **Exclude debug symbols by default**: `.pdb` files enlarge the package and expose internal details; they ship only when the application rules choose field crash diagnosis.
