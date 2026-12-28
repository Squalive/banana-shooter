using System.Text.Json;

namespace PotassiumLauncher.Core;

public static class LauncherSettingsStore
{
    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true,
    };

    public static LauncherSettings Load(string installRoot)
    {
        string settingsPath = LauncherConfig.GetSettingsPath(installRoot);
        if (!File.Exists(settingsPath))
        {
            return new LauncherSettings();
        }

        try
        {
            string json = File.ReadAllText(settingsPath);
            LauncherSettings? parsed = JsonSerializer.Deserialize<LauncherSettings>(json, JsonOptions);
            return parsed ?? new LauncherSettings();
        }
        catch (Exception)
        {
            return new LauncherSettings();
        }
    }

    public static void SaveAtomic(string installRoot, LauncherSettings settings)
    {
        ArgumentNullException.ThrowIfNull(settings);

        Directory.CreateDirectory(installRoot);
        string settingsPath = LauncherConfig.GetSettingsPath(installRoot);
        string tempPath = settingsPath + ".tmp";
        string json = JsonSerializer.Serialize(settings, JsonOptions);
        File.WriteAllText(tempPath, json);
        File.Move(tempPath, settingsPath, overwrite: true);
    }

    public static ReleaseChannel LoadSelectedChannel(string installRoot)
    {
        LauncherSettings settings = Load(installRoot);
        return LauncherConfig.FindChannelOrDefault(settings.SelectedChannel);
    }

    public static void SaveSelectedChannel(string installRoot, ReleaseChannel channel)
    {
        ArgumentNullException.ThrowIfNull(channel);

        LauncherSettings settings = Load(installRoot);
        settings.SelectedChannel = channel.Folder;
        SaveAtomic(installRoot, settings);
    }
}
