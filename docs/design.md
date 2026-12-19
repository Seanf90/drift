# Drift — design

A lightweight Windows app that sleeps, hibernates or shuts down the PC after a countdown.
Public on GitHub, MIT licensed.

## Stack

- C# / WPF on .NET 10, using WPF's built-in Fluent theme (`ThemeMode.System`) for a native Windows 11 look: Mica, rounded controls, the system accent colour, light/dark.
  - The theme API is still marked experimental (`WPF0001`, suppressed where it's used).
  - On Windows 10 the same controls draw on a solid background (no Mica).
- The tray icon uses WinForms' `NotifyIcon`, because WPF has none of its own.

## Window

A small fixed-size window (360 px wide, no maximize) with the standard title bar. It looks clean and light: no row labels, and the accent colour only on the selected action and the custom box's start arrow.

- **Idle**
  - Segmented control: **Sleep** (default) | **Hibernate** | **Shut down**. The selected segment uses the accent colour.
  - **"Force close apps"** checkbox, ticked by default. It applies to Shut down only, so it's shown only while Shut down is selected.
  - One row of round "pill" buttons: **15 | 30 | 60 | 90**, which start the timer straight away (screen readers hear "15 minutes" and so on). The fifth pill is the custom box, **[Other  min]** (whole numbers 1–1440). Enter starts it, as does a small accent arrow that appears inside the pill once something is typed.
  - An invalid custom value turns the pill's border red and shows "Enter 1–1440 minutes" in small red text below.
- **Running**: the idle controls are replaced by a modest status line, e.g. "Sleep in 23:41", and a **Cancel** button. The window shrinks to fit and goes back to the idle controls when the timer ends or is cancelled.
- **Cancelled because the PC slept**: a dismissible info bar at the top: "Timer cancelled / The PC went to sleep."
- Follows the Windows dark/light theme. The tray menu (WinForms) follows it too (`Application.SetColorMode(System)`).
- No settings are persisted between runs.

## Behaviour

- **Closing** the window cancels any timer and exits.
- **Minimizing** always hides to the system tray (timer running or not). The tray icon itself shows no time.
  - Left-click: restore window.
  - Right-click menu: **Open / Cancel timer / Exit**.
  - Hover tooltip shows time remaining, e.g. "Sleep in 23 min".
- No warning before the action fires.
- If the PC resumes from sleep/hibernate while a timer is running (for any reason), the timer is **cancelled**.
- After the action fires, the timer resets to idle.
- Single instance: launching again brings the existing window forward.
- Never starts with Windows; no option to do so.
- Sleep must really sleep even when hibernation is enabled (the naive `SetSuspendState` / `rundll32 powrprof` approach hibernates in that case).

## Testing

- Countdown logic unit-tested against a fake clock.
- `--dry-run` flag: shows what would have happened instead of performing the power action.

## Distribution

- GitHub Actions: on a `v*` tag, run tests, build and attach to a GitHub Release:
  - framework-dependent single file (~200 KB, needs .NET 10 Desktop Runtime);
  - self-contained single file (~75 MB, runs anywhere on Windows 10/11).
- Not code-signed; README explains the SmartScreen "Windows protected your PC" prompt.
- Icon: simple crescent moon, drawn as SVG and converted to `.ico` (legible at 16 px).
- Default branch: `main`.
