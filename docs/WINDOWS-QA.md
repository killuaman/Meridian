# Meridian Windows verification

This local build is based on d5cd196. It fixes a crash when rendering the first progress bar, a crash during shutdown and native host registration for a custom install directory.

The Windows build passed 17 core tests, an HTTP range transfer against the local fixture and three extension rule tests. The installer ran in a temporary folder. Chrome for Testing loaded the bundled extension in an isolated profile and launched the native app. The app saved a 4,194,461-byte fixture with exact byte equality. With interception off, a host excluded or a prompt declined, Chrome downloaded the same bytes. History reloaded after restart and the app exited with code 0. The test installation was uninstalled successfully.

The regular Chrome profile, manual right-click command, live third-party hosts and long-running transfers were outside this test. The installer is unsigned.
