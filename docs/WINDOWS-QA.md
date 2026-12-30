# Windows QA · 0.4 UI

The x64 release built without compiler errors or warnings. The 27 core cases, HTTP fixture, Windows backup checks, three extension tests and Node syntax checks passed. The desktop screenshots use local test data. The narrow capture is from a 900 × 700 window. The GitHub dashboard captures are limited to the upper part of the window to exclude local disk statistics. Settings tabs, the command list, add dialog, batch view and paused inspector opened in the published application.

The installed build passed concurrent downloads, pause and resume, search, resizing to 950 × 630, compact light mode and Chrome for Testing handoff in an isolated profile. All five files matched the fixture. The Chrome picker was tested as an extension page with the local page active. The test installer and uninstaller exited successfully. The native registration was removed. Multiple monitor DPI transitions, assistive technology, the actual pinned toolbar popup and production signing remain outside this test.

# Windows QA · 0.3 preview

The x64 Release build passed with zero compiler warnings or errors. All 27 core checks, a loopback HTTP transfer, two Windows backup checks and three extension rule tests passed. Node syntax checks passed. ZIP cases include directory traversal, rooted names, alternate streams, device names and a valid nested file.

The installed version was tested with an isolated Chrome for Testing profile. The direct-link picker was loaded as an extension page with the fixture tab active. Two selected links were sent to the native application and confirmed separately. Five outputs matched the deterministic payload byte for byte. The audio link was a test URL, not a media playback test. Automatic interception, default and exclusion fallback, declining, simultaneous transfers, pause/resume, filtering, resizing and compact light mode passed.

A separate test scheduled an HTTP job through a loopback proxy with a custom cache. The test process was terminated mid-transfer. It restored paused on restart and resumed four ranges from nonzero offsets. The finished file matched all 4,194,461 bytes. Uninstallation returned 0 and native registration was absent afterward.

Still unverified: real power loss, Windows authentication against an enterprise HTTPS proxy, actual power transitions, non-English coverage, right-click handoff, signing and update distribution. No production Chrome profile was modified. See the roadmap for partial or missing features.

# Windows QA · 0.2 preview

Testing uses a controlled HTTP server, Windows x64, .NET SDK 10.0.405 and an isolated Chrome for Testing profile. No browser credentials are required.

## Checks

Run the C# runner, Node suite and local fixture described in TESTING.md. Additional coverage includes throttle delays, avoiding retries on forbidden URLs, maximum integer range boundaries, a 32 MiB + 1 byte transfer, simultaneous jobs, shared bandwidth, checksum rejection and matching an existing output after an interrupted completion. For repeatable desktop tests set MERIDIAN_TEST_PROFILE to a new absolute directory in the launching process. This isolates the SQLite database and default part cache. Choose a dedicated output directory in the download confirmation.

The installed preview launched from a direct Chrome click, wrote 4,194,461 exact bytes and kept excluded sites in Chrome. Two slow jobs ran concurrently. Pausing and resuming one resulted in three byte-identical files. The picker detected direct ZIP and audio links. Declining the native request returned the file to Chrome. The temporary installer and uninstaller returned 0.

## Remaining acceptance

Test real TLS servers and protected sites through their normal authorized browser flows, large sustained traffic, real disk exhaustion, hardware power loss, varied DPI, accessibility, upgrades and signed distribution. The extension uses an unpacked test profile. Production Chrome installation, the right-click command and multi-select popup need further manual validation. No archive extraction or remote service is enabled.

## Earlier fixes

The 0.1 baseline fixes reentrant WPF shutdown, a read-only progress binding and native host registration in a custom installation directory. The previous Windows smoke test verified encrypted history reload and clean shutdown.

## Final local run

26 core cases passed plus the loopback transfer and three Node tests. Release build produced zero warnings and zero errors. Node syntax checks, .NET whitespace verification for changed files and git diff checks passed. The final installed app filtered three rows down to one and restored all three, resized to 950 × 630 and retained its rows after switching to light mode and compact density. This was a functional check, not a visual accessibility audit.

| Single local sample | Before f208275 | 0.2 |
|---|---:|---:|
| Process launch to detected window handle | 108 ms | 105 ms |
| Idle CPU, percent of one logical core | 1.56 | 1.25 |
| Working set | 108.8 MiB | 112.1 MiB |

Self-contained x64 app, empty history, 30 ms handle polling, one second settling and five seconds of CPU sampling. Handle detection is not time to interactive. Differences are too small to establish a performance improvement. No before-and-after throughput estimate was collected.

The implementation uses the existing MIT and Apache-2.0 NuGet dependencies. Windows Forms supplies notification icons through the desktop framework. No new paid service, third-party runtime package, telemetry or browser permission was added.
