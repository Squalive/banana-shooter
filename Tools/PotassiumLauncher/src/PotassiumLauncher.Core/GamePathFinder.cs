namespace PotassiumLauncher.Core;

/// <summary>
/// Locates BananaShooter2.exe inside an extracted or installed directory tree,
/// supporting archives packed at the root or wrapped inside a single subfolder.
/// </summary>
public static class GamePathFinder
{
    public static string? FindGameExecutable(
        string rootDirectory,
        string executableName = LauncherConfig.GameExecutableName)
    {
        if (string.IsNullOrWhiteSpace(rootDirectory)
            || string.IsNullOrWhiteSpace(executableName)
            || !Directory.Exists(rootDirectory))
        {
            return null;
        }

        // 1. Direct child at root (exact or case-insensitive)
        string? direct = FindMatchingFileInDirectory(rootDirectory, executableName);
        if (direct != null)
        {
            return direct;
        }

        // 2. One level down (most common Unity release zip layout: <FolderName>/BananaShooter2.exe)
        string[] topDirs = SafeGetDirectories(rootDirectory);
        Array.Sort(topDirs, StringComparer.OrdinalIgnoreCase);
        foreach (string dir in topDirs)
        {
            if (IsIgnoredDirectory(dir))
            {
                continue;
            }

            string? levelOne = FindMatchingFileInDirectory(dir, executableName);
            if (levelOne != null)
            {
                return levelOne;
            }
        }

        // 3. Breadth-first recursive fallback (skips __MACOSX metadata folders)
        var queue = new Queue<string>(topDirs.Where(d => !IsIgnoredDirectory(d)));
        while (queue.Count > 0)
        {
            string current = queue.Dequeue();
            string[] subDirs = SafeGetDirectories(current);
            Array.Sort(subDirs, StringComparer.OrdinalIgnoreCase);
            foreach (string sub in subDirs)
            {
                if (IsIgnoredDirectory(sub))
                {
                    continue;
                }

                string? match = FindMatchingFileInDirectory(sub, executableName);
                if (match != null)
                {
                    return match;
                }

                queue.Enqueue(sub);
            }
        }

        return null;
    }

    /// <summary>
    /// If the archive placed everything inside a single top-level wrapper folder
    /// (ignoring __MACOSX), returns that folder so game\ contains BananaShooter2.exe directly.
    /// Otherwise returns stagingDirectory itself.
    /// </summary>
    public static string ResolvePayloadRoot(string stagingDirectory, string executablePath)
    {
        if (string.IsNullOrWhiteSpace(stagingDirectory) || !Directory.Exists(stagingDirectory))
        {
            return stagingDirectory;
        }

        string[] topFiles = Directory.GetFiles(stagingDirectory);
        string[] topDirs = Directory.GetDirectories(stagingDirectory)
            .Where(d => !IsIgnoredDirectory(d))
            .ToArray();

        if (topFiles.Length == 0 && topDirs.Length == 1)
        {
            string fullWrapper = Path.GetFullPath(topDirs[0]);
            string fullExe = Path.GetFullPath(executablePath);
            if (fullExe.StartsWith(fullWrapper + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase)
                || fullExe.StartsWith(fullWrapper + Path.AltDirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            {
                return topDirs[0];
            }
        }

        return stagingDirectory;
    }

    private static string? FindMatchingFileInDirectory(string directory, string executableName)
    {
        try
        {
            foreach (string file in Directory.GetFiles(directory))
            {
                if (string.Equals(Path.GetFileName(file), executableName, StringComparison.OrdinalIgnoreCase))
                {
                    return file;
                }
            }
        }
        catch (IOException)
        {
            return null;
        }
        catch (UnauthorizedAccessException)
        {
            return null;
        }

        return null;
    }

    private static string[] SafeGetDirectories(string directory)
    {
        try
        {
            return Directory.GetDirectories(directory);
        }
        catch (IOException)
        {
            return Array.Empty<string>();
        }
        catch (UnauthorizedAccessException)
        {
            return Array.Empty<string>();
        }
    }

    private static bool IsIgnoredDirectory(string path)
    {
        string name = Path.GetFileName(path);
        return string.Equals(name, "__MACOSX", StringComparison.OrdinalIgnoreCase);
    }
}
