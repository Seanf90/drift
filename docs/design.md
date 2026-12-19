# Drift — design

A lightweight Windows app that sleeps, hibernates or shuts down the PC after a countdown.
Public on GitHub, MIT licensed.

## Stack

- C# / WinForms on .NET 10.

## Window

- Action radio buttons: **Sleep** (default) / **Hibernate** / **Shut down**.
- Preset buttons: **15 / 30 / 60 / 90 min**, plus a custom minutes box (whole numbers 1–1440). Enter in the box starts the timer.
- **"Force close apps"** checkbox, ticked by default; applies to Shut down only.
- While running: shows time remaining and a **Cancel** button.
- Follows the Windows dark/light theme (`Application.SetColorMode(System)`); fall back to light if rendering is broken.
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
  - self-contained single file (~50–70 MB, runs anywhere on Windows 10/11).
- Not code-signed; README explains the SmartScreen "Windows protected your PC" prompt.
- Icon: simple crescent moon, drawn as SVG and converted to `.ico` (legible at 16 px).
- Default branch: `main`.
