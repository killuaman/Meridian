# Architecture and engineering decisions

## Boundaries

The application is a native WPF desktop process, not an embedded website. `DownloadRow` provides observable row state; views handle UI interactions. The first-version queue orchestrator lives in `MainWindow`; extracting it into a separately tested application service is the next maintainability step. The transport engine has no WPF, database, or Windows dependency. Storage is Windows-specific because it uses DPAPI. The native host shares only a protocol assembly with the app.

```mermaid
flowchart TD
    Link[Direct link click] --> Extension[Chrome MV3 extension]
    Extension --> Host[Native messaging host]
    Host --> Dialog[WPF download dialog]
    Dialog --> Queue[Queue and scheduler]
    Queue --> Engine[HTTP download engine]
    Queue --> Database[SQLite / DPAPI]
    Engine --> Parts[Validated part files]
    Parts --> Output[Atomic destination rename]
```

## Download lifecycle

1. The UI validates a URL and chooses an absolute destination with a collision-resistant name. The job is committed to SQLite before acknowledging browser acceptance.
2. The queue starts up to six eligible jobs, respecting queue limits. Each job uses 1–16 HTTP connections.
3. A GET `Range: bytes=0-0` probe obtains length, strong ETag, and range support. HEAD is deliberately not required. Redirects are bounded to 10 and HTTPS-to-HTTP downgrade is rejected. Cookies are disabled and content encoding is identity.
4. Segmentation and resume require a strong ETag plus a valid 206 range response. Without them the engine uses one complete GET. Small files use one range.
5. Before downloading parts, persist the layout, length and validator. If they changed, discard the old parts. Part file lengths determine where to resume; UI byte counters are not recovery authority.
6. Every resumed range includes If-Range. Require exactly the requested range bounds, total length and ETag. A 200 fallback during a ranged transfer is rejected, never appended.
7. Transient part failures receive up to three retries with 1/2/4-second backoff. Each read/header wait has a 30-second timeout; connection timeout is 20 seconds. Unsafe range responses fail immediately. A subsequent user retry re-probes metadata.
8. Append data to isolated job-part files. Aggregate throttling uses a single per-job reservation clock, not separate full-speed limits for each segment.
9. On success, assemble into a temporary file beside the destination. Validate the final size, flush, mark the Windows Internet zone, and rename without overwrite. Clean up parts after commit. Cancellation before rename leaves no final partial output.
10. Save Completed/Paused/Failed/Cancelled state. Interrupted Downloading rows load Paused. Queued rows remain eligible according to time.

## Consistency boundaries

SQLite uses WAL and parameterized writes. Job payloads are encrypted with current-user DPAPI. Settings use a separate JSON row in SQLite. A checkpoint transaction and filesystem writes cannot be globally atomic: a crash after final rename but before saving Completed can leave a valid final file with a paused row. An attempted retry then fails safely rather than overwriting it. Verify the existing output manually. In 0.2, a hash is persisted before rename. On retry, a matching destination is accepted without a second transfer. Mismatches are left untouched.

Part bytes and filesystem metadata are not protected against disk corruption or malicious same-user edits; strong ETags validate the remote version, not a cryptographic local checksum. Power-loss guarantees depend on the filesystem. Resume reuses lengths; a supplied SHA-256 is checked before rename. Assembly briefly requires approximately twice the downloaded size. Destination disk-full and permission errors become failed jobs, preserving parts for retry.

## Interface

WPF resource brushes support light/dark palettes, compact controls and keyboard focus. Status is expressed in text, not just color. A 500 ms dispatcher tick samples bytes and refreshes rows; transfer callbacks do not enqueue a dispatcher event for every buffer. Native system window chrome is retained. Animation respects `SystemParameters.ClientAreaAnimation`. A filtered collection view projects the history. The scheduler tracks wake time separately from view refreshes. Per-session cancellation, speed sampling and task ownership remain in the desktop layer. Windows Forms provides only the notification icon.

## Browser contract

Host: `org.meridian.downloads`.

Request: `{"type":"download","url":"https://example.com/archive.zip"}`.
Response: `{"accepted":true,"status":"queued"}` or `{"accepted":false,"status":"declined"}` / `unavailable`.

Frames are UTF-8 JSON preceded by a four-byte little-endian byte length on Windows. Application limits are 16 KiB per message, 8,192 characters per URL. The host checks the exact caller origin against its local native manifest and connects to a current-user-only pipe with a SID-derived name. It launches a fixed adjacent executable when needed; URLs never enter a command line. The desktop validates the message again and requires confirmation in the native dialog.

The native registration script writes only HKCU and accepts only 32-character Chrome IDs composed of a–p. It does not use broad origins. The app installer does not force-install an extension. A public release should register a fixed Web Store ID in its installer; development uses explicit registration because unpacked IDs vary by installation path.

## Primary implementation references

- Chrome native messaging: https://developer.chrome.com/docs/extensions/develop/concepts/native-messaging
- Microsoft.Data.Sqlite: https://learn.microsoft.com/en-us/dotnet/standard/data/sqlite/
- WPF .NET project: https://github.com/dotnet/wpf

References informed protocol/platform choices; implementation is original.

## 0.2 transport changes

Large validated ranges use 16 work units above 32 MiB. On a transient status, the remaining work is restricted to one worker after in-flight requests finish. Retry-After is respected per request. Job and global clocks pace incoming writes. SHA-256 reads the assembled file once before publication. Known-length transfers check free space for both parts and assembly. This is an estimate, not a disk reservation.
