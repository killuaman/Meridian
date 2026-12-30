# Incremental roadmap

## 0.1 — Functional engineering preview

Real transfer engine, disk recovery, WPF shell, one-job queue, local scheduling, per-job throttling, SQLite/DPAPI history, direct-link Chrome integration, build scripts and regression tests.

## 0.2 — Reliability and user experience

Extract queue/application service from WPF window; add injected clock and storage tests. Add multiple active jobs, global rate limit, queue reorder, per-job edits, progress smoothing, history search/removal, folder picker, filename override and confirmed overwrite policies. Add SHA-256 verification, transactional completion reconciliation, disk-space estimation and resume manifests with local integrity checks. Add server Retry-After handling and more fault-injection coverage.

## 0.3 — Browser and distribution

Test signed installer and upgrade flows, publish a reviewed Chrome Web Store extension, register its fixed ID automatically, add an explicit download-event interception mode with a reliable ownership/fallback contract. Extend authenticated downloads only with an independently reviewed privacy design. Add user-visible host health diagnostics and localized error messages.

## Public release gate

Windows acceptance matrix, accessibility audit, network fault soak tests, large-file and low-disk tests, dependency/security review, signed binaries, release checksums, third-party license notices, vulnerability reporting and update policy. IDM feature parity is not claimed.
