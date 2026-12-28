namespace PotassiumLauncher.Core;

public enum LegacyMigrationOutcome
{
    NotNeeded,
    AlreadyMigrated,
    Migrated,
    Failed,
}

public readonly record struct LegacyMigrationResult(
    LegacyMigrationOutcome Outcome,
    string? ErrorMessage);

/// <summary>
/// Migrates a pre-channels layout (<installRoot>\game\ + <installRoot>\installed.json)
/// into the default channel (<installRoot>\channels\main\game\ + installed.json)
/// using a move (not a copy) with failure-safe rollback so an existing install is never lost.
/// </summary>
public static class LegacyInstallMigrator
{
    public static LegacyMigrationResult MigrateIfNeeded(string installRoot) =>
        MigrateIfNeeded(installRoot, Directory.Move, File.Move);

    public static LegacyMigrationResult MigrateIfNeeded(
        string installRoot,
        Action<string, string> moveDirectory,
        Action<string, string> moveFile)
    {
        if (string.IsNullOrWhiteSpace(installRoot) || !Directory.Exists(installRoot))
        {
            return new LegacyMigrationResult(LegacyMigrationOutcome.NotNeeded, null);
        }

        ReleaseChannel mainChannel = LauncherConfig.DefaultChannel;
        string legacyGameDir = LauncherConfig.GetGameDirectory(installRoot);
        string legacyStatePath = LauncherConfig.GetInstalledStatePath(installRoot);

        string mainChannelRoot = LauncherConfig.GetChannelRoot(installRoot, mainChannel);
        string mainGameDir = LauncherConfig.GetChannelGameDirectory(installRoot, mainChannel);
        string mainStatePath = LauncherConfig.GetChannelInstalledStatePath(installRoot, mainChannel);

        bool legacyGameExists = Directory.Exists(legacyGameDir);
        bool legacyStateExists = File.Exists(legacyStatePath);
        if (!legacyGameExists && !legacyStateExists)
        {
            return new LegacyMigrationResult(LegacyMigrationOutcome.NotNeeded, null);
        }

        bool mainGameExists = Directory.Exists(mainGameDir);
        bool mainStateExists = File.Exists(mainStatePath);

        if (mainGameExists)
        {
            // Complete an interrupted migration where game\ was already moved but installed.json stayed behind.
            if (!legacyGameExists && legacyStateExists && !mainStateExists)
            {
                try
                {
                    MoveOrCopyStateFile(legacyStatePath, mainStatePath, moveFile);
                    return new LegacyMigrationResult(LegacyMigrationOutcome.Migrated, null);
                }
                catch (Exception ex)
                {
                    return new LegacyMigrationResult(LegacyMigrationOutcome.Failed, ex.Message);
                }
            }

            return new LegacyMigrationResult(LegacyMigrationOutcome.AlreadyMigrated, null);
        }

        if (!legacyGameExists)
        {
            return new LegacyMigrationResult(LegacyMigrationOutcome.NotNeeded, null);
        }

        try
        {
            if (!legacyStateExists && !Directory.EnumerateFileSystemEntries(legacyGameDir).Any())
            {
                return new LegacyMigrationResult(LegacyMigrationOutcome.NotNeeded, null);
            }
        }
        catch (Exception ex)
        {
            return new LegacyMigrationResult(LegacyMigrationOutcome.Failed, ex.Message);
        }

        bool movedGame = false;
        try
        {
            Directory.CreateDirectory(mainChannelRoot);
            moveDirectory(legacyGameDir, mainGameDir);
            movedGame = true;

            if (legacyStateExists && !mainStateExists)
            {
                MoveOrCopyStateFile(legacyStatePath, mainStatePath, moveFile);
            }

            return new LegacyMigrationResult(LegacyMigrationOutcome.Migrated, null);
        }
        catch (Exception ex)
        {
            if (movedGame && Directory.Exists(mainGameDir) && !Directory.Exists(legacyGameDir))
            {
                try
                {
                    Directory.Move(mainGameDir, legacyGameDir);
                }
                catch
                {
                    // Leave mainGameDir intact if rolling back also fails.
                }
            }

            return new LegacyMigrationResult(LegacyMigrationOutcome.Failed, ex.Message);
        }
    }

    private static void MoveOrCopyStateFile(
        string legacyStatePath,
        string mainStatePath,
        Action<string, string> moveFile)
    {
        try
        {
            moveFile(legacyStatePath, mainStatePath);
        }
        catch
        {
            // Fallback: preserve metadata by copying if moving the state file fails (e.g. lock).
            File.Copy(legacyStatePath, mainStatePath, overwrite: true);
        }
    }
}
