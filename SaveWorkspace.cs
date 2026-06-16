public sealed record SaveWorkspace(
    string WorkingDirectory,
    string SaveRoot,
    IReadOnlyList<SaveSlot> Slots,
    bool HasUserInfo,
    bool HasSteamCloudMetadata)
{
    public static SaveWorkspace Load(string path)
    {
        var workingDirectory = Path.GetFullPath(path);
        var saveRoot = ResolveSaveRoot(workingDirectory);

        var slots = Directory.EnumerateDirectories(saveRoot, "SaveGame*", SearchOption.TopDirectoryOnly)
            .Select(SaveSlot.Load)
            .OrderBy(slot => slot.Name, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new SaveWorkspace(
            workingDirectory,
            saveRoot,
            slots,
            File.Exists(Path.Combine(saveRoot, "UserInfo.json")),
            File.Exists(Path.Combine(saveRoot, "steam_autocloud.vdf")));
    }

    private static string ResolveSaveRoot(string path)
    {
        if (!Directory.Exists(path))
        {
            throw new DirectoryNotFoundException($"The directory '{path}' does not exist.");
        }

        if (IsSaveRoot(path))
        {
            return path;
        }

        var nestedSaveRoot = Path.Combine(path, "Saves");
        if (Directory.Exists(nestedSaveRoot))
        {
            return nestedSaveRoot;
        }

        throw new DirectoryNotFoundException(
            $"'{path}' is not a save directory and does not contain a 'Saves' directory.");
    }

    private static bool IsSaveRoot(string path)
    {
        var directoryName = Path.GetFileName(Path.TrimEndingDirectorySeparator(path));
        if (string.Equals(directoryName, "Saves", StringComparison.OrdinalIgnoreCase))
        {
            return true;
        }

        return Directory.EnumerateDirectories(path, "SaveGame*", SearchOption.TopDirectoryOnly).Any()
            || File.Exists(Path.Combine(path, "UserInfo.json"))
            || File.Exists(Path.Combine(path, "steam_autocloud.vdf"))
            || Directory.EnumerateFiles(path, "*.save", SearchOption.TopDirectoryOnly).Any();
    }
}

public sealed record SaveSlot(
    string Name,
    string DirectoryPath,
    IReadOnlyList<string> SaveFiles,
    IReadOnlyList<SaveBackupArchive> BackupArchives)
{
    public static SaveSlot Load(string directoryPath)
    {
        var directoryName = Path.GetFileName(
            directoryPath.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar));

        var saveFiles = Directory.EnumerateFiles(directoryPath, "*.save", SearchOption.TopDirectoryOnly)
            .OrderBy(path => Path.GetFileName(path), StringComparer.OrdinalIgnoreCase)
            .ToArray();

        var backupArchives = Directory.EnumerateFiles(directoryPath, "*.zip", SearchOption.TopDirectoryOnly)
            .Select(SaveBackupArchive.Load)
            .OrderByDescending(archive => archive.LastWriteTime)
            .ThenByDescending(archive => archive.FileName, StringComparer.OrdinalIgnoreCase)
            .ToArray();

        return new SaveSlot(directoryName, directoryPath, saveFiles, backupArchives);
    }
}

public sealed record SaveBackupArchive(
    string FileName,
    string FilePath,
    DateTime LastWriteTime,
    long LengthBytes)
{
    public static SaveBackupArchive Load(string filePath)
    {
        var fileInfo = new FileInfo(filePath);
        return new SaveBackupArchive(
            fileInfo.Name,
            fileInfo.FullName,
            fileInfo.LastWriteTime,
            fileInfo.Length);
    }
}
