# Meridian

[Download Windows x64 installer](https://github.com/killuaman/Meridian/releases/download/v0.4.4/Meridian-Setup-0.4.4-x64.exe) · [Chrome extension ZIP](https://github.com/killuaman/Meridian/releases/download/v0.4.4/Meridian-Chrome-0.4.4.zip) · [Release notes and checksums](https://github.com/killuaman/Meridian/releases/tag/v0.4.4)

An original, MIT-licensed Windows download manager. **0.4.4 Windows preview.** Built from scratch; no IDM source code, branding, assets, or private protocols are used.

[Feature matrix](DEVELOPMENT_ROADMAP.md) · [Windows QA](docs/WINDOWS-QA.md) · [Security model](docs/SECURITY.md)

![Meridian download queue during local transfers](docs/screens/dark.png)

[Light theme](docs/screens/light.png) · [Narrow window](docs/screens/narrow.png) · [New download](docs/screens/add.png) · [Inspector](docs/screens/details.png) · [Settings](docs/screens/settings.png) · [Chrome picker](docs/screens/picker.png)

## Desktop workspace

The library groups downloads by state, file type and queue. The dashboard shows disk use, current and peak transfer speed, category shares by file count, folder shortcuts and the next scheduled job. Speed is sampled every half second. The right column collapses on smaller screens. At smaller widths, toolbar icons keep their tooltips and lower-priority columns collapse. Double-click a download for a snapshot, speed history and expandable connection details. Use Settings to switch appearance or adjust storage, transfer limits and network profiles. New download keeps scheduling and checksum options under the expandable section.

## Windows 0.4 preview

Use **Ctrl+K** to save a new encrypted backup or restore one under the same Windows account. Restore merges missing records, pauses imported jobs and replaces preferences. The backup does not contain downloaded files or unfinished part bytes. Keep it private. Windows proxy authentication must be re-enabled after restore.

In Settings, Custom uses the configured limits. Balanced caps the shared budget at 4 MiB/s. Metered uses 512 KiB/s and one job. Existing transfers can finish after changing profiles. An explicit proxy must be an HTTP or HTTPS origin without credentials. Only enable Windows login for a trusted HTTPS proxy. New connections use the new settings.

**New download** offers opt-in ZIP extraction beside the completed archive. Extraction rejects unsafe names and links, limits output to 2 GiB and 5,000 entries and does not overwrite an existing output folder. Other formats are not extracted. Check Details if extraction fails.

The command palette can arm a one-time sleep or shutdown question. The default answer is No. Use **Clear power action** to disarm. The Spanish toolbar is experimental and does not translate dialogs.

## Working with the queue

Use **Ctrl+N** to add a URL, choose a folder, set a queue or schedule, and optionally paste a trusted SHA-256 digest. **Ctrl+B** opens the list importer. Paste or drop text links, or import up to 100 distinct lines from a small text file. Review each destination. Cancelling a confirmation stops the remaining list.

Press **Ctrl+F** to search by filename, site, queue or category. Select multiple rows with Ctrl or Shift. Use **Ctrl+K** for commands or double-click a row for a snapshot of progress, segment files, source host and hash. Speed history covers up to the last minute of activity in this session.

Settings apply a shared bandwidth budget across transfers. The per-job limit, temporary folder and initial site connection count apply to new jobs. Enter one rule per line, for example `example.org=2` or `Music=1`. A site rule sets workers per job for that initial hostname. A queue rule limits simultaneous jobs for that queue. The connection pool additionally caps each server at 16 connections. Queues share FIFO ordering. Windows appearance is checked when the application becomes active.

Use **Details** on a paused or failed item to replace an expired URL. Reusing data requires the same origin and path, a supplied expected SHA-256, a matching strong ETag and matching length. Otherwise the transfer starts over. A computed digest alone cannot authenticate the source.

## What is implemented

- HTTP/HTTPS downloads, up to 16 segments for suitable servers, manual pause/resume/cancel/retry.
- Strong ETag + exact Content-Range validation, safe full-transfer fallback, redirects, bounded retries and stalled-read timeouts.
- One to six concurrent jobs with independent cancellation and scheduled starts.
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
- `artifacts/Meridian-Chrome-0.4.4.zip` — unpacked-extension distribution package.
- `artifacts/Meridian-Setup-0.4.4-x64.exe` — generated only when Inno Setup succeeds.

There is no code signing or Web Store publication in this preview. Review dependency updates and sign the installer before a public release. The included CI workflow builds on Windows and uploads artifacts. See [Windows test results](docs/WINDOWS-QA.md) for the local fixes.

## Connect Chrome

Chrome requires user installation of the extension; the installer does not silently install or force browser policy.

1. Install the Windows build, or publish it with `scripts/Build.ps1`.
2. Open `chrome://extensions`, enable Developer mode, choose **Load unpacked**, and select `%LOCALAPPDATA%\Programs\Meridian\extension` for the default installation. An extension ZIP must be extracted first.
3. Copy the extension ID shown by Chrome. Register that exact ID:

```powershell
# Installed build (default per-user install location):
& "$env:LOCALAPPDATA\Programs\Meridian\Register-NativeHost.ps1" -ExtensionId YOUR_32_CHARACTER_EXTENSION_ID

# Uninstalled published development build:
.\scripts\Register-NativeHost.ps1 -ExtensionId YOUR_32_CHARACTER_EXTENSION_ID -InstallDirectory "$PWD\artifacts\app"
```

4. Click the toolbar icon to review direct file and media links. Choose Settings. Enable automatic interception and set excluded hostnames.
5. Click a direct `.zip`, `.7z`, `.rar`, `.gz`, `.tar`, `.iso`, `.exe`, `.msi`, `.pdf`, `.mp4`, `.mkv`, `.webm`, `.mp3`, `.flac`, or `.wav` link. Accept the native dialog to queue it.

The 0.4.4 extension places a slim, labeled bar outside the main video on top-level pages. Refresh existing tabs after updating. Choose **Download video** for direct MP4, WebM or MKV files, or use the chevron to select a source. Confirm the file in Meridian. The close button dismisses the bar for this video. Turn off **Show Meridian beside videos** in extension settings to disable it everywhere.

For streams without a direct file, the bar can point to YouTube's own Download control or open a mini player when available. It hides during fullscreen playback or when no outside space fits. Website exclusions apply to the page and file destination. Only download files you have permission to save.

Automatic interception is off by default. It does not intercept Chrome's entire download subsystem. Forms/POST, blob/data URLs, JS-generated downloads, streaming playlists, modified clicks, new-tab links and iframes are outside this MVP. The app cannot identify every link that requires browser authentication: such transfers may fail with 401/403 or return a login page. Exclude these websites and use Chrome. The bridge never transfers cookies, bearer headers, POST bodies or credentials.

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

