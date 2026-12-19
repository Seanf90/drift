<p align="center"><img src="assets/drift.svg" width="96" alt="Drift icon"></p>

# Drift

A tiny Windows app that puts your PC to **sleep**, **hibernates** it or **shuts it down** after a countdown, for when you fall asleep watching videos.

## Download

Grab the latest version from the [Releases](../../releases) page. There are two builds:

| File | Size | Needs |
| --- | --- | --- |
| `Drift-vX.Y.Z-win-x64.exe` | ~220 KB | The free [.NET 10 Desktop Runtime](https://dotnet.microsoft.com/download/dotnet/10.0). Windows offers to install it on first launch if it is missing. |
| `Drift-vX.Y.Z-win-x64-standalone.exe` | ~75 MB | Nothing: runs on any 64-bit Windows 10 or 11 PC. |

There's no installer. Put the `.exe` anywhere and run it.

### "Windows protected your PC"

Drift isn't code-signed (signing costs money every year), so Windows SmartScreen may warn you the first time you run it. Click **More info → Run anyway**. The source is all here if you'd rather build it yourself.

## Using it

1. Choose **Sleep**, **Hibernate** or **Shut down** at the top.
2. Click a preset (**15 / 30 / 60 / 90** minutes), or type any number of minutes (1–1440) in the **Other** box and press Enter or click its arrow.
3. Minimize the window to tuck Drift into the system tray. Hover the tray icon to see the time left. Click it to reopen the window. Right-click it for **Open / Cancel timer / Exit**.

Other things to know:

- **Closing the window cancels the timer.** The timer only runs while Drift is open or minimized.
- **Force close apps** (appears when Shut down is selected, on by default) stops an app with unsaved work from holding up the shutdown all night. Untick it if you have something open that you don't want to lose.
- There's no warning before the action happens.
- If the PC goes to sleep some other way while a timer is running (for example, through Windows' own sleep setting), the timer is cancelled, so your PC never shuts down seconds after you wake it up.
- Only one copy of Drift runs at a time. Opening it again brings the existing window forward.
- It follows the Windows light/dark theme and accent colour, with a native Windows 11 look.

## Building from source

You need the [.NET 10 SDK](https://dotnet.microsoft.com/download/dotnet/10.0).

```sh
dotnet test                                   # run the tests
dotnet run --project src/Drift -- --dry-run   # run without really sleeping or shutting down
```

`--dry-run` shows a message saying what Drift *would* have done instead of doing it. Use it whenever you're testing.

The icon is drawn in `assets/drift.svg`. `dotnet run tools/make-icon.cs` re-renders `src/Drift/Assets/drift.ico` from the same shape (update both if you change it).

### Releasing

Push a version tag and GitHub Actions does the rest: it runs the tests, builds both `.exe` files and attaches them to a new GitHub Release.

```sh
git tag v0.1.0
git push origin v0.1.0
```

## License

[MIT](LICENSE)
