using System.IO.Compression;
using System.Text.Json;

namespace Hub.Core.Mods;

/// <summary>Extracts a package and records every change, so uninstall leaves the folder as it was.</summary>
public static class ModInstaller
{
    sealed record Manifest(string Target, int CreatedLevels, List<string> Files, List<string> Backups, List<string> Folders);

    /// <summary>The manifest is saved before each change, so an install cut short can still be undone.</summary>
    public static void InstallZip(byte[] package, string target, string manifestPath)
    {
        if (File.Exists(manifestPath) || Directory.Exists(BackupFolder(manifestPath)))
            throw new ModInstallException("An earlier install was not undone. Uninstall it first.");
        string root = Path.TrimEndingDirectorySeparator(Path.GetFullPath(target));
        using var zip = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read);
        // every entry is checked before anything is written
        var entries = zip.Entries.Select(entry => (entry, path: Inside(root, entry.FullName))).ToList();
        var manifest = new Manifest(root, MissingLevels(root), [], [], []);
        string backups = BackupFolder(manifestPath);
        void Save() => File.WriteAllText(manifestPath, JsonSerializer.Serialize(manifest));
        try
        {
            Save();
            Directory.CreateDirectory(root);
            foreach (var (entry, path) in entries)
            {
                bool isFolder = entry.FullName.EndsWith('/');
                string folder = isFolder ? path : Path.GetDirectoryName(path)!;
                manifest.Folders.AddRange(MissingFolders(root, folder));
                Save();
                Directory.CreateDirectory(folder);
                if (isFolder) continue;
                string relative = Path.GetRelativePath(root, path);
                if (!manifest.Files.Contains(relative))
                {
                    if (File.Exists(path))
                    {
                        string backup = Path.Combine(backups, relative);
                        Directory.CreateDirectory(Path.GetDirectoryName(backup)!);
                        File.Copy(path, backup, overwrite: true);
                        manifest.Backups.Add(relative);
                    }
                    manifest.Files.Add(relative);
                    Save();
                }
                entry.ExtractToFile(path, overwrite: true);
            }
        }
        catch
        {
            // a rollback that fails keeps the manifest and backups, so a later uninstall can finish it
            if (Restore(manifest, backups).Count == 0) Forget(manifestPath);
            throw;
        }
    }

    /// <summary>Refuses a manifest recorded for another folder: it lives where any program of this user can edit it.</summary>
    public static void Uninstall(string manifestPath, string expectedTarget)
    {
        var manifest = JsonSerializer.Deserialize<Manifest>(File.ReadAllText(manifestPath))
            ?? throw new InvalidDataException(manifestPath + " is empty");
        string expected = Path.TrimEndingDirectorySeparator(Path.GetFullPath(expectedTarget));
        // Steam's "Move install folder" takes the files along, and the record's paths are relative, so undo them there
        if (!Directory.Exists(manifest.Target) && Directory.Exists(expected))
        {
            // none of its files there means a fresh install elsewhere, not a move: leave that install alone
            if (!manifest.Files.Any(relative => File.Exists(Inside(expected, relative)))) { Forget(manifestPath); return; }
            manifest = manifest with { Target = expected };
        }
        if (!string.Equals(manifest.Target, expected, StringComparison.OrdinalIgnoreCase))
            throw new ModInstallException($"The install record points at {manifest.Target}, not {expected}, so nothing was changed.");
        var failures = Restore(manifest, BackupFolder(manifestPath));
        if (failures.Count > 0) throw new ModInstallException("Some files couldn't be put back (is the game running?): " + string.Join("; ", failures));
        Forget(manifestPath);
    }

    /// <summary>Drops the record without touching the game folder, e.g. when the game itself is gone.</summary>
    public static void Forget(string manifestPath)
    {
        if (Directory.Exists(BackupFolder(manifestPath))) Directory.Delete(BackupFolder(manifestPath), recursive: true);
        File.Delete(manifestPath);
    }

    static string BackupFolder(string manifestPath) => manifestPath + ".backup";

    // Tries every change and reports the ones that failed, so one locked file doesn't strand the rest.
    static List<string> Restore(Manifest manifest, string backups)
    {
        var failures = new List<string>();
        void Try(string relative, Action change)
        {
            try { change(); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException) { failures.Add($"{relative}: {error.Message}"); }
        }
        foreach (string relative in manifest.Files)
        {
            string path = Inside(manifest.Target, relative);
            Try(relative, () => { if (File.Exists(path)) File.Delete(path); });
        }
        foreach (string relative in manifest.Backups)
        {
            string path = Inside(manifest.Target, relative), backup = Inside(backups, relative);
            Try(relative, () =>
            {
                Directory.CreateDirectory(Path.GetDirectoryName(path)!);
                File.Copy(backup, path, overwrite: true);
            });
        }
        var created = Enumerable.Reverse(manifest.Folders).Select(relative => Inside(manifest.Target, relative)).ToList();
        for (string? level = manifest.Target; created.Count < manifest.Folders.Count + manifest.CreatedLevels && level is not null; level = Path.GetDirectoryName(level))
            created.Add(level);
        foreach (string folder in created)
            Try(folder, () => { if (Directory.Exists(folder) && !Directory.EnumerateFileSystemEntries(folder).Any()) Directory.Delete(folder); });
        return failures;
    }

    static string Inside(string root, string relative)
    {
        string path = Path.GetFullPath(Path.Combine(root, relative));
        if (!path.StartsWith(Path.TrimEndingDirectorySeparator(root) + Path.DirectorySeparatorChar, StringComparison.OrdinalIgnoreCase))
            throw new InvalidDataException($"{relative} would land outside {root}");
        return path;
    }

    static int MissingLevels(string root)
    {
        int levels = 0;
        for (string? current = root; current is not null && !Directory.Exists(current); current = Path.GetDirectoryName(current)) levels++;
        return levels;
    }

    static List<string> MissingFolders(string root, string folder)
    {
        var missing = new List<string>();
        for (string? current = Path.TrimEndingDirectorySeparator(folder); current is not null && current.Length > root.Length && !Directory.Exists(current); current = Path.GetDirectoryName(current))
            missing.Insert(0, Path.GetRelativePath(root, current));
        return missing;
    }
}
