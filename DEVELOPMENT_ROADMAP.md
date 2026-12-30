# Meridian development roadmap

Baseline f208275. Single running job, fixed segments, encrypted SQLite history and direct-link Chrome integration. Previously duplicated per-job transport setup. No repository AGENTS.md. P0 covers the essentials and 33–36 plus 38. Tests and release risks are recorded separately.

|ID|Group|Priority|Dependency|Status|Acceptance test|
|---|---|---|---|---|---|
|01|Dynamic multi-connection download acceleration.|P0|Core + WPF|Partial|vary worker count safely|
|02|HTTP and HTTPS support.|P0|Core + WPF|Existing|verify TLS and redirects|
|03|Pause and resume.|P0|Core + WPF|Existing|reuse validated bytes|
|04|Crash and power-loss recovery.|P0|Storage|Partial|recover after forced kill|
|05|Intelligent automatic retries.|P0|Core + WPF|Partial|honor Retry-After|
|06|Browser extension integration.|P0|Chrome|Existing|handoff to installed host|
|07|Automatic browser download interception.|P0|Chrome|Existing|honor site exclusions|
|08|Video and audio detection for authorized downloads.|P0|Chrome|Open|select direct media only|
|09|Manual URL downloads.|P0|Core + WPF|Existing|reject unsafe schemes|
|10|Real-time progress, speed, file size, and ETA.|P0|Core + WPF|Existing|show accurate live values|
|11|Custom download destinations.|P0|Storage|Existing|use chosen folder|
|12|Download now or later.|P0|Queue|Existing|defer until due|
|13|Simultaneous download management.|P0|Queue|Open|run two independent jobs|
|14|Searchable and sortable download history.|P0|Storage|Open|sort and filter history|
|15|Automatic file categorization.|P0|Storage|Existing|route by extension|
|16|Per-download speed limiter.|P0|Core + WPF|Existing|bound aggregate job speed|
|17|Expired download link replacement without unnecessary progress loss.|P0|Core + WPF|Open|prevent cross-resource mixing|
|18|Native completion and failure notifications.|P0|Windows|Open|signal result in Windows|
|19|Adaptive light and dark themes.|P0|Windows|Partial|follow system palette|
|20|Secure software update mechanism.|P0|Windows|Open|require authenticated releases|
|21|Batch downloads from clipboard.|P1|Queue|Open|validate pasted lists|
|22|Multiple webpage link selection.|P1|Chrome|Open|choose specific anchors|
|23|Download scheduling.|P1|Queue|Existing|skip future jobs|
|24|Multiple customizable download queues.|P1|Queue|Open|select named queue|
|25|Per-server connection settings.|P1|Core + WPF|Open|bound host concurrency|
|26|Proxy support and secure authentication.|P1|Core + WPF|Open|keep credentials in OS vault|
|27|Configurable temporary file storage.|P1|Storage|Open|honor cache path|
|28|Optional post-download actions, including shutdown and sleep.|P1|Windows|Open|confirm power actions|
|29|Drag-and-drop support.|P1|Windows|Open|accept dropped links|
|30|Silent downloading mode.|P1|Core + WPF|Open|suppress alerts|
|31|Import download lists.|P1|Queue|Open|validate text list|
|32|Localization-ready multilingual support.|P1|Core + WPF|Open|switch language|
|33|Intelligent connection adjustment based on server behavior.|P0|Core + WPF|Partial|back off under throttling|
|34|Global bandwidth limiter.|P0|Core + WPF|Open|share one budget|
|35|Smart error diagnostics and actionable recovery suggestions.|P0|Core + WPF|Partial|offer specific remediation|
|36|Disk space monitoring and storage management.|P0|Storage|Open|reject insufficient capacity|
|37|Enhanced duplicate download detection.|P1|Queue|Open|warn before repeat|
|38|SHA-256 checksum verification.|P0|Core + WPF|Open|block mismatched output|
|39|BitTorrent and magnet link support.|P2|Optional module|Open|verify peer data|
|40|Secure automatic ZIP, RAR, and 7z extraction.|P2|Optional module|Open|contain archive entries|
|41|Backup and restore of preferences and download records.|P2|Storage|Open|restore validated backup|
|42|Network profiles for different connection types.|P2|Optional module|Open|switch budgets|
|43|Secure, optional remote download management.|P2|Optional module|Open|authenticate encrypted sessions|
|44|Sandboxed, permission-based plugin architecture.|P2|Optional module|Open|isolate untrusted code|
|10|GitHub push status.|P0|Core + WPF|Existing|show accurate live values|
