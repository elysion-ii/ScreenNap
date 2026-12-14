---
status: active
created: 2026-04-01
---

# ScreenNap Specification

This document specifies the externally observable behavior of ScreenNap.

## Baseline and Precedence

Behavior changes follow the repository's spec-first workflow. This document states the
behavior intended; what ScreenNap currently does is what its code does, as its tests
verify. Where the code diverges from a requirement here, the divergence is resolved as
`docs/rules/documentation.md` (Source of Truth) states.

Every requirement is a heading that begins with its ID. A heading without an ID groups
requirements and states none itself. The tests that verify a requirement name its ID.

## Purpose

ScreenNap protects OLED monitors from burn-in by covering selected monitors with pure
black windows. It provides the visual effect of turning OLED pixels off without powering
off a monitor or changing the Windows display configuration.

## Decision Authority

The requester (the product owner, who uses ScreenNap) asked for three goals, and every
requirement that carries one names it:

- **G1**: the user can black out the monitors they choose
- **G2**: ScreenNap stays resident and uses as few resources as it can while it does
- **G3**: the user operates ScreenNap through a graphical interface (the tray icon and its
  menu) and through global hotkeys

Every other decision is a `developer` decision: the developer side (the product owner
working with an AI agent, approving each option the agent proposes) chose it, and each
requirement states its reason. A requirement whose decisions are all `developer` says so
once; a requirement that also carries a requester goal names the owner of each part.

## Scope

This specification covers the ScreenNap desktop application, system-tray controls,
global hotkeys, monitor-identification overlays, blackout state, display-change recovery,
localized user-visible text, failure notification, logging, portable distribution, and
installer behavior.

## Users and External Systems

- A Windows desktop user controls ScreenNap through the system tray, global hotkeys, and blackout-window mouse actions.
- An operator may set the `SCREENNAP_LOG_DIR` environment variable to choose the log directory.
- Windows provides monitor topology, monitor bounds, display names, stable monitor identity when available, input events, and the current UI culture.
- The local file system stores daily application logs.
- The installer can create user-level shortcuts and a current-user Windows-startup entry.

## Required Behavior

### Application startup and lifetime

#### LIFE-1: ScreenNap starts without a main window

ScreenNap starts without displaying a main window and remains resident through a
system-tray icon and registered global hotkeys.

Decision owner: `requester` (G2, G3) — ScreenNap stays resident and is operated through
the tray and the hotkeys; it has nothing to show in a main window.

#### LIFE-2: Only one ScreenNap process runs at a time in a Windows session

A second launch in the same Windows session (the desktop a user signed in to) displays a
localized informational message and exits without affecting the running process, also
when the two launches run with different privileges (for example one of them elevated)
and the second cannot open what the first holds. Each Windows session (another user, or
another sign-in through Remote Desktop or user switching) runs its own ScreenNap. When
the check itself fails, for example because another program holds an object of the same
name, ScreenNap reports a startup failure (ERR-1).
When this message, or a startup-failure message (ERR-1, ERR-2), cannot be shown,
ScreenNap logs that failure and ends as it would have after the message.

Decision owner: `developer`. Reason: two processes in one session would compete for the
same hotkeys and tray, and each would neither see nor release the other's blackouts;
each session has its own desktop and monitors to protect. When the check fails ScreenNap
cannot tell whether another one runs, so it stops rather than risk the competition. A
message that cannot be shown changes nothing the process would do next.

#### LIFE-3: Normal shutdown releases everything ScreenNap holds

On normal shutdown, ScreenNap unregisters its global hotkeys, removes its tray icon,
closes all blackout and identification windows, and releases its window resources.
When a blackout window cannot be closed at that point, ScreenNap logs the failure, shows
no notification, and ends; Windows removes the windows of the ended process.

Decision owner: `developer`. Reason: a hotkey, icon, or window left behind would keep a
key combination taken or a monitor covered after ScreenNap is gone. No notification is
shown because the tray icon is already removed and Windows removes the window anyway.

#### LIFE-4: Nothing persists across restarts

Blackout choices exist only for the current process lifetime; ScreenNap persists neither
blackout state nor user configuration across restarts.

Decision owner: `developer`. Reason: a blackout is chosen for the moment; restoring it
after a restart could cover a monitor the user is working on, and ScreenNap has no user
settings to keep, so it writes no state that could be left behind (G2).

#### LIFE-5: A close request from another process shuts ScreenNap down normally

When another process sends ScreenNap's windows a close request (as the installer does
before an update or uninstall), ScreenNap shuts down normally (LIFE-3), so the update or
uninstall can proceed without force-closing it (DIST-7 to DIST-9). The shutdown releases
what ScreenNap holds in the same way and logs no failure for what it released.

Decision owner: `developer`. Reason: an installer must be able to close a running
application gracefully instead of force-closing it, which could leave a monitor covered
or a file locked.

### Processing and timing

#### RUN-1: ScreenNap handles one event at a time

ScreenNap handles every menu command, hotkey, mouse action, timer, and display change
one at a time, in the order Windows delivers them, so no event changes blackout, overlay,
or tray state while ScreenNap decides another. Only one ScreenNap process runs (LIFE-2).

Decision owner: `developer`. Reason: every decision then sees a consistent state, so no
two events can, for example, both create a blackout for the same monitor (INV-2).

#### RUN-2: Startup values stay fixed while ScreenNap runs

The Windows UI language, the `SCREENNAP_LOG_DIR` value, and the set of hotkeys that could
be registered are read once at startup. A change to any of them takes effect at the next
start; a hotkey another application held at startup stays unavailable until then.

Decision owner: `developer`. Reason: reading them once keeps a run's behavior consistent
and spares ScreenNap from watching for their changes while resident (G2).

#### RUN-3: Every input from the user's session is the user's action

The tray-icon, menu, hotkey, display-change, and timer messages ScreenNap acts on may
come from any process of the user's Windows session, and ScreenNap treats each as the
user's or Windows' own. The `SCREENNAP_LOG_DIR` value comes from the environment the user
or an administrator sets. No input decides an identity, a permission, or another effect
the user may not choose.

Decision owner: `developer`. Reason: any process of the session can already act as the
user (for example by sending input), so checking a message's sender would protect
nothing; every effect ScreenNap has is one the user may choose anyway.

### Monitor discovery, names, and numbering

#### MON-1: Monitors are enumerated when they are needed

ScreenNap enumerates the currently active monitors whenever the tray menu opens, whenever
a monitor item of the menu is selected for a monitor without a live blackout (MENU-6),
whenever a monitor hotkey is handled, whenever identification overlays are requested, and
after a display configuration change settles.

Decision owner: `developer`. Reason: monitors can change at any time; enumerating at the
moment of use keeps numbers and bounds current without watching the monitors while idle
(G2).

#### MON-2: Monitors are numbered from one in enumeration order

Monitors receive one-based numbers in the order returned by the current enumeration.
These numbers drive menu accelerators, monitor hotkeys, and identification overlays.

Decision owner: `developer`. Reason: one numbering shared by the menu, the hotkeys, and
the overlays lets the user learn a monitor's number from its overlay and use it
everywhere; Windows' enumeration order is the order available without further input.

#### MON-3: Monitor names fall back in a fixed order

A monitor name is the preferred Windows friendly name when available, then a secondary
Windows display-device name, then the display device path with a leading `\\.\` prefix
removed.

Decision owner: `developer`. Reason: the user tells monitors apart by the most readable
name Windows offers, and the device path always exists as a last resort.

#### MON-4: A monitor record carries bounds, resolution, primary state, and identity

Each monitor record includes its full monitor bounds, resolution, primary-monitor state,
and physical identity (MON-7) when Windows reports the monitor's display path. A monitor
whose display path ScreenNap could not read has an unknown identity instead (MON-8).

Decision owner: `developer`. Reason: the bounds are what a blackout covers, the
resolution and primary state describe the monitor in the menu, and the identity lets a
blackout follow its monitor (DISP-3).

#### MON-7: A physical monitor is identified by its serial number, or by its connection

Two monitor records denote the same physical monitor when their EDID manufacturer ID,
product code, and serial number are equal, for a monitor whose EDID carries a serial
number. A monitor whose EDID carries no serial number, or whose EDID cannot be read, is
identified by the display connection it is attached to. Two monitors of the same model
are therefore told apart, and a monitor with a serial number keeps its identity when it
is attached to another connection. The serial number is the EDID's serial-number text
when the EDID carries one, and otherwise its numeric serial number when that is not zero.
A monitor has a physical identity whenever Windows reports its display path, whether or
not Windows also reports a friendly name.

An EDID shorter than its 128-byte base block, or one that does not begin with the EDID
header, counts as an EDID that cannot be read. The serial-number text is the first
serial-number descriptor's text, read as ASCII up to its line-feed terminator, with
surrounding white space removed; an empty text counts as no text.

Decision owner: `developer`. Reason: two monitors of the same model must be told apart,
and a monitor that carries a serial number keeps its pending restoration when it moves to
another connection; the alternatives weighed are in
`docs/adr/0005-monitor-identity-by-serial-number-or-connection.md`. Bytes that are not an
EDID identify nothing, so the connection identifies that monitor; the text rules follow
the EDID standard's descriptor layout, so the same monitor yields the same text every
time.

#### MON-8: A monitor whose display path cannot be read has an unknown identity

When ScreenNap cannot read the display configuration, every monitor of that enumeration
has an unknown identity. When the configuration changes while ScreenNap reads it, ScreenNap
reads it again, at most three attempts in all, and then treats it as unreadable. When
ScreenNap reads the configuration but cannot read one of its display paths, or a path
reports a blank device name or connection, every monitor whose display path it did not
read has an unknown identity. An unknown identity differs from having no physical
identity (MON-4): Windows reported a display path for no such monitor, whereas the
display path of a monitor with an unknown identity may exist unread. A monitor with an
unknown identity never denotes a live blackout or a desired monitor (MENU-10, DISP-8,
ERR-13), and the failure is logged.

Decision owner: `developer`. Reason: treating an unread identity as no identity matched a
connected monitor to nothing, so a reconciliation closed the blackout of a monitor still
connected and a toggle could create a second blackout on a blacked-out monitor (WIN-6,
INV-2). The three attempts cover the configuration changing between the two calls that
read it, which display-change bursts make likely, while bounding the work of one event;
no external constraint depends on the number three.

#### MON-9: An enumeration that fails or leaves a monitor out is incomplete

An enumeration is incomplete when the enumeration itself fails (MON-6) or leaves out a
monitor whose information cannot be obtained (MON-5). In an incomplete enumeration a
monitor may be missing and the numbers after it may belong to other monitors, so ScreenNap
acts on it as MENU-11, HK-2, IDN-6, and DISP-8 state.

Decision owner: `developer`. Reason: acting on an incomplete list as if it were complete
would close blackouts of monitors that are still connected and let a hotkey act on a
different monitor than its number named.

#### MON-5: One monitor's failure does not hide the others

Failure to obtain information for one monitor does not prevent other monitors from being
returned. The monitor whose information cannot be obtained is left out of the
enumeration, and the monitors after it take the following one-based numbers (MON-2).

Decision owner: `developer`. Reason: one monitor that cannot be read should not keep the
user from the others; the enumeration is marked incomplete (MON-9).

#### MON-6: A failed enumeration uses the monitors found before the failure

When the enumeration itself fails, ScreenNap uses the monitors it obtained before the
failure, possibly none, and logs the failure. The enumeration is incomplete (MON-9).
With no monitor, the menu holds only the version item, a separator, the incomplete-list
item (MENU-11), a separator, and `Exit` (MENU-8).

Decision owner: `developer`. Reason: the monitors already found are still accurate, and
the user still needs the menu to exit.

### Tray icon and tooltip

#### TRAY-1: The idle tray shows the normal icon and tooltip

With no live blackout windows, ScreenNap uses the normal tray icon and the localized
tooltip `ScreenNap`.

Decision owner: `developer`. Reason: the icon tells at a glance that no monitor is
blacked out.

#### TRAY-2: The active tray shows the active icon and the blackout count

With one or more live blackout windows, ScreenNap uses the active tray icon and a
localized tooltip containing the live blackout count.

Decision owner: `developer`. Reason: the user sees without opening the menu that a
blackout is live, even when it covers a monitor they are not looking at.

#### TRAY-3: The tooltip fits the Windows limit

The tooltip does not exceed the Windows notification-icon limit of 127 characters.

Decision owner: `developer`. Reason: Windows holds no longer tooltip, so keeping within
the limit keeps the update from failing.

#### TRAY-4: Either mouse button opens the context menu

Either a left-button release or a right-button release on the tray icon opens the
context menu at the current cursor position.
When the cursor position cannot be obtained, the menu opens at screen coordinates
(0, 0), and the failure is logged.

Decision owners: opening the menu from the tray is `requester` (G3). Opening it with
either button is `developer`: the icon has no other action, so either click reaches the
menu. Opening at (0, 0) is `developer`: a menu in the corner still lets the user act.

#### TRAY-5: The tray icon returns after the taskbar is recreated

When the Windows taskbar is recreated (for example after Explorer restarts), ScreenNap
adds its tray icon again, with the icon and tooltip of the current live blackout count.
When the icon cannot be added at once, ScreenNap tries again as at startup (ERR-2).
When ScreenNap cannot register at startup for the taskbar's notification, it logs the
failure and keeps running without adding the icon again.

Decision owner: `developer`. Reason: without the icon the user loses the menu and the way
to exit (G3), so a recreated taskbar is treated as startup is. Without the notification
ScreenNap cannot learn that the taskbar was recreated; stopping at startup for that would
deny every other function for a rare later event.

#### TRAY-6: A notification fits the Windows limits

A tray notification's text is cut to its first 255 characters and its title to its first
63 characters, the Windows notification-icon limits.
A notification raised while ScreenNap has no tray icon (before it is added, or while it is
being added again) is not shown and is logged.

Decision owner: `developer`. Reason: Windows holds no longer text, and the start of a
notification names what failed. Without an icon Windows has no place to show the
notification; the log keeps it for diagnosis.

#### TRAY-7: The tray icon is sharp at the display scaling

The tray icon is drawn from the icon image whose size is the one Windows uses for small
icons at the primary monitor's scaling when ScreenNap starts (16 pixels at 100%, 24 at
150%, 32 at 200%), or from the next larger image when the icon has no image of exactly
that size, so Windows never stretches a smaller image; when the icon has no image that
large, its largest image is used. Like the other startup values (RUN-2), a later change
of the scaling takes effect at the next start. When the scaling cannot be read, the icon
is drawn at its 100% size and the failure is logged.

Decision owner: `developer`. Reason: shrinking a larger image keeps the icon sharp, while
stretching a smaller one blurs it; the largest image blurs least when none is large
enough. The 100% size is the size every display can show.

### Context menu

#### MENU-1: The menu opens with the version item and a separator

The menu opens with a disabled version item, followed by a separator, before the monitor
items.

Decision owner: `developer`. Reason: the version is where a user looks when reporting a
problem (VER-4); the order is a presentation convention.

#### MENU-2: The menu never shows two consecutive separators

The menu never contains two consecutive separators.

Decision owner: `developer`. Reason: an empty section between two separators looks like a
missing item.

#### MENU-3: Every monitor is listed before the actions

The menu lists every currently enumerated monitor before its action items.

Decision owner: `developer` (presentation order).

#### MENU-4: A monitor item describes its monitor

Each monitor item contains its one-based accelerator number, friendly name, resolution
in physical pixels, localized primary marker when applicable, and localized active marker
when blacked out. The friendly name appears exactly as Windows reports it; an `&` in it
is shown as an `&` and never becomes an access key.

Decision owner: `developer`. Reason: the number matches the hotkey and overlay (MON-2),
and the name, resolution, and primary marker tell two monitors apart; a name from
Windows is text, not a menu instruction.

#### MENU-5: A blacked-out monitor's item is checked

A live blackout monitor item is checked.

Decision owner: `developer`. Reason: the check shows each monitor's state at a glance.

#### MENU-6: Selecting a monitor item toggles that monitor

Selecting a monitor item toggles the blackout for the monitor the item represented when
the menu opened. When that monitor has a live blackout, the blackout closes. Otherwise
the blackout covers that monitor as the current enumeration reports it, so a display
change while the menu was open never leaves the blackout at the monitor's earlier bounds
(WIN-1); when the current enumeration no longer lists that monitor, selecting the item
does nothing, as for a hotkey without a monitor (HK-2). When no monitor of the current
enumeration denotes that monitor and the enumeration is incomplete (MON-9) or has a
monitor with an unknown identity (MON-8), ScreenNap cannot tell whether that monitor is
still present, so selecting the item changes no blackout and is reported (ERR-13).

Decision owners: toggling a monitor from the menu is `requester` (G1, G3). Acting on the
current enumeration and doing nothing for a monitor that is gone are `developer`: the
blackout must cover the monitor as it is now, and a monitor that left needs no blackout.
Refusing when the monitor cannot be told apart is `developer`: acting could create a
second blackout on it (INV-2).

#### MENU-7: Release All appears only while a blackout is live

`Release All` appears only while at least one live blackout window exists, and selecting
it attempts to close every live blackout window.

Decision owner: `developer`. Reason: the item only does something while a blackout is
live, and the menu stays short otherwise.

#### MENU-8: Exit always appears and shuts ScreenNap down

`Exit` always appears, including when no monitor is available, and terminates the
application through normal shutdown.

Decision owner: `developer`. Reason: the user can always end ScreenNap from the tray
(G3), whatever the monitors report.

#### MENU-9: Monitors beyond the ninth keep their numbers

With ten or more monitors, every monitor is listed with its one-based number; the
accelerator of a number with two or more digits is its first digit. A menu command that
matches no item of the menu snapshot does nothing.

Decision owner: `developer`. Reason: the numbers stay the ones the overlays show (MON-2),
and Windows menus take one character as an access key. A command for no item refers to
a menu that no longer applies.

#### MENU-10: A monitor with an unknown identity is listed disabled

The item of a monitor with an unknown identity (MON-8) shows its number, name,
resolution, and primary marker, is disabled, and is neither checked nor marked active.

Decision owner: `developer`. Reason: ScreenNap cannot tell whether one of its blackouts
covers that monitor, so it neither claims a state it does not know nor offers a toggle
that could create a second blackout on the monitor (INV-2).

#### MENU-11: A menu built from an incomplete reading says so

When the menu's enumeration is incomplete (MON-9) or has a monitor with an unknown
identity (MON-8), the menu shows, after the monitor items and separated from them, a
disabled item stating that some monitors could not be read and asking the user to open
the menu again.

Decision owner: `developer`. Reason: the user who opened the menu sees why a monitor is
missing or disabled and what to do next, in the menu they are looking at.

### Version display

#### VER-1: The version item shows the product version

The context menu's version item reads `ScreenNap X.Y.Z`, using the product version the
application was built with, with no build metadata.

Decision owner: `developer`. Reason: a user can learn which release they run, and the
version reads as the release is named.

#### VER-2: The version item is disabled

The version item is visible, and selecting it does nothing.

Decision owner: `developer`. Reason: it is information, not an action.

#### VER-4: The context menu is the only version display

There is no about window, and ScreenNap accepts no command-line options.

Decision owner: `developer`. Reason: the menu already shows the version wherever the user
can operate ScreenNap; ScreenNap is operated through the tray and hotkeys (G3), so it has
no command line to show a version on.

### Blackout activation and state

#### BLK-1: Activating a monitor creates one blackout window

Activating a monitor creates one blackout window for that monitor. A failed window
creation leaves the monitor inactive.

Decision owners: blacking out a chosen monitor is `requester` (G1). Leaving a monitor
inactive after a failed creation is `developer`: ScreenNap never claims a blackout that
does not cover the monitor.

#### BLK-2: Selecting an active monitor again closes its blackout

Selecting an active monitor again attempts to close its blackout. If closing fails, the
monitor remains active and retains its desired blackout state.

Decision owners: ending a blackout by choosing the monitor again is `requester` (G1).
Keeping the state after a failed close is `developer`: the state stays true to what
covers the monitor.

#### BLK-3: Monitors are blacked out independently

Multiple monitors may be blacked out simultaneously and controlled independently.

Decision owner: `requester` (G1) — the user chooses each monitor.

#### BLK-4: Release All closes every blackout it can

`Release All` attempts to close every live blackout and clears restoration intent for
every successfully closed window. It also clears the desired state of every disconnected
monitor waiting for restoration (DISP-4), so no monitor is blacked out again when it
reconnects. A window that cannot be closed remains active and, when it has a physical
identity, retains only its own desired state.

Decision owner: `developer`. Reason: one action ends every protection the user set up,
including pending ones, while a window that stays keeps its state true.

#### BLK-5: The tray follows the live blackout count

The tray state is updated whenever the live blackout count changes.
When Windows rejects an icon, tooltip, or notification update, ScreenNap logs the
failure and the tray keeps what it showed before; the next change of the live blackout
count tries the update again.

Decision owner: `developer`. Reason: the tray reflects the state (INV-3); the next change
carries the whole state, so retrying then needs no timer while idle (G2).

### Blackout window behavior

#### WIN-1: A blackout covers its whole monitor in black

A blackout window covers the selected monitor's full bounds, including the taskbar area,
with pure black.

Decision owner: `requester` (G1) — pure black turns OLED pixels off, which is what
protects the panel.

#### WIN-2: A blackout stays on top without taking focus

The window remains above ordinary windows without taking keyboard focus or appearing in
the taskbar or Alt+Tab.

Decision owner: `developer`. Reason: the blackout keeps covering while the user works on
other monitors, keyboard input keeps going to the user's application (NFR-3), and the
blackout is never mistaken for an application window.

#### WIN-3: A blackout reasserts its topmost position every second

Every second, counted from the blackout's creation and never sooner, ScreenNap restores
the window's topmost position without moving, resizing, or activating it. Windows may
deliver a restoration later while it is busy with other messages.

Decision owner: `developer`. Reason: another program's topmost window can rise above the
blackout at any time; restoring every second keeps such a window visible only briefly,
while keeping the work of a live blackout small (G2). No external constraint depends on
the exact interval.

#### WIN-4: Double-click or right-click dismisses a blackout

A left-button double-click or a right-button release anywhere on the blackout window
dismisses it and clears the user's desired blackout state for that physical monitor.
When the window cannot be closed, the failure is reported (ERR-4).

Decision owner: `developer`. Reason: the blackout itself is the quickest way back, and it
works even when the blacked-out monitor holds the taskbar; a single left click does not
dismiss, so a stray click does not end the protection. The user ended this blackout on
purpose, so it is not restored.

#### WIN-5: The cursor hides over an idle blackout

The cursor hides when its position has not changed over the blackout window for 10
seconds: never sooner, and by the next topmost restoration (WIN-3) after that, so within
11 seconds. A later position change shows the cursor and restarts the inactivity period.
A blackout whose topmost restoration could not be started never hides the cursor.

Decision owner: `developer`. Reason: a still cursor is a bright spot on the black panel
that burns in like any other; 10 seconds keeps it visible while the user is moving it.
The check shares the topmost restoration's timer, so an idle blackout adds no timer of its
own (G2); no external constraint depends on the one-second margin.

#### WIN-7: A blackout of the primary monitor counts as a full-screen application

Because a blackout covers its whole monitor above every ordinary window (WIN-1, WIN-2),
Windows treats a blackout of the primary monitor as a full-screen application and holds
back notifications while it is live, as it does for any full-screen application; this
includes ScreenNap's own failure notifications (ERR-3 to ERR-8, ERR-13, ERR-14). A
blackout of another monitor does not change how Windows shows notifications.

Decision owner: `developer`. Reason: covering the whole monitor is the protection (WIN-1),
and Windows' handling of full-screen windows follows from it; avoiding it would mean
leaving part of the monitor uncovered.

#### WIN-6: Only the user and ScreenNap close a blackout

A blackout window ignores a close request another process sends to it. A blackout closes
only through the user's actions (WIN-4, MENU-6, MENU-7, HK-2), reconciliation for a
disconnected monitor (DISP-2), and ScreenNap's shutdown (LIFE-3, LIFE-5), so the monitor
stays protected as long as the user wants it blacked out.

Decision owner: `developer`. Reason: as stated, the monitor stays protected as long as
the user wants it.

### Display configuration changes and restoration

#### DISP-1: Display changes are debounced

ScreenNap reconciles blackout state once no display-change notification has arrived for
500 milliseconds: each notification restarts the wait, and reconciliation never starts
sooner, though Windows may deliver it later while it is busy with other messages. Each
wait reconciles once, also when the wait's timer cannot be stopped afterwards.
When the debounce timer cannot be started, ScreenNap logs the failure and does not
reconcile for that notification; the next display-change notification starts the
debounce again.

Decision owner: `developer`. Reason: Windows reports one configuration change as a burst
of notifications, and reconciling a configuration still changing would close and
recreate blackouts needlessly; 500 milliseconds groups a burst while keeping a
reconnected monitor's restoration prompt. No external constraint depends on the exact
value. A timer that cannot be stopped must not make ScreenNap reconcile again and again
without a change.

#### DISP-2: A blackout whose monitor is disconnected closes and stays desired

When a physical monitor with a live blackout is no longer present after reconciliation,
ScreenNap closes that blackout, so Windows never moves it onto another monitor, and the
monitor stays desired when it has a physical identity (DISP-4). Live blackouts are kept
per physical monitor (MON-7), so a display device path that moves to another monitor
never carries a blackout with it. When the blackout cannot be closed, ScreenNap logs the
failure, shows no notification, and tries again at the next reconciliation.

Decision owner: `developer`. Reason: as stated, a blackout never lands on a monitor the
user did not choose. The failed close is not the user's action, and the next
reconciliation repairs it.

#### DISP-8: A blackout no monitor can be matched to stays while the reading is uncertain

When the enumeration of a reconciliation is incomplete (MON-9) or has a monitor with an
unknown identity (MON-8), a live blackout that no monitor of that enumeration denotes is
neither closed nor moved, and a desired monitor is restored only on a monitor whose
identity is known. The next reconciliation decides again.

Decision owner: `developer`. Reason: the blackout's monitor may be the one ScreenNap could
not read, so closing the blackout could expose a monitor the user still wants protected
(WIN-6), and moving it could carry it onto another monitor (DISP-2).

#### DISP-3: A desired blackout follows its physical monitor

After reconciliation, ScreenNap recreates a missing desired blackout on the same physical
monitor when that monitor is present, even if its display device path changed.

Decision owner: `developer`. Reason: the user protects a panel, not a connection name.

#### DISP-4: A disconnected desired monitor is restored on reconnection

A disconnected desired monitor remains pending and is restored after a later display
change reconnects the same physical monitor. When several monitors are restored by one
reconciliation, the order of their restorations, and of their notifications (ERR-6), is
unspecified.

Decision owner: `developer`. Reason: a monitor the user wanted protected is protected
again without their action. Each restoration is independent and each notification names
its monitor, so nothing depends on their order.

#### DISP-5: A monitor without a stable identity is not restored

A monitor without a stable physical identity is not restored automatically after its
blackout window disappears.

Decision owner: `developer`. Reason: without an identity ScreenNap cannot tell that a
reconnected monitor is the same one, and could black out a monitor the user did not
choose.

#### DISP-6: Reconciliation never duplicates a blackout

Reconciliation does not create a second blackout for a monitor that has a live one, and
ignores monitors that are not desired.

Decision owner: `developer`. Reason: at most one blackout per monitor (INV-2), and only
the user chooses which monitors are blacked out.

#### DISP-7: A live blackout follows its monitor's bounds

After reconciliation, every live blackout covers the current full bounds of its monitor,
so a change of the monitor's resolution or position never leaves part of it uncovered
(WIN-1). When a blackout cannot be moved, ScreenNap logs the failure, shows no
notification, and tries again at the next reconciliation.

Decision owner: `developer`. Reason: as stated; the failed move is not the user's action,
and the next reconciliation repairs it.

### Global hotkeys

#### HK-1: Ctrl+Shift+Alt+1 through 9 are registered

ScreenNap registers `Ctrl+Shift+Alt+1` through `Ctrl+Shift+Alt+9` as non-repeating
global hotkeys. The digits of every ScreenNap hotkey (HK-1, HK-3) are the digit keys of
the keyboard's main row; the numeric keypad's digit keys are not hotkeys, because Windows
turns a keypad digit pressed with Shift into a navigation key.

Decision owners: global hotkeys are `requester` (G3). The combination is `developer`:
few applications use Ctrl+Shift+Alt, and a digit names the monitor's number (MON-2).
Non-repeating is `developer`: a held key toggles once, not back and forth.

#### HK-2: A numbered hotkey toggles its monitor

A numbered hotkey toggles the corresponding one-based monitor number in the current
enumeration; pressing a number for which no monitor exists does nothing. When the
enumeration is incomplete (MON-9), or the numbered monitor has an unknown identity
(MON-8), the hotkey changes no blackout and is reported (ERR-13).

Decision owners: toggling a monitor by hotkey is `requester` (G1, G3). The rest is
`developer`: a number without a monitor has nothing to act on, and in an incomplete
reading the number may name another monitor than the user expects.

#### HK-3: Ctrl+Shift+Alt+0 toggles identification overlays

ScreenNap registers `Ctrl+Shift+Alt+0` as a non-repeating global hotkey that toggles
monitor-identification overlays.

Decision owner: `developer`. Reason: the overlays show which number each monitor has, so
the user knows which hotkey to press; 0 is the digit no monitor hotkey uses.

#### HK-4: One hotkey's registration failure leaves the others working

Failure to register one hotkey does not prevent registration or use of the remaining
hotkeys.

Decision owner: `developer`. Reason: another application holding one combination should
not take the other hotkeys away.

#### HK-5: A second digit pressed with the first is ignored

While the digit key of the ScreenNap hotkey that ScreenNap last acted on is still held,
every other ScreenNap hotkey does nothing, so pressing two digits together acts only on
the digit pressed first.

Decision owner: `developer`. Reason: two digits pressed together are usually a slip, and
acting on both would toggle a monitor the user did not mean.

### Monitor-identification overlays

#### IDN-1: The identify hotkey shows an overlay on each monitor

When no identification overlay is visible, `Ctrl+Shift+Alt+0` enumerates the current
monitors and shows a centered overlay on each monitor.

Decision owner: `developer`. Reason: the user sees every monitor's number at once.

#### IDN-2: An overlay shows the monitor number

Each overlay is a black, topmost, non-activating tool window containing the monitor's
one-based number in large white text. It is 200 by 150 pixels at 100% scaling and grows
with the monitor's scale factor (for example 300 by 225 pixels at 150%), each side
rounded to the nearest pixel with halves rounded up; it is centered on its monitor, an
odd leftover pixel going to the right and bottom.
When the scale factor cannot be read, the overlay uses its 100% size and the failure is
logged.

Decision owner: `developer`. Reason: white on black reads from a distance without
lighting the panel more than needed, and scaling keeps the overlay the same physical
size on every monitor; the rounding makes the size the same on every run. The 100% size
is the size every display can show.

#### IDN-3: Overlays close themselves after three seconds

Identification overlays remain above ordinary windows, restoring their topmost position
every 250 milliseconds. All identification overlays close automatically three seconds
after the first overlay that could start the closing timer appeared, never sooner, though
Windows may deliver either later while it is busy with other messages. When no overlay
can start the closing timer, the overlays stay until the identify hotkey closes them
(IDN-4).

Decision owner: `developer`. Reason: three seconds gives the user time to read every
number without leaving the overlays over their work. The overlays restore their position
more often than a blackout (WIN-3) because they are shown for seconds only, so a window
covering one is hidden quickly at little cost. No external constraint depends on either
value.

#### IDN-4: The identify hotkey closes visible overlays

Invoking `Ctrl+Shift+Alt+0` while overlays are visible closes all overlays immediately.

Decision owner: `developer`. Reason: the same key shows and hides, like the monitor
hotkeys.

#### IDN-5: One overlay's failure does not stop the others

Failure to create one monitor's overlay does not prevent overlays from being created for
other monitors.

Decision owner: `developer`. Reason: one failure should not hide the other numbers.

#### IDN-6: No monitor means no overlay

When the enumeration finds no monitor, the identify hotkey shows nothing. When the
enumeration is incomplete (MON-9), the hotkey shows the overlays of the monitors found and
reports the incomplete reading (ERR-13).

Decision owner: `developer`. Reason: with no monitor there is nothing to show; an
incomplete reading leaves the user without some numbers, so they are told to try again.

#### IDN-7: Overlays appear above blackouts

An identification overlay on a blacked-out monitor appears above the blackout for as
long as the overlay is shown, so a blacked-out monitor can be identified.

Decision owner: `developer`. Reason: as stated.

### Localization

#### L10N-1: English and Japanese are provided

ScreenNap provides English default resources and Japanese resources selected through the
current Windows UI culture.

Decision owner: `developer`. Reason: the product owner works in Japanese, and English
serves every other user.

#### L10N-2: Other cultures receive English

A UI culture with no resources of its own receives the English default resources.

Decision owner: `developer`. Reason: English is the language most users of other cultures
can read.

#### L10N-3: All user-facing text is localized

Localized text covers menu actions, primary and active monitor markers, the
incomplete-list item, tray tooltips, the duplicate-instance notification, and every
failure notification.

Decision owner: `developer`. Reason: every text the user reads is in their language.

#### L10N-4: A failed resource lookup shows the resource key

When the lookup of a localized text fails — no resource set for the UI culture or its
parents can be loaded, or the resource set found holds no value for the text's key —
ScreenNap shows the text's resource key in its place.

Decision owner: `developer`. Reason: the key still tells the user and support which text
is meant, where a blank or a crash would tell nothing.

#### L10N-5: Numbers, hotkeys, versions, and logs are language-independent

Monitor numbers, hotkey combinations, the version item, log messages, and
identification-overlay numerals are language-independent. A log entry about a failure
names the failure by its exception type and, where Windows reports one, its error code,
never by a message Windows words in the display language.

Decision owner: `developer`. Reason: the same numbers and combinations work in every
language, and a log reads the same for every user, so whoever diagnoses a problem can
read it.

### Logging

#### LOG-1: Logs go to the configured or the default directory

ScreenNap writes logs to the directory named by the `SCREENNAP_LOG_DIR` environment
variable when it names an absolute directory path that can be created, and otherwise to
`%LocalAppData%\ScreenNap\Logs\` when that directory can be created. When Windows reports
no local application data folder, the default directory cannot be created.

Decision owner: `developer`. Reason: an operator can direct logs elsewhere, and the
default is the user's own local folder, writable without administrator rights and not
copied between machines. A path that is not absolute would depend on where ScreenNap was
started from, so no such path is used.

#### LOG-2: A rejected log directory is reported once

When `SCREENNAP_LOG_DIR` is set but is not an absolute path, or names a directory that
cannot be created, ScreenNap uses the default directory and writes one `WARN` entry that
names the rejected value, which of the two reasons applied, and the default directory
applied.

Decision owner: `developer`. Reason: an operator's mistake is rejected, not repaired, and
the entry says what to correct.

#### LOG-3: Log files are named by local date

Log files use the local date and the name `ScreenNap_yyyyMMdd.log`. ScreenNap's own log
files are exactly the files of this name: `ScreenNap_`, eight digits, and `.log`.

Decision owner: `developer`. Reason: one file per day makes a day's log easy to find and
old logs easy to remove, and the user's local date is the day they remember.

#### LOG-4: Log lines carry the local time with its UTC offset

Each line uses the culture-independent format
`yyyy-MM-dd HH:mm:ss.fff zzz [LEVEL] message`, where the time is local and `zzz` is its
offset from UTC (for example `+09:00`).

Decision owner: `developer`. Reason: the offset keeps each time unambiguous across
daylight-saving and time-zone changes, and one format reads the same everywhere.

#### LOG-5: Log levels are INFO, WARN, and ERROR

Log levels are `INFO`, `WARN`, and `ERROR`.

Decision owner: `developer`. Reason: three levels separate normal events, failures
ScreenNap worked around, and failures the user saw (ERR-9).

#### LOG-6: Operational events are logged

A successful startup logs the three-component application version; application
lifetime, monitor enumeration, blackout transitions, and display reconciliation also
produce operational log entries.

Decision owner: `developer`. Reason: when a user reports a problem, the log shows the
release and what ScreenNap did.

#### LOG-7: Logs older than seven days are deleted at startup and each new day

At startup, and when ScreenNap writes its first log entry of a new local date while it
keeps running, ScreenNap makes a best-effort attempt to delete its own log files (LOG-3)
whose last-write time is more than seven days before that moment. A file that cannot be
deleted is logged with a `WARN` entry, and the remaining files are still deleted. No
other file is deleted.

Decision owner: `developer`. Reason: ScreenNap stays resident for weeks, so deleting only
at startup would let logs accumulate without bound on a machine nobody watches; seven
days keeps the last week for diagnosis. Deleting only ScreenNap's own names leaves every
other file in an operator-chosen directory untouched.

#### LOG-8: Logging failures never stop ScreenNap

Directory creation, log writes, retention scans, and log deletion failures do not
terminate the application.

Decision owner: `developer`. Reason: logs serve diagnosis; protecting the monitors comes
first.

#### LOG-9: With no usable log directory, ScreenNap runs without logs

When neither the `SCREENNAP_LOG_DIR` directory nor the default directory can be created,
ScreenNap writes no log and shows no notification.

Decision owner: `developer`. Reason: as LOG-8; the user can do nothing about it at that
moment, and every other function works.

#### LOG-10: Log files are UTF-8 text with CRLF line ends

Log files are UTF-8 without a byte order mark, and each line ends with CRLF. Each line is
appended with one write, so a process ended during that write can leave its last line
incomplete.

Decision owner: `developer`. Reason: Windows tools read this text as it is, and one write
per line limits what an interruption damages to the last line.

#### LOG-11: An unset log directory is reported once

When `SCREENNAP_LOG_DIR` is not set or is empty, ScreenNap writes one `INFO` entry at
startup that names the variable, states that it is not set, and names the default
directory applied.

Decision owner: `developer`. Reason: the log says where it is and how to move it.

#### LOG-12: One day's log file stops growing at 10 MB

When a log entry would make that day's log file larger than 10 MB (10,485,760 bytes),
ScreenNap writes instead one `WARN` entry stating that the day's log has reached its size
limit, and writes no further entry to that file; logging resumes in the next day's file.
The limit entry itself may take the file past 10 MB.
When ScreenNap starts that day's file and cannot read the size of the file already there,
it counts that file as 0 bytes and writes one `WARN` entry stating that the size could
not be read, so that day's file stays below twice the limit.

Decision owner: `developer`. Reason: a failure repeating every few hundred milliseconds
would otherwise fill the disk within the seven days logs are kept (LOG-7); 10 MB keeps
hours of such entries for diagnosis while bounding the logs to about 80 MB in all.
Counting an unreadable size as 0 keeps the day's logs, which stopping the file would
lose, while still bounding the file; the entry tells whoever reads the log why the file
may be larger than the limit.

#### LOG-13: Two ScreenNap processes may share a log directory with losses

When two ScreenNap processes (in different Windows sessions) log to the same directory,
an entry whose write collides with the other process's write is lost silently (LOG-8),
and each process's retention (LOG-7) may delete files the other wrote.

Decision owner: `developer`. Reason: a shared log directory is an operator's choice that
ScreenNap does not need to coordinate; the files of both are ScreenNap's own, and
coordinating writes across processes would add work to every entry for a rare setup.

### Distribution and installer

#### DIST-1: The portable distribution is one self-contained executable

The portable distribution is a self-contained, single-file `ScreenNap.exe` that does not
require a separately installed .NET runtime.

Decision owner: `developer`. Reason: one file runs wherever it is copied, with nothing
else to install (NFR-4).

#### DIST-2: The installer installs per user on x64

The installer installs on x64 Windows only and refuses to install on any other
architecture, including Arm64 Windows, where ScreenNap would run under emulation. It
performs a user-level installation without requiring administrator privileges.

Decision owner: `developer`. Reason: ScreenNap is built and tested for x64 only (NFR-1),
and a user-level installation lets any user install it for themselves.

#### DIST-3: The installer installs the executable and the selected shortcuts

The installer installs `ScreenNap.exe`, creates a Start Menu shortcut when that task is
selected, and offers optional desktop-shortcut and current-user Windows-startup tasks.
The Start Menu task is selected by default; the desktop and startup tasks are not.

Decision owner: `developer`. Reason: the Start Menu is where users look for an installed
application; a desktop shortcut and starting with Windows change the user's environment,
so the user opts in.

#### DIST-4: The interactive installer offers to launch ScreenNap

The interactive installer offers to launch ScreenNap after installation.

Decision owner: `developer`. Reason: the user can start using it at once.

#### DIST-5: The installer user interface is English

The installer user interface is English.

Decision owner: `developer`. Reason: the installer's own messages exist in English, and
one language keeps them complete; the application itself is localized (L10N-1).

#### DIST-6: Uninstalling removes what the installer created

Uninstalling removes the installed files, the shortcuts, and the Windows-startup entry
the installer created. It also removes ScreenNap's own log files (LOG-3) from the default
log directory (LOG-1), and that directory and its `ScreenNap` parent when they are left
empty, because no retention runs once ScreenNap is gone (LOG-7). Any other file there,
and a directory named by `SCREENNAP_LOG_DIR`, is left untouched. A log file the
uninstaller cannot delete, for example one another program holds open, stays together
with the directories that hold it; the uninstall still succeeds and records the failure
in the uninstaller's own log.

Decision owner: `developer`. Reason: an uninstalled application leaves nothing of its own
behind, and deletes nothing that is not its own. A log file is not worth keeping the user
from removing the application, and the uninstaller's log tells why a file remained.

#### DIST-7: Uninstalling handles a running ScreenNap

When ScreenNap is running, the interactive uninstaller offers to close it and retry, to
retry after the user closes it, or to cancel; it never force-closes ScreenNap. A silent
uninstall asks ScreenNap to close without force-closing it and continues once ScreenNap
has exited; when ScreenNap is still running after that request, the silent uninstall
removes nothing and ends with a non-zero exit code. When the uninstaller cannot tell
whether ScreenNap is running, it continues. When it cannot show its question, it cancels
and removes nothing.

Decision owner: `developer`. Reason: force-closing could leave work unsaved, and a
non-zero exit lets a deployment run again later. A failed check must not keep the user
from uninstalling. Without the question, the user's choice is unknown, and cancelling
leaves an installation that can be uninstalled again.

#### DIST-8: Updating closes a running ScreenNap without restarting it

When ScreenNap is running, the interactive installer offers to close it before replacing
its files, and ScreenNap is not started again after the update unless the user chooses
the launch offered by DIST-4.

Decision owner: `developer`. Reason: files in use cannot be replaced, and the user decides
whether ScreenNap starts again.

#### DIST-9: A silent update never force-closes ScreenNap

A silent update asks a running ScreenNap to close without force-closing it and continues
once ScreenNap has exited. When ScreenNap is still running after that request, the silent
update replaces nothing and ends with a non-zero exit code, so a deployment can be run
again once ScreenNap has closed.

Decision owner: `developer`. Reason: as stated; force-closing could leave a monitor covered
or work unsaved.

## Inputs and Outputs

| Input | Observable output | Requirements |
|---|---|---|
| Tray-icon left or right button release | Context menu with the version item and the current monitors | TRAY-4, MENU-1 to MENU-11, VER-1, VER-2, ERR-14 |
| Monitor menu item | Blackout toggled for that menu entry | MENU-6, BLK-1, BLK-2, ERR-13 |
| `Release All` | All closable blackouts dismissed | MENU-7, BLK-4 |
| `Exit` | Normal application shutdown | MENU-8, LIFE-3 |
| `Ctrl+Shift+Alt+1` through `9` | Corresponding current monitor toggled when present | HK-1, HK-2, HK-5, ERR-13 |
| `Ctrl+Shift+Alt+0` | Identification overlays shown or dismissed | HK-3, IDN-1 to IDN-7, ERR-13 |
| Blackout-window left double-click or right-button release | That blackout dismissed by the user | WIN-4, ERR-4 |
| Cursor position changes over a blackout | Cursor restored and inactivity timer restarted | WIN-5 |
| Display configuration change | Desired blackout state reconciled after debounce | DISP-1 to DISP-8 |
| Taskbar recreated | Tray icon added again with the current state | TRAY-5 |
| Close request from another process | Normal application shutdown; a blackout window ignores it | LIFE-5, WIN-6 |
| `SCREENNAP_LOG_DIR` | Log directory | LOG-1, LOG-2 |
| Application and operational events | Daily English log entries when logging is available | LOG-3 to LOG-7, LOG-12 |

## Error Behavior

### Failures that stop ScreenNap

#### ERR-1: A startup failure is shown to the user

A failure during critical process or hidden-window initialization is logged when logging
is available, is reported to the user in a localized message box, and stops startup.

Decision owner: `developer`. Reason: without its hidden window ScreenNap can receive no
input, and with no tray icon yet a message box is the only way to tell the user.

#### ERR-2: A missing tray icon is shown to the user and stops ScreenNap

When the normal or active tray icon image cannot be loaded at startup, or the tray icon
cannot be added within 60 seconds of startup, ScreenNap logs the failure, reports it to
the user in a localized message box, and shuts down normally, because without a visible
tray icon the user has no way to open the menu or exit. When the icon cannot be added
at once, as when ScreenNap starts at sign-in before the taskbar is ready, ScreenNap
logs it and tries again every second for 60 seconds, and also whenever Windows reports
the taskbar created (TRAY-5) — such an extra try does not shorten the 60 seconds —
registering its hotkeys once the icon is added; when it cannot start the one-second
retry, it reports the failure at once. The same retry, and the same failure after 60
seconds, apply when the icon cannot be added again after the taskbar is recreated
(TRAY-5).

Decision owner: `developer`. Reason: as stated, without the icon the user cannot open the
menu or exit (G3); 60 seconds covers a taskbar that starts late at sign-in, and the
taskbar's own notification lets ScreenNap add the icon as soon as it can.

#### ERR-12: Losing Windows' messages is shown to the user and stops ScreenNap

When ScreenNap can no longer receive messages from Windows, it logs the failure, reports
it to the user in a localized message box, and shuts down normally, because it can no
longer react to the tray icon, the hotkeys, or the blackout windows.

Decision owner: `developer`. Reason: as stated.

### Failures of an operation that continue

The failures in this section follow an action the user took, so the user is told what
failed (`developer`: the user would otherwise believe the action happened). A tray
notification tells them without interrupting their work.

#### ERR-3: A blackout that cannot be created is reported

When a blackout window cannot be created for a monitor the user activated, no live or
desired blackout state is added, and a localized tray notification names the monitor.

Decision owner: `developer`. Reason: as this section states.

#### ERR-4: A blackout that cannot be closed is reported

When a blackout window cannot be closed after the user selects its monitor again, or
after the user dismisses it on the window (WIN-4), the corresponding live and desired
state is preserved, and a localized tray notification names the monitor.

Decision owner: `developer`. Reason: as this section states; the monitor stays covered,
so the state stays true.

#### ERR-5: Release All reports the blackouts it could not close

When `Release All` cannot close one or more blackout windows, a localized tray
notification states how many remain.

Decision owner: `developer`. Reason: as this section states.

#### ERR-6: A blackout that cannot be restored is reported

When reconciliation cannot recreate a desired blackout on a present monitor, a localized
tray notification names the monitor.

Decision owner: `developer`. Reason: the user asked for that monitor to be protected and
believes it is; the notification tells them it is not.

#### ERR-7: Hotkeys that cannot be registered are reported

When one or more hotkeys cannot be registered at startup, one localized tray notification
lists the hotkeys that are unavailable.

Decision owner: `developer`. Reason: the user would otherwise press a hotkey that does
nothing without knowing why; one notification keeps startup quiet.

#### ERR-8: Overlays that cannot show their number are reported

When an identification overlay cannot be created, or its number cannot be drawn as it
appears, for one or more monitors, one localized tray notification names those monitor
numbers. An overlay whose number cannot be drawn stays until the overlays close (IDN-3,
IDN-4). A later redraw of an overlay that fails is logged only.

Decision owner: `developer`. Reason: as this section states. A later redraw follows no
action of the user, and the number was already shown.

#### ERR-13: An action on monitors that cannot be read reliably is reported

When a monitor hotkey (HK-2), a monitor item of the menu (MENU-6), or the identify hotkey
(IDN-6) acts on an enumeration that is incomplete (MON-9) or on a monitor with an unknown
identity (MON-8), as those requirements state, one localized tray notification states
that ScreenNap cannot read the monitors at the moment and asks the user to try again
shortly.

Decision owner: `developer`. Reason: as this section states; the failure is usually
transient, so the user learns to retry.

#### ERR-14: A context menu that cannot be shown is reported

When the context menu cannot be created, or Windows cannot show it, a localized tray
notification states that the menu could not be opened and asks the user to click the
tray icon again.

Decision owner: `developer`. Reason: as this section states; the user clicked the icon
and saw nothing happen.

### Failures that are logged only

#### ERR-9: Detected failures are logged and unaffected operations continue

Detected failures in tray, menu (other than those ERR-14 reports), hotkey registration,
monitor enumeration, blackout topmost maintenance, or identification-window creation are
logged, and unaffected operations continue. A failure that leaves an operation the user
asked for undone (for example an identification overlay that cannot be created) is
logged at `ERROR`; any other failure after which ScreenNap continues is logged at
`WARN`.

Decision owner: `developer`. Reason: the level separates what the user saw fail from what
ScreenNap worked around, so a reader of the log finds the failures the user met first.

#### ERR-10: Maintenance and cleanup failures are logged without notification

Identification-overlay timers, topmost maintenance, a later redraw of an overlay, and
cleanup are best-effort operations: their failures are logged and do not notify the
user.

Decision owner: `developer`. Reason: these follow no action of the user, and the user
could do nothing about them.

#### ERR-11: Logging failures stay silent

A logging failure is silent to the user and never terminates ScreenNap.

Decision owner: `developer`. Reason: as LOG-8.

## Invariants

#### INV-1: ScreenNap never changes the display configuration

ScreenNap does not change monitor power, display layout, orientation, resolution, or
primary-monitor selection.

Decision owner: `developer`. Reason: covering a monitor with a window is undone at once
and leaves the user's windows where they were, whereas changing the configuration would
rearrange them.

#### INV-2: At most one blackout exists per monitor

At most one live blackout window exists for a physical monitor (MON-7) and, for a monitor
without a physical identity, for its display device path.

Decision owner: `developer`. Reason: a second blackout would need a second dismissal and
would miscount the live blackouts (INV-3).

#### INV-3: The tray always reflects the live blackout count

Every live blackout count change is reflected in the tray state.

Decision owner: `developer`. Reason: the tray is where the user checks the state
(TRAY-2).

#### INV-4: Only the user clears restoration intent

Only the user's actions clear a monitor's desired state: a dismissal (WIN-4), selecting
its item or hotkey again (MENU-6, HK-2), and Release All (BLK-4). A blackout closed for a
disconnected monitor keeps it desired (DISP-2) when the monitor has a physical identity.

Decision owner: `developer`. Reason: only the user decides that a monitor no longer needs
protection.

#### INV-5: Shutdown leaves nothing behind

Normal shutdown clears all in-memory blackout intent and closes all ScreenNap-owned
visible windows.

Decision owner: `developer`. Reason: nothing of ScreenNap keeps covering the screen after
it ends.

## Non-Functional Requirements

#### NFR-1: ScreenNap runs on supported x64 Windows

ScreenNap operates on x64 Windows systems supported by its self-contained runtime;
Arm64 Windows is not supported (DIST-2).

Decision owner: `developer`. Reason: x64 is the platform ScreenNap is built and tested
on.

#### NFR-2: ScreenNap stays idle when nothing is shown

When no blackout or identification overlay is active, ScreenNap remains idle until it
receives user or display events; periodic maintenance is limited to live blackout
windows and visible identification overlays.

Decision owner: `requester` (G2).

#### NFR-3: ScreenNap's windows never steal focus

User-facing blackout and identification windows do not steal focus.

Decision owner: `developer`. Reason: the user keeps typing into their application while
a blackout or overlay appears.

#### NFR-4: The distribution has no external runtime package

The distributed application has no external runtime package dependency.

Decision owner: `developer`. Reason: nothing besides ScreenNap has to be installed or kept
up to date for it to run.

## Out of Scope

- Powering monitors off or changing Windows display configuration
- Scheduled blackout or whole-application idle detection
- A clock or other content rendered on a blackout window
- DDC/CI monitor control
- User-configurable hotkeys, cursor timeout, identification duration, or topmost intervals
- Persisting blackout selections or application settings across process restarts
- Keyboard access to the tray icon and its menu; they respond to the mouse (TRAY-4)
- What happens when the Windows session ends (sign-out, restart, shutdown): Windows ends
  ScreenNap there, and whether ScreenNap's normal shutdown runs is unspecified; nothing
  is lost, because nothing persists (LIFE-4)
- Covering the secure desktop (the lock screen and elevation prompts) and full-screen
  applications that take exclusive control of a display; Windows draws no ordinary
  window there
