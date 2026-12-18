# Desktop-Schedule-Management

A schedule manager that puts a character on the Windows desktop. The user interacts with the character, and it collects, sorts, and shows the notifications that come into Windows.

## Environment
- Unity 6000.3.19f1, 2D URP, Input System. Windows only (Win11).
- The git repo root is this folder (the Unity project root).
- Work style: mostly driven from a phone on the commute, connecting to this PC (Remote Control). Keep each task small enough to finish and verify in one commute.

## Planned structure (proposed, to be confirmed while building)
- **Desktop overlay**: borderless, transparent, always-on-top window via Win32 (user32/dwmapi P/Invoke). Click-through outside the character's area.
- **Character**: sprite/Aseprite animation; states such as idle, drag, react to notification.
- **Notification collection**: Windows notifications → an internal event model.
  - Option A: `UserNotificationListener` (WinRT). Requires package identity, so it's hard to call directly from Unity → likely a separate .NET helper process + IPC.
  - Option B: read `%LocalAppData%\Microsoft\Windows\Notifications\wpndatabase.db` (SQLite) read-only. No identity needed, but it's an undocumented format.
  - Validate with a prototype, then decide.
- **Schedule/storage**: local JSON (or SQLite) storage; alarms.
- Keep Windows-only code (P/Invoke, notifications) behind interfaces so the core logic can be tested in EditMode tests.

## Rules
- Never record user activity: no per-day logs of input/idle time, away status, foreground apps or window titles, focus time or completion. At work this could be read as attendance or performance data. Momentary use (e.g. putting the character to sleep when idle) is fine as long as nothing is stored. See `docs/ARCHITECTURE.md` §0.
- Platform-specific code goes in `#if UNITY_STANDALONE_WIN && !UNITY_EDITOR` or behind a separate adapter, so the Editor still works.
