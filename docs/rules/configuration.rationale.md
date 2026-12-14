# Configuration Standards — Rationale

Reasons for the rules in `configuration.md`. Each heading below matches the heading of the
same name in `configuration.md`, and each labeled entry gives the reason for the rule with
the same label there. This file states no obligation of its own: the rules are in
`configuration.md`.

Settings change outside the code's control and after its tests have run, so the
application must decide deliberately what happens when a setting is missing or wrong, and
keep site-specific values out of the code and the repository.

## Configuration Values

The two kinds of settings fail differently because their consequences differ: a wrong
installation setting makes the application act on the wrong system, while an unusable
preference only costs a user their personal choice.

- **Installation settings fail fast at startup**: Values only an administrator can decide for each installation — which database, which service, which output folder — have no correct default; proceeding without them makes the application work against the wrong target, so it stops before doing any work and names the setting to fix.
- **Preference settings ship a default valid everywhere**: A default correct at every installation lets the application run without anyone configuring it.
- **Check preference changes where they are entered**: Rejecting an invalid entry immediately lets the user correct it; accepting it and replacing it later would silently discard the user's choice.
- **Fall back when a stored preference is unusable**: A damaged personal preference must not stop the whole application from starting when a safe default exists.
- **Target environment stays outside code**: When targets are configuration, the binary that passed the tests is the binary that runs in production; a hardcoded target forces a different build per environment.
- **Validate once on read**: Downstream code receives typed, valid settings and need not repeat defensive checks, which would otherwise be scattered and inconsistent.
- **Log every default substitution once**: A typo in a configuration source would otherwise change behavior silently, with nothing to show why the setting had no effect.
- **Externalize only field-adjustable settings**: Every externalized setting needs validation, defaults, and template entries; constants nobody changes after deployment would carry that cost for nothing.
- **Boundary with program invariants**: A value produced by code is wrong only through a bug, so it fails fast; a setting is wrong through ordinary operator input, so it follows this section's handling. Stating the boundary keeps the two from being confused.

## Source Precedence

- **Deterministic source hierarchy**: With one fixed order, an environment-specific setting or a one-off launch option always overrides the more permanent sources predictably, whichever mechanism supplies it.

## Configuration Files in the Repository

Configuration files hold site-specific and sometimes sensitive values, so the repository
holds only their shape, never anyone's working copy.

- **Track placeholder templates only**: Local endpoints and environment-specific settings in a tracked working file leak through the repository to everyone who clones it.
- **Keep developer configurations local**: A developer's working copy treated as shared truth spreads one person's environment to everyone.
- **Derive shipped configuration during build**: A package built from a working-tree file ships whatever the builder happened to have locally; the tracked template is the reviewed source.
- **Preserve existing configuration during upgrades**: Installing the default over an existing file would overwrite the operator's settings on every upgrade.
- **Keep the template structurally complete**: A complete template documents the whole configurable contract, so operators can see every setting they may need to set; secrets stay out because the template is tracked.
