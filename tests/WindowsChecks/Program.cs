using Meridian.Storage;
using Meridian.Core;
using System.Security.Cryptography;

var root=Directory.CreateTempSubdirectory("MeridianChecks");
var file=Path.Combine(root.FullName,"test.meridian");
Repository Profile(string name)
{
    Environment.SetEnvironmentVariable("MERIDIAN_TEST_PROFILE",Path.Combine(root.FullName,name));
    return new Repository();
}
try
{
    var src=Profile("source");
    src.SaveSettings(new AppSettings { Network="Metered", ProxyLogin=true });
    src.Save(new DownloadJob { Url="https://example.org/one", Destination=Path.Combine(root.FullName,"one") });
    src.Backup(file);
    var target=Profile("target");
    target.Save(new DownloadJob { Url="https://example.org/two", Destination=Path.Combine(root.FullName,"two") });
    target.Restore(file);
    target.Restore(file);
    var settings=target.LoadSettings();
    if(target.Load().Count!=2 || settings.Network!="Metered" || settings.ProxyLogin || target.Load().Single(x=>x.Url.EndsWith("/one")).State!=DownloadState.Paused) throw new Exception("Restore failed");
    Console.WriteLine("PASS same-user restore, merge, duplicate protection, paused imports, proxy login reset");
    var bytes=File.ReadAllBytes(file); bytes[bytes.Length/2]^=1; File.WriteAllBytes(file,bytes);
    try { target.Restore(file); throw new Exception("Tampered backup accepted"); }
    catch(CryptographicException) {Console.WriteLine("PASS damaged backup rejected");}
}
finally
{
    Microsoft.Data.Sqlite.SqliteConnection.ClearAllPools();
    root.Delete(true);
}
