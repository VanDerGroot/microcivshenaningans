using System.IO.Compression;

public static class SaveOperations
{
    public static string RestoreFromBackupArchive(SaveSlot slot, SaveBackupArchive backupArchive)
    {
        var backupPath = BackupCurrentSaveFiles(slot);
        ApplyBackupArchive(slot, backupArchive);
        return backupPath;
    }

    private static string BackupCurrentSaveFiles(SaveSlot slot)
    {
        var currentSaveFiles = Directory.EnumerateFiles(slot.DirectoryPath, "*.save", SearchOption.TopDirectoryOnly)
            .ToArray();

        if (currentSaveFiles.Length == 0)
        {
            throw new InvalidOperationException(
                $"No .save files were found in '{slot.DirectoryPath}', so there is nothing to back up.");
        }

        var backupPath = CreateUniqueBackupPath(slot.DirectoryPath);
        using var archive = ZipFile.Open(backupPath, ZipArchiveMode.Create);

        foreach (var filePath in currentSaveFiles)
        {
            archive.CreateEntryFromFile(
                filePath,
                Path.GetFileName(filePath),
                CompressionLevel.Optimal);
        }

        return backupPath;
    }

    private static void ApplyBackupArchive(SaveSlot slot, SaveBackupArchive backupArchive)
    {
        if (!File.Exists(backupArchive.FilePath))
        {
            throw new FileNotFoundException(
                $"The selected backup archive no longer exists: '{backupArchive.FilePath}'.",
                backupArchive.FilePath);
        }

        var stagingDirectory = Path.Combine(
            slot.DirectoryPath,
            $".restore-staging-{Guid.NewGuid():N}");
        var originalDirectory = Path.Combine(
            slot.DirectoryPath,
            $".restore-current-{Guid.NewGuid():N}");

        Directory.CreateDirectory(stagingDirectory);
        Directory.CreateDirectory(originalDirectory);

        var movedCurrentFiles = new List<(string OriginalPath, string BackupPath)>();
        var restoredFiles = new List<string>();

        try
        {
            StageBackupFiles(backupArchive, stagingDirectory);
            MoveCurrentSaveFilesToBackup(slot.DirectoryPath, originalDirectory, movedCurrentFiles);
            MoveStagedFilesIntoSlot(stagingDirectory, slot.DirectoryPath, restoredFiles);

            SafeDeleteDirectory(originalDirectory);
        }
        catch
        {
            RollBackRestore(movedCurrentFiles, restoredFiles, originalDirectory);
            throw;
        }
        finally
        {
            SafeDeleteDirectory(stagingDirectory);
            SafeDeleteDirectory(originalDirectory);
        }
    }

    private static void StageBackupFiles(SaveBackupArchive backupArchive, string stagingDirectory)
    {
        using var archive = ZipFile.OpenRead(backupArchive.FilePath);
        var saveEntries = archive.Entries
            .Where(entry => entry.FullName.EndsWith(".save", StringComparison.OrdinalIgnoreCase))
            .ToArray();

        if (saveEntries.Length == 0)
        {
            throw new InvalidOperationException(
                $"Backup archive '{backupArchive.FileName}' does not contain any .save files.");
        }

        foreach (var entry in saveEntries)
        {
            var fileName = Path.GetFileName(entry.FullName);
            if (string.IsNullOrWhiteSpace(fileName))
            {
                continue;
            }

            var destinationPath = Path.Combine(stagingDirectory, fileName);
            entry.ExtractToFile(destinationPath, overwrite: true);
            File.SetLastWriteTime(destinationPath, entry.LastWriteTime.LocalDateTime);
        }
    }

    private static void MoveCurrentSaveFilesToBackup(
        string slotDirectory,
        string originalDirectory,
        List<(string OriginalPath, string BackupPath)> movedCurrentFiles)
    {
        var currentSaveFiles = Directory.EnumerateFiles(slotDirectory, "*.save", SearchOption.TopDirectoryOnly)
            .ToArray();

        foreach (var currentFile in currentSaveFiles)
        {
            var backupPath = Path.Combine(originalDirectory, Path.GetFileName(currentFile));
            File.Move(currentFile, backupPath);
            movedCurrentFiles.Add((currentFile, backupPath));
        }
    }

    private static void MoveStagedFilesIntoSlot(
        string stagingDirectory,
        string slotDirectory,
        List<string> restoredFiles)
    {
        var stagedFiles = Directory.EnumerateFiles(stagingDirectory, "*.save", SearchOption.TopDirectoryOnly)
            .ToArray();

        foreach (var stagedFile in stagedFiles)
        {
            var destinationPath = Path.Combine(slotDirectory, Path.GetFileName(stagedFile));
            File.Move(stagedFile, destinationPath);
            restoredFiles.Add(destinationPath);
        }
    }

    private static void RollBackRestore(
        List<(string OriginalPath, string BackupPath)> movedCurrentFiles,
        List<string> restoredFiles,
        string originalDirectory)
    {
        foreach (var restoredFile in restoredFiles)
        {
            SafeDeleteFile(restoredFile);
        }

        for (var index = movedCurrentFiles.Count - 1; index >= 0; index--)
        {
            var (originalPath, backupPath) = movedCurrentFiles[index];
            if (!File.Exists(backupPath))
            {
                continue;
            }

            SafeDeleteFile(originalPath);
            File.Move(backupPath, originalPath);
        }

        SafeDeleteDirectory(originalDirectory);
    }

    private static string CreateUniqueBackupPath(string slotDirectory)
    {
        var timestamp = DateTimeOffset.Now.ToString("yyyy-MM-ddTHH.mm.ss.fffffffzzz").Replace(':', '.');
        var baseName = $"Backup{timestamp}.zip";
        var candidatePath = Path.Combine(slotDirectory, baseName);
        var suffix = 1;

        while (File.Exists(candidatePath))
        {
            candidatePath = Path.Combine(slotDirectory, $"Backup{timestamp}_{suffix}.zip");
            suffix++;
        }

        return candidatePath;
    }

    private static void SafeDeleteFile(string filePath)
    {
        try
        {
            if (File.Exists(filePath))
            {
                File.Delete(filePath);
            }
        }
        catch
        {
            // Best effort cleanup only.
        }
    }

    private static void SafeDeleteDirectory(string directoryPath)
    {
        try
        {
            if (Directory.Exists(directoryPath))
            {
                Directory.Delete(directoryPath, recursive: true);
            }
        }
        catch
        {
            // Best effort cleanup only.
        }
    }
}
