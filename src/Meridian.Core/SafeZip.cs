using System.IO.Compression;
namespace Meridian.Core;

public static class SafeZip
{
    public static void Extract(string file, CancellationToken token)
    {
        using var zip = ZipFile.OpenRead(file);
        if (zip.Entries.Count > 5000) throw new InvalidDataException();
        string folder = file + ".extracted";

        var stage = file + "." + Guid.NewGuid().ToString("N") + ".staging";
        Directory.CreateDirectory(stage);
        try
        {
            long budget = 2L << 30;
            byte[] buffer = new byte[65536];
            foreach (var entry in zip.Entries)
            {
                token.ThrowIfCancellationRequested();
                var parts = entry.FullName.Replace('\\', '/').TrimEnd('/').Split('/');
                if (parts.Length > 32 || parts.Any(x => x is "" or "." or ".." || x.EndsWith('.') || x.EndsWith(' ') ||
                    x.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0 || x.Contains(':') ||
                    System.Text.RegularExpressions.Regex.IsMatch(x, @"^(CON|PRN|AUX|NUL|COM[0-9¹²³]|LPT[0-9¹²³]) *(\.|$)", System.Text.RegularExpressions.RegexOptions.IgnoreCase)) ||
                    ((entry.ExternalAttributes >> 16) & 0xf000) == 0xa000 || (entry.ExternalAttributes & 1024) != 0)
                    throw new InvalidDataException();
                var path = Path.GetFullPath(Path.Combine(stage, Path.Combine(parts)));
                if (!path.StartsWith(stage + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)) throw new InvalidDataException();
                if (entry.FullName.EndsWith('/')) { Directory.CreateDirectory(path); continue; }
                if (entry.Length > budget || entry.Length > Math.Max(1048576, entry.CompressedLength * 200d)) throw new InvalidDataException();
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                using var input = entry.Open();
                using (var output = File.Open(path, FileMode.CreateNew, FileAccess.Write, FileShare.None))
                {
                    int n;
                    while ((n = input.Read(buffer)) > 0)
                    {
                        token.ThrowIfCancellationRequested();
                        if ((budget -= n) < 0 || output.Length + n > entry.Length) throw new InvalidDataException();
                        output.Write(buffer, 0, n);
                    }
                    if (output.Length != entry.Length) throw new InvalidDataException();
                }
                if (OperatingSystem.IsWindows()) File.WriteAllText(path + ":Zone.Identifier", "[ZoneTransfer]\r\nZoneId=3\r\n");
            }
            Directory.Move(stage, folder);
        }
        finally { if (Directory.Exists(stage)) Directory.Delete(stage, true); }
    }
}
