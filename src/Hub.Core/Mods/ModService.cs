using System.Collections.Concurrent;
using System.ComponentModel;
using System.Diagnostics;
using System.IO.Compression;

namespace Hub.Core.Mods;

public sealed class ModInstallException(string message) : Exception(message);

public sealed record ModEntry(string Id, string Title, string GameId, string Description, IReadOnlyList<ModStep> Steps);

public abstract record ModStep(string Id, AssetSource Source);

/// <summary>Extracts into a folder; skipped, and left alone on uninstall, when SkipIfExists is already there.</summary>
public sealed record ExtractStep(string Id, AssetSource Source, Func<SteamLibrary?, string?> Target, string? SkipIfExists = null) : ModStep(Id, Source);

/// <summary>Keeps the package and runs its own installer, which tracks what it writes.</summary>
public sealed record InstallerStep(string Id, AssetSource Source, string Exe, string InstallArguments, string UninstallArguments) : ModStep(Id, Source);

/// <summary>Installs, updates and removes mods; per-mod state lives in its own folder under stateFolder.</summary>
public sealed class ModService(ReleaseClient releases, string stateFolder, Func<string, string, string, int> run, SteamLibrary? steam = null, bool elevated = false)
{
    const string InstalledMarker = "installed.txt";
    readonly ConcurrentDictionary<string, bool> busy = new();
    readonly ConcurrentDictionary<string, string> lastErrors = new();

    public static ModService CreateDefault(ReleaseClient releases, SteamLibrary? steam, bool elevated) =>
        new(releases, Path.Combine(HubPaths.AppData, "mods"), RunProcess, steam, elevated);

    public bool IsInstalled(ModEntry mod) => File.Exists(Path.Combine(Folder(mod), InstalledMarker));
    public bool IsBusy(ModEntry mod) => busy.ContainsKey(mod.Id);

    /// <summary>"Installed" or "Not installed" for one mod; "n of m installed" once any of several is.</summary>
    public string InstalledSummary(IReadOnlyCollection<ModEntry> mods)
    {
        int installed = mods.Count(IsInstalled);
        if (installed == 0) return "Not installed";
        return mods.Count == 1 ? "Installed" : $"{installed} of {mods.Count} installed";
    }

    /// <summary>Something of this mod is still recorded, e.g. after an update that couldn't finish.</summary>
    public bool HasRecords(ModEntry mod) => Directory.Exists(Folder(mod));

    /// <summary>Why the last change didn't finish, kept so a page built later can still say.</summary>
    public string? LastError(ModEntry mod) => lastErrors.TryGetValue(mod.Id, out string? error) ? error : null;

    /// <summary>Downloads and verifies every package before changing anything; a reinstall is how an update happens.</summary>
    public async Task Install(ModEntry mod)
    {
        using var claim = Claim(mod);
        try
        {
            await InstallClaimed(mod);
            lastErrors.TryRemove(mod.Id, out _);
        }
        catch (Exception error)
        {
            lastErrors[mod.Id] = error.Message;
            throw;
        }
    }

    public void Uninstall(ModEntry mod)
    {
        using var claim = Claim(mod);
        try
        {
            RemoveAll(mod);
            if (Directory.Exists(Folder(mod))) Directory.Delete(Folder(mod), recursive: true);
            lastErrors.TryRemove(mod.Id, out _);
        }
        catch (Exception error)
        {
            lastErrors[mod.Id] = error.Message;
            throw;
        }
    }

    async Task InstallClaimed(ModEntry mod)
    {
        var packages = new List<(ModStep Step, string? Target, byte[] Package)>();
        foreach (var step in mod.Steps)
        {
            string? target = null;
            if (step is ExtractStep extract)
            {
                target = extract.Target(steam) ?? throw new ModInstallException($"{mod.Title}: the game was not found on this PC");
                // someone else's copy is left alone; the hub's own copy is reinstalled with the rest
                bool foreign = extract.SkipIfExists is { } marker && File.Exists(Path.Combine(target, marker)) && !File.Exists(Manifest(mod, step));
                if (foreign) continue;
            }
            packages.Add((step, target, await releases.Download(await releases.FindAsset(step.Source))));
        }

        if (IsInstalled(mod)) File.Delete(Path.Combine(Folder(mod), InstalledMarker)); // a half-removed install is not installed
        RemoveAll(mod, reinstalling: true); // the previous install, or whatever an interrupted one left
        Directory.CreateDirectory(Folder(mod));
        try
        {
            foreach (var (step, target, package) in packages) Apply(mod, step, target, package);
        }
        catch
        {
            try
            {
                RemoveAll(mod);
                Directory.Delete(Folder(mod), recursive: true);
            }
            catch (ModInstallException) { } // records stay, so Uninstall can finish the rollback later
            throw;
        }
        File.WriteAllText(Path.Combine(Folder(mod), InstalledMarker), DateTime.UtcNow.ToString("O"));
    }

    // An elevated hub would act on records any program of this user can edit; mods never need administrator.
    IDisposable Claim(ModEntry mod)
    {
        if (elevated) throw new ModInstallException("The hub is running as administrator, so it leaves mods alone. Start it normally to change mods.");
        if (!busy.TryAdd(mod.Id, true)) throw new ModInstallException($"{mod.Title} is already being changed.");
        return new Release(() => busy.TryRemove(mod.Id, out _));
    }

    sealed class Release(Action release) : IDisposable
    {
        public void Dispose() => release();
    }

    string Folder(ModEntry mod) => Path.Combine(stateFolder, mod.Id);
    string Manifest(ModEntry mod, ModStep step) => Path.Combine(Folder(mod), step.Id + ".json");
    string Kept(ModEntry mod, ModStep step) => Path.Combine(Folder(mod), step.Id);
    string Ran(ModEntry mod, ModStep step) => Path.Combine(Folder(mod), step.Id + ".ran");

    void Apply(ModEntry mod, ModStep step, string? target, byte[] package)
    {
        switch (step)
        {
            case ExtractStep:
                ModInstaller.InstallZip(package, target!, Manifest(mod, step));
                break;
            case InstallerStep installer:
                using (var zip = new ZipArchive(new MemoryStream(package), ZipArchiveMode.Read)) zip.ExtractToDirectory(Kept(mod, step), overwriteFiles: true);
                RunInstaller(mod, installer, installer.InstallArguments);
                File.WriteAllText(Ran(mod, step), DateTime.UtcNow.ToString("O"));
                break;
        }
    }

    /// <summary>Undoes every step it can and reports the rest together.</summary>
    void RemoveAll(ModEntry mod, bool reinstalling = false)
    {
        var failures = new List<string>();
        foreach (var step in mod.Steps.Reverse())
        {
            try { Remove(mod, step, reinstalling); }
            catch (Exception error) when (error is IOException or UnauthorizedAccessException or InvalidDataException or ModInstallException) { failures.Add(error.Message); }
        }
        if (failures.Count > 0) throw new ModInstallException(string.Join(" ", failures));
    }

    void Remove(ModEntry mod, ModStep step, bool reinstalling)
    {
        if (step is ExtractStep extract && File.Exists(Manifest(mod, step)))
        {
            if (extract.Target(steam) is { } target) ModInstaller.Uninstall(Manifest(mod, step), target);
            else ModInstaller.Forget(Manifest(mod, step)); // the game itself is gone, files and all
        }
        if (step is InstallerStep installer && Directory.Exists(Kept(mod, step)))
        {
            bool uninstalled = File.Exists(Path.Combine(Kept(mod, step), installer.Exe));
            if (uninstalled) RunInstaller(mod, installer, installer.UninstallArguments);
            // gone after it ran (antivirus, usually): its changes stay until a reinstall brings the uninstaller back
            else if (File.Exists(Ran(mod, step)) && !reinstalling) throw new ModInstallException($"{mod.Title}: its uninstaller is missing, often quarantined by antivirus. Restore it from quarantine or install again, then uninstall.");
            Directory.Delete(Kept(mod, step), recursive: true);
            if (uninstalled) File.Delete(Ran(mod, step)); // still in the game otherwise, so the marker stays
        }
    }

    void RunInstaller(ModEntry mod, InstallerStep step, string arguments)
    {
        string exe = Path.Combine(Kept(mod, step), step.Exe);
        int exitCode;
        try { exitCode = run(exe, arguments, Path.GetDirectoryName(exe)!); }
        catch (Win32Exception error) { throw new ModInstallException($"{mod.Title}: couldn't start {Path.GetFileName(exe)} ({error.Message})"); }
        if (exitCode != 0) throw new ModInstallException($"{mod.Title}: {Path.GetFileName(exe)} {arguments} failed (exit {exitCode})");
    }

    static int RunProcess(string exe, string arguments, string workingFolder)
    {
        // stdin is closed so an installer that asks a question cannot hang the hub
        using var process = Process.Start(new ProcessStartInfo(exe, arguments) { WorkingDirectory = workingFolder, UseShellExecute = false, CreateNoWindow = true, RedirectStandardInput = true })
            ?? throw new ModInstallException("Could not start " + exe);
        process.StandardInput.Close();
        process.WaitForExit();
        return process.ExitCode;
    }
}
