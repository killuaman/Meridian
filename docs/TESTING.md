# Test procedures

## Automated

```powershell
dotnet build Meridian.slnx -c Release
dotnet run --project tests/Meridian.Tests -c Release
node --test tests/extension.test.mjs
```

The C# console regression runner exits nonzero on any failure. It exercises actual engine disk writes with an injected HTTP handler: segmentation coverage, exact output byte comparisons, pause/resume, changed validators, range rejection, plain/unknown/empty responses, redirects, downgrade blocking, retries, no-overwrite behavior and protocol frame bounds. It has no test-framework package dependency. It does not substitute for Windows integration tests.

For real HTTP tests, start the deterministic local server in a second terminal:

```powershell
python tests/http_fixture.py
```

Then:

```powershell
$env:MERIDIAN_TEST_URL = 'http://127.0.0.1:8765/file.zip'
dotnet run --project tests/Meridian.Tests -c Release
Remove-Item Env:MERIDIAN_TEST_URL
```

Fixture paths: `/file.zip`, `/slow.zip`, `/plain.zip`, `/redirect`, `/empty`, `/denied`. Compare downloads against the fixture's DATA bytes or against a separately fetched reference using `Get-FileHash`.

## Required Windows acceptance matrix

| Scenario | Expected result |
| --- | --- |
| Clean x64 install without .NET runtime | Self-contained app launches as standard user |
| Direct URL with four connections | Exact bytes; Completed; sensible progress/speed/ETA |
| `/slow.zip`, pause, resume | Paused; resume uses partial bytes; exact final hash |
| Close and reopen while downloading | Active job reopens paused; no concurrent duplicate transfer |
| Terminate process during transfer | Same recovery; verify final checksum |
| Server ignores Range | One complete transfer; pause/resume restarts safely |
| Server changes ETag | Old partial bytes discarded; no mixed-version output |
| Disconnect network mid-part | Bounded retry; eventual failure or recovery; manual retry works |
| Stalled response | Read timeout and bounded retry |
| 401/403/404 | Failed state; no credential prompt or token logging |
| Empty and unknown-length files | Correct final output, no bogus fixed-size assumption |
| Existing output / disk full / permission denied | No overwrite; visible failure; retained parts where applicable |
| Speed limit of 128 KiB/s | Aggregate job speed approximately bounded after warmup |
| Two queued jobs + future job | One active job; eligible jobs proceed; future item waits |
| Reopen after scheduled time | Queued job starts while app is running |
| Cancel active job | Socket tasks stop, parts removed, history retained |
| Light/dark + 100/150/200% DPI | Text readable, controls usable, no clipping |
| Keyboard-only navigation / high contrast / screen reader | Validate usability; record remaining gaps |
| Chrome native host absent | Direct link falls back to browser |
| Chrome exact ID registered | Native WPF dialog opens; acceptance persists a queued job |
| Decline / two-minute dialog expiry | Chrome opens original link |
| Wrong origin / oversized / malformed frame | Rejected without crash or URL logging |
| Excluded site and its subdomains | No automatic or context-menu handoff |
| Credentials-needed link | Exclude site; normal authenticated browser download works |
| Two rapid handoffs / worker restart | No silent lost requests; inspect fallback/duplicate behavior |
| Download .exe to NTFS | Internet ZoneId=3 retained; never auto-executed |
| Upgrade / uninstall | Shortcuts and registry clean; downloads and history retained |

Chrome testing must use ordinary direct anchors for automatic capture. The extension does not claim interception of arbitrary page scripts or every browser download.

## Release gate

Do not label a build production-ready until this matrix is completed, UI behavior is visually checked on Windows, native messaging is tested with installed Chrome, and installer signing/upgrade procedures are verified. CI compilation is necessary but insufficient.
