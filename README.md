# Meridian

An original, MIT-licensed Windows download manager. **0.2.0 engineering preview.** Built from scratch; no IDM source code, branding, assets, or private protocols are used.

This is the first functional version, not a production-ready IDM replacement. It contains a real HTTP download engine, WPF application, SQLite persistence, Chrome MV3 extension, native messaging bridge, and Inno Setup recipe. See `docs/VALIDATION.md` for exactly what has been executed and what remains Windows-only.

## What is implemented

- HTTP/HTTPS downloads, up to 16 segments for suitable servers, manual pause/resume/cancel/retry.
- Strong ETag + exact Content-Range validation, safe full-transfer fallback, redirects, bounded retries and stalled-read timeouts.
- One active download with multiple parallel connections; FIFO queue skips future-scheduled jobs.
- Per-download aggregate speed limit, progress, current speed and estimated remaining time.
- Local start-time scheduling while the app is open; interrupted jobs reopen paused.
- Default destination, file category subfolders, collision-resistant filenames, persistent history and settings.
- WPF native download dialog, light/dark themes, keyboard controls, subtle reduced-motion-aware entrance animation.
- Chrome opt-in automatic interception for supported **direct file links**, manual right-click handoff, hostname exclusions, fallback to ordinary browser navigation when handoff is declined/unavailable.
- Chrome origin allowlist, same-user Windows named pipes, bounded JSON messages, no cookies or authorization headers, DPAPI-encrypted history payloads (including signed URLs).

## Build and run on Windows

Requirements: Windows 10/11 x64, .NET 10 SDK, Chrome. Node 22+ runs the extension tests. Inno Setup 6 compiles the installer. The published app is self-contained and does not require a separately installed .NET runtime.

From PowerShell in the extracted project folder:

```powershell
dotnet build Meridian.slnx -c Release
dotnet run --project tests/Meridian.Tests -c Release
node --test tests/extension.test.mjs
dotnet run --project src/Meridian.Desktop
```

To create the app, extension ZIP, and Windows setup executable:

```powershell
.\scripts\Build.ps1 -Installer
```

Outputs:

- `artifacts/app/Meridian.exe` — self-contained Windows app.
- `artifacts/Meridian-Chrome-0.2.0.zip` — unpacked-extension distribution package.
- `artifacts/Meridian-Setup-0.2.0-x64.exe` — generated only when Inno Setup succeeds.

There is no code signing or Web Store publication in this preview. Review dependency updates and sign the installer before a public release. The included CI workflow builds on Windows and uploads artifacts. See [Windows test results](docs/WINDOWS-QA.md) for the local fixes.

## Connect Chrome

Chrome requires user installation of the extension; the installer does not silently install or force browser policy.

1. Install the Windows build, or publish it with `scripts/Build.ps1`.
2. Open `chrome://extensions`, enable Developer mode, choose **Load unpacked**, and select the `extension` folder. An extension ZIP must be extracted first.
3. Copy the extension ID shown by Chrome. Register that exact ID:

```powershell
# Installed build (default per-user install location):
& "$env:LOCALAPPDATA\Programs\Meridian\Register-NativeHost.ps1" -ExtensionId YOUR_32_CHARACTER_EXTENSION_ID

# Uninstalled published development build:
.\scripts\Register-NativeHost.ps1 -ExtensionId YOUR_32_CHARACTER_EXTENSION_ID -InstallDirectory "$PWD\artifacts\app"
```

4. Open extension options via its toolbar icon. Enable automatic interception and set excluded hostnames.
5. Click a direct `.zip`, `.7z`, `.rar`, `.gz`, `.tar`, `.iso`, `.exe`, `.msi`, `.pdf`, `.mp4`, `.mkv`, `.webm`, `.mp3`, `.flac`, or `.wav` link. Accept the native dialog to queue it.

The extension is off by default. It does not intercept Chrome's entire download subsystem. Forms/POST, blob/data URLs, JS-generated downloads, streaming playlists, modified clicks, new-tab links and iframes are outside this MVP. The app cannot identify every link that requires browser authentication: such transfers may fail with 401/403 or return a login page. Exclude these websites and use Chrome. The bridge never transfers cookies, bearer headers, POST bodies or credentials.

The dialog times out after two minutes for browser requests. Rejecting it falls back to Chrome. Once queued, a later network failure stays in Meridian for review; Chrome is not automatically restarted. Extremely rare disconnects after queue commit but before acknowledgement can cause duplicate browser fallback; there is no distributed transaction with Chrome.

## Daily use

Choose **New download**, enter a public URL, review the destination and optional local start time. Connections and speed limit come from Settings and apply to new jobs. `0` means unlimited. Category folders are derived from the URL filename, not untrusted server-supplied paths. Each output name includes a short random suffix to avoid queued-name collisions; existing files are never overwritten.

Select a row to pause, resume/retry, cancel, or show its destination folder. Cancelling deletes partial data where possible but keeps the history row. Retry of a cancelled item starts again. Pausing a server without safe byte-range support restarts its download from zero on resume. Closing the app pauses active work; queued items remain queued and become eligible when the app next opens.

Scheduling requires Meridian to be open and the machine awake. It does not install a service, wake the computer, or add startup tasks. Resume clears a pending scheduled start time.

Data: `%LOCALAPPDATA%\Meridian\history.db` and `Parts\`. History is encrypted for the current Windows account; moving the database to another account cannot decrypt it. The uninstall process preserves history and downloaded files. To reset deliberately, close Meridian and delete that data folder. Do not remove it while a transfer is active.

## Project map

| Path | Responsibility |
| --- | --- |
| `src/Meridian.Core` | Download domain, HTTP transport, part planning, validation, throttling |
| `src/Meridian.Storage` | SQLite and Windows DPAPI persistence |
| `src/Meridian.Protocol` | Bounded length-prefixed JSON contract |
| `src/Meridian.Desktop` | WPF interface, job orchestration, scheduler, native request listener |
| `src/Meridian.NativeHost` | Chrome stdio bridge and desktop activation |
| `extension` | MV3 service worker, link capture, options and exclusions |
| `tests` | Executable C# regression suite, Node tests and local HTTP fixture |
| `scripts`, `installer` | Build, registration and installer source |
| `docs` | Architecture, security, testing, validation and roadmap |

Start with `docs/ARCHITECTURE.md`, then `docs/TESTING.md`.

