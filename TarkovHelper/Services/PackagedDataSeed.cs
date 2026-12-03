using System.IO;

namespace TarkovHelper.Services;

/// <summary>Initialize writable data only on a fresh install. Release ZIPs never include the writable paths.</summary>
internal static class PackagedDataSeed
{
    internal static void Ensure(string assets)
    {
        var seed = Path.Combine(assets, "Seed");
        var freshDatabase = CopyIfMissing(Path.Combine(seed, "tarkov_data.db"), Path.Combine(assets, "tarkov_data.db"));
        if (freshDatabase)
            CopyIfMissing(Path.Combine(seed, "db_version.txt"), Path.Combine(assets, "db_version.txt"));
        CopyIfMissing(Path.Combine(seed, "map_configs.json"), Path.Combine(assets, "DB", "Data", "map_configs.json"));
    }

    private static bool CopyIfMissing(string source, string destination)
    {
        if (File.Exists(destination)) return false;
        Directory.CreateDirectory(Path.GetDirectoryName(destination)!);
        var temporary = destination + $".{Guid.NewGuid():N}.tmp";
        try
        {
            File.Copy(source, temporary);
            try { File.Move(temporary, destination); }
            catch (IOException) when (File.Exists(destination)) { return false; }
            return true;
        }
        finally { File.Delete(temporary); }
    }
}
