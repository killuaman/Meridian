# Security and privacy model

- HTTP/HTTPS only; reject URL userinfo and bounded oversize inputs at extension, host and app boundaries.
- The on-demand picker reads direct anchor and media URLs locally on permitted pages. Selected URLs go to the Windows confirmation dialog. Browser cookies, headers and POST bodies are never forwarded.
- Signed URLs may contain secrets. The complete history payload is encrypted using Windows DPAPI CurrentUser, and no URL is logged. URLs necessarily exist in process memory and HTTPS requests; HTTP URLs are unencrypted in transit.
- Native-host allowlisting uses an exact extension origin; desktop IPC is a current-user-only named pipe. These controls do not protect against malicious code already running as the same Windows user.
- Download confirmation is always shown before a browser request enters the queue. No arbitrary browser-supplied destination path is accepted. There is no external web-page messaging API.
- Cross-origin redirects are allowed for CDNs. HTTPS downgrade, redirect loops, unsupported schemes and URL userinfo are rejected. Private-network URLs remain allowed for legitimate intranet downloads and local testing; users must review URLs. This is a desktop client, not a remotely accessible fetch service.
- Content-Encoding other than identity is rejected. Range responses must match requested bounds, file size, and strong validator. No validation bypass is used for TLS.
- Destination filenames are derived from sanitized URL paths. Reserved device basenames are prefixed; separators and invalid characters are removed. No Content-Disposition path is used. Never overwrite a final file, auto-open it, or execute it.
- Windows outputs receive `Zone.Identifier` with Internet ZoneId=3. If writing that marker fails, the output is not committed. Test supported filesystem behavior on Windows, especially non-NTFS destinations.
- The installer runs per user without administrator privileges. It preserves downloads and app data on uninstall and removes native-host registration.
- Downloaded contents are not scanned by the application. OS protection remains relevant. No telemetry, update service or analytics is implemented.

## Before public release

Run the Windows matrix, perform an independent security review, audit dependencies and licenses, sign release binaries, establish a private vulnerability-report channel, document an update policy, and verify installer upgrade/uninstall behavior. No claim of a completed security audit is made for this preview.
