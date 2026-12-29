# Desktop-Schedule-Management

Neko Schedule (formerly Desktop Schedule): a schedule manager that puts a character on the Windows desktop. The user interacts with the character, and it collects, sorts, and shows the notifications that come into Windows.

## Environment
- Unity 6000.3.19f1, 2D URP, Input System. Desktop app: Windows (Win11). Companion mobile app (Android, iOS) for viewing and sharing schedules is planned in the same project; see `docs/ARCHITECTURE.md` "모바일 연동".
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
- Before any code change, read `docs/CODE_GUIDE.md` (assembly map, shared helpers to reuse instead of copying, duplicate/dead-code/performance rules) and, for UI work, `docs/UI_GUIDE.md`; for messenger notifications (incl. messengers like KakaoTalk that use their own pop-ups, and fixing them after a messenger update), `docs/MESSENGER_SIGNALS.md`. When you add a shared helper, add it to CODE_GUIDE §2. For a release (version, build, zip, GitHub release, third-party notices), follow `docs/RELEASE.md`.
- Never record user activity automatically: no per-day logs of input/idle time, away status, foreground apps or window titles, or focus time, and no counts or statistics built from them. At work this could be read as attendance or performance data. Momentary use (e.g. putting the character to sleep when idle) is fine as long as nothing is stored. The one exception is what the user writes and checks off themselves: a to-do they mark done keeps its done time and stays viewable by day in the Day tab, and they can delete it. Don't add totals, streaks or reports on top of it. See `docs/ARCHITECTURE.md` §0.
- Platform-specific code goes in `#if UNITY_STANDALONE_WIN && !UNITY_EDITOR` (mobile: `UNITY_ANDROID` / `UNITY_IOS`) or behind a separate adapter, so the Editor still works. Core, Data and Character are shared by desktop and mobile: no Windows-only APIs there.
- No developer-run server: devices sync only through the user's own Google Drive appDataFolder (no direct same-Wi-Fi connection: work networks usually block it). Never ship OAuth client secrets, FCM server keys or service-account keys in a build (mobile uses PKCE).
