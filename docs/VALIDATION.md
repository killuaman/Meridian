This is the historical 0.1 baseline. See [Windows QA](WINDOWS-QA.md) for 0.2.

# Validation record — 28 October 2026

Environment: Linux x64, .NET SDK 10.0.403, .NET runtime 10.0.14. WPF projects cross-compiled with EnableWindowsTargeting. No Windows desktop session was available.

| Check | Result |
| --- | --- |
| Full six-project Release build | Passed, 0 warnings and 0 errors |
| C# engine/protocol regression runner | 17 passed, 0 failed |
| Real HTTP fixture transfer | Passed; downloaded bytes exactly matched the reference |
| Node extension rules tests | 3 passed, 0 failed |
| Extension JS syntax checks | Passed for content script, options and module worker |
| XAML/project XML and manifest JSON parsing | Passed |
| Windows x64 framework-dependent publishing | Desktop and native host both succeeded |
| Native binaries | Windows PE headers verified; SQLite native DLL included |
| Preview and extension ZIP integrity | Passed |
| WPF visual/runtime behavior | NOT RUN — Windows required |
| SQLite + DPAPI runtime integration | NOT RUN — Windows required |
| Installed Chrome/native messaging end-to-end | NOT RUN — Windows required |
| Inno Setup executable compilation and install/uninstall | NOT RUN — Windows/Inno Setup required |
| Performance benchmarks, accessibility and security audit | NOT RUN |

The initial restore detected an outdated vulnerable SQLite native dependency. The delivered project explicitly pins SQLitePCLRaw.bundle_e_sqlite3 2.1.14 alongside Microsoft.Data.Sqlite 10.0.14; the final restore/build emitted no vulnerability warnings. This does not constitute a security audit.

The first real-HTTP attempt used separate execution sessions that could not share the local server port. Running the fixture and test process in the same execution context resolved that environment issue; the real HTTP test passed.

Captured build/test/publish output is in `results/`. The final test-suite rebuild also passed after strengthening the limiter test to use four simultaneous ranges.

## Artifact status

The source archive includes a compiled **framework-dependent Windows x64 preview** and a packaged **unpacked Chrome extension**. The preview needs the .NET 10 Windows Desktop Runtime. It is unsigned and has not been executed on Windows.

The installer is provided as **Inno Setup source and a build script**, not a compiled setup EXE. Running `scripts/Build.ps1 -Installer` on Windows builds the self-contained application and installer. The Windows CI workflow is supplied but was not executed on a remote repository.

See TESTING.md for the required Windows acceptance matrix before wider release.
