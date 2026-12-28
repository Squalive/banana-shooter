using System.Text.Json;

namespace PotassiumLauncher.Core;

public static class InstalledStateStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static InstalledGameState? Load(string installRoot)
    {
        string statePath = LauncherConfig.GetInstalledStatePath(installRoot);
        if (!File.Exists(statePath))
        {
            return null;
        }

        try
        {
            string json = File.ReadAllText(statePath);
            return JsonSerializer.Deserialize<InstalledGameState>(json, JsonOptions);
        }
        catch (Exception)
        {
            return null;
        }
    }

    public static void SaveAtomic(string installRoot, InstalledGameState state)
    {
        Directory.CreateDirectory(installRoot);
        string statePath = LauncherConfig.GetInstalledStatePath(installRoot);
        string tempPath = statePath + ".tmp";
        string json = JsonSerializer.Serialize(state, JsonOptions);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, statePath, overwrite: true);
    }
}
