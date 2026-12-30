using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using Meridian.Core;
using Microsoft.Data.Sqlite;
namespace Meridian.Storage;

public sealed class AppSettings
{
    public string DownloadFolder { get; set; } = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile), "Downloads", "Meridian");
    public bool Categorize { get; set; } = true;
    public bool Dark { get; set; } = true;
    public bool BrowserEnabled { get; set; } = true;
    public string TempFolder { get; set; } = "";
    public Dictionary<string, int> ServerLimits { get; set; } = new();
    public Dictionary<string, int> QueueLimits { get; set; } = new();
    public int Parallel { get; set; } = 2;
    public long GlobalKiB { get; set; }
    public bool Compact { get; set; }
    public bool AutoTheme { get; set; }
    public bool Notify { get; set; } = true;
    public int Segments { get; set; } = 4;
    public long LimitKiB { get; set; }
}
public sealed class Repository
{
    public static string DataRoot => Environment.GetEnvironmentVariable("MERIDIAN_TEST_PROFILE") is { Length: > 0 } path && Path.IsPathFullyQualified(path)
        ? Path.Combine(path, "Meridian") : Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "Meridian");
    private readonly string connectionString;
    public Repository()
    {
        Directory.CreateDirectory(DataRoot);
        connectionString = new SqliteConnectionStringBuilder { DataSource = Path.Combine(DataRoot, "history.db") }.ToString();
        using var db = Open(); using var cmd = db.CreateCommand();
        cmd.CommandText = "PRAGMA journal_mode=WAL; CREATE TABLE IF NOT EXISTS jobs(id TEXT PRIMARY KEY, payload BLOB NOT NULL); CREATE TABLE IF NOT EXISTS settings(id INTEGER PRIMARY KEY CHECK(id=1), payload TEXT NOT NULL); PRAGMA user_version=1;";
        cmd.ExecuteNonQuery();
    }
    private SqliteConnection Open() { var db = new SqliteConnection(connectionString); db.Open(); return db; }
    public void Save(DownloadJob job)
    {
        var bytes = ProtectedData.Protect(Encoding.UTF8.GetBytes(JsonSerializer.Serialize(job)), null, DataProtectionScope.CurrentUser);
        using var db = Open(); using var cmd = db.CreateCommand();
        cmd.CommandText = "INSERT INTO jobs VALUES($id,$data) ON CONFLICT(id) DO UPDATE SET payload=$data";
        cmd.Parameters.AddWithValue("$id", job.Id.ToString()); cmd.Parameters.AddWithValue("$data", bytes); cmd.ExecuteNonQuery();
    }
    public List<DownloadJob> Load()
    {
        using var db = Open(); using var cmd = db.CreateCommand(); cmd.CommandText = "SELECT payload FROM jobs";
        using var reader = cmd.ExecuteReader(); var result = new List<DownloadJob>();
        while (reader.Read())
        {
            var job = JsonSerializer.Deserialize<DownloadJob>(ProtectedData.Unprotect((byte[])reader[0], null, DataProtectionScope.CurrentUser))!;
            if (job.State == DownloadState.Downloading) job.State = DownloadState.Paused;
            result.Add(job);
        }
        return result.OrderBy(x => x.Created).ToList();
    }
    public AppSettings LoadSettings()
    {
        using var db = Open(); using var cmd = db.CreateCommand(); cmd.CommandText = "SELECT payload FROM settings WHERE id=1";
        return cmd.ExecuteScalar() is string json ? JsonSerializer.Deserialize<AppSettings>(json)! : new();
    }
    public void SaveSettings(AppSettings settings)
    {
        using var db = Open(); using var cmd = db.CreateCommand(); cmd.CommandText = "INSERT INTO settings VALUES(1,$data) ON CONFLICT(id) DO UPDATE SET payload=$data";
        cmd.Parameters.AddWithValue("$data", JsonSerializer.Serialize(settings)); cmd.ExecuteNonQuery();
    }
}
