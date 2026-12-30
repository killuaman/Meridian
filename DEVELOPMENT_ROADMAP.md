# Meridian development roadmap

Baseline f208275. Single running job, fixed segments, encrypted SQLite history and direct-link Chrome integration. Previously duplicated per-job transport setup. No repository AGENTS.md. P0 covers the essentials and 33–36 plus 38. Tests and release risks are recorded separately.

|ID|Group|Priority|Dependency|Status|Acceptance test|
|---|---|---|---|---|---|
|01|Dynamic multi-connection download acceleration.|P0|Core + WPF|Partial · dynamic work allocation, no ramp-up|vary worker count safely|
|02|HTTP and HTTPS support.|P0|Core + WPF|HTTP tested · live TLS pending|verify TLS and redirects|
|03|Pause and resume.|P0|Core + WPF|Tested|reuse validated bytes|
|04|Crash and power-loss recovery.|P0|Storage|Tested · forced exit and resume, power loss untested|recover after forced kill|
|05|Intelligent automatic retries.|P0|Core + WPF|Tested · bounded retries|honor Retry-After|
|06|Browser extension integration.|P0|Chrome|Tested · Chrome for Testing|handoff to installed host|
|07|Automatic browser download interception.|P0|Chrome|Tested · direct links|honor site exclusions|
|08|Video and audio detection for authorized downloads.|P0|Chrome|Partial · direct media only|select direct media only|
|09|Manual URL downloads.|P0|Core + WPF|Implemented|reject unsafe schemes|
|10|Real-time progress, speed, file size, and ETA.|P0|Core + WPF|Implemented|show accurate live values|
|11|Custom download destinations.|P0|Storage|Tested|use chosen folder|
|12|Download now or later.|P0|Queue|Implemented|defer until due|
|13|Simultaneous download management.|P0|Queue|Tested|run two independent jobs|
|14|Searchable and sortable download history.|P0|Storage|Implemented|sort and filter history|
|15|Automatic file categorization.|P0|Storage|Tested|route by extension|
|16|Per-download speed limiter.|P0|Core + WPF|Tested · engine|bound aggregate job speed|
|17|Expired download link replacement without unnecessary progress loss.|P0|Core + WPF|Implemented · restricted reuse|prevent cross-resource mixing|
|18|Native completion and failure notifications.|P0|Windows|Implemented · Windows alerts|signal result in Windows|
|19|Adaptive light and dark themes.|P0|Windows|Implemented · on activation|follow system palette|
|20|Secure software update mechanism.|P0|Windows|Open · requires trusted signing identity|require authenticated releases|
|21|Batch downloads from clipboard.|P1|Queue|Implemented · sequential review|validate pasted lists|
|22|Multiple webpage link selection.|P1|Chrome|Tested · two links queued via picker|choose specific anchors|
|23|Download scheduling.|P1|Queue|Tested · app must stay open|skip future jobs|
|24|Multiple customizable download queues.|P1|Queue|Partial · named concurrency limits|select named queue|
|25|Per-server connection settings.|P1|Core + WPF|Partial · initial host per job|bound host concurrency|
|26|Proxy support and secure authentication.|P1|Core + WPF|Partial · HTTP proxy tested, Windows proxy authentication untested|keep credentials in OS vault|
|27|Configurable temporary file storage.|P1|Storage|Tested · custom cache|honor cache path|
|28|Optional post-download actions, including shutdown and sleep.|P1|Windows|Implemented · explicit confirmation only, not executed|confirm power actions|
|29|Drag-and-drop support.|P1|Windows|Implemented · text only|accept dropped links|
|30|Silent downloading mode.|P1|Core + WPF|Partial · mute alerts|suppress alerts|
|31|Import download lists.|P1|Queue|Implemented · text|validate text list|
|32|Localization-ready multilingual support.|P1|Core + WPF|Partial · English and Spanish toolbar|switch language|
|33|Intelligent connection adjustment based on server behavior.|P0|Core + WPF|Partial · backoff only|back off under throttling|
|34|Global bandwidth limiter.|P0|Core + WPF|Tested · shared clock|share one budget|
|35|Smart error diagnostics and actionable recovery suggestions.|P0|Core + WPF|Partial · HTTP, space and hash|offer specific remediation|
|36|Disk space monitoring and storage management.|P0|Storage|Partial · capacity estimate|reject insufficient capacity|
|37|Enhanced duplicate download detection.|P1|Queue|Partial · exact URLs|warn before repeat|
|38|SHA-256 checksum verification.|P0|Core + WPF|Tested|block mismatched output|
|39|BitTorrent and magnet link support.|P2|Optional module|Open|verify peer data|
|40|Secure automatic ZIP, RAR, and 7z extraction.|P2|Optional module|Partial · ZIP only, traversal tests passed|contain archive entries|
|41|Backup and restore of preferences and download records.|P2|Storage|Tested · same-account encrypted merge|restore validated backup|
|42|Network profiles for different connection types.|P2|Optional module|Implemented · manual profile selection|switch budgets|
|43|Secure, optional remote download management.|P2|Optional module|Open|authenticate encrypted sessions|
|44|Sandboxed, permission-based plugin architecture.|P2|Optional module|Open|isolate untrusted code|

Tested means the stated behavior passed a targeted check. Implemented means the code is present but still needs acceptance testing. Partial indicates a narrower implementation. Open features are absent.
