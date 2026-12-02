using Hub.Core.Mods;
using static Hub.Tests.ModTestSupport;

namespace Hub.Tests;

public static class ModInstallerTests
{
    public static void TestUninstallLeavesTheFolderExactlyAsBefore()
    {
        string target = TempFolder.Create();
        Directory.CreateDirectory(Path.Combine(target, "BepInEx", "config"));
        File.WriteAllText(Path.Combine(target, "keep.txt"), "mine");
        File.WriteAllText(Path.Combine(target, "BepInEx", "config", "shared.cfg"), "original");
        string before = Snapshot(target);
        string manifest = Path.Combine(TempFolder.Create(), "step.json");

        ModInstaller.InstallZip(Bytes(("BepInEx/config/shared.cfg", "modded"), ("BepInEx/plugins/ZKidz/Fix.dll", "dll")), target, manifest);
        Check.Equal("modded", File.ReadAllText(Path.Combine(target, "BepInEx", "config", "shared.cfg")), "overwrote");
        Check.True(File.Exists(Path.Combine(target, "BepInEx", "plugins", "ZKidz", "Fix.dll")), "added");

        ModInstaller.Uninstall(manifest, target);
        Check.Equal(before, Snapshot(target), "folder after uninstall");
        Check.True(!File.Exists(manifest), "manifest removed");
    }

    public static void TestUninstallRemovesATargetFolderTheInstallCreated()
    {
        string game = TempFolder.Create();
        string before = Snapshot(game);
        string manifest = Path.Combine(TempFolder.Create(), "step.json");
        ModInstaller.InstallZip(Bytes(("a.xml", "x")), Path.Combine(game, "mods"), manifest);
        ModInstaller.Uninstall(manifest, Path.Combine(game, "mods"));
        Check.Equal(before, Snapshot(game), "mods folder removed again");
    }

    public static void TestAManifestRecordedForAnotherFolderIsRefused()
    {
        string game = TempFolder.Create(), elsewhere = TempFolder.Create();
        File.WriteAllText(Path.Combine(elsewhere, "keep.dll"), "theirs");
        string manifest = Path.Combine(TempFolder.Create(), "step.json");
        ModInstaller.InstallZip(Bytes(("keep.dll", "mod")), game, manifest);
        File.WriteAllText(manifest, File.ReadAllText(manifest).Replace(Path.TrimEndingDirectorySeparator(Path.GetFullPath(game)).Replace("\\", "\\\\"), elsewhere.Replace("\\", "\\\\")));
        bool refused = false;
        try { ModInstaller.Uninstall(manifest, game); }
        catch (Hub.Core.Mods.ModInstallException) { refused = true; }
        Check.True(refused, "refused");
        Check.Equal("theirs", File.ReadAllText(Path.Combine(elsewhere, "keep.dll")), "other folder untouched");
    }

    public static void TestAnUninstallBlockedByALockedFileKeepsItsRecords()
    {
        string target = TempFolder.Create();
        File.WriteAllText(Path.Combine(target, "shared.cfg"), "original");
        string before = Snapshot(target);
        string manifest = Path.Combine(TempFolder.Create(), "step.json");
        ModInstaller.InstallZip(Bytes(("shared.cfg", "modded"), ("Fix.dll", "dll")), target, manifest);
        bool refused = false;
        using (new FileStream(Path.Combine(target, "Fix.dll"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            try { ModInstaller.Uninstall(manifest, target); }
            catch (Hub.Core.Mods.ModInstallException) { refused = true; }
        }
        Check.True(refused, "reported");
        Check.True(File.Exists(manifest) && Directory.Exists(manifest + ".backup"), "records kept");
        ModInstaller.Uninstall(manifest, target);
        Check.Equal(before, Snapshot(target), "finished once the file was free");
    }

    public static void TestAModInAGameFolderThatMovedIsRemovedFromItsNewPlace()
    {
        string root = TempFolder.Create();
        string oldPlace = Path.Combine(root, "old"), newPlace = Path.Combine(root, "new");
        Directory.CreateDirectory(oldPlace);
        File.WriteAllText(Path.Combine(oldPlace, "shared.cfg"), "original");
        string before = Snapshot(oldPlace);
        string manifest = Path.Combine(TempFolder.Create(), "step.json");
        ModInstaller.InstallZip(Bytes(("shared.cfg", "modded"), ("a.dll", "x")), oldPlace, manifest);
        Directory.Move(oldPlace, newPlace); // Steam's "Move install folder"
        ModInstaller.Uninstall(manifest, newPlace);
        Check.Equal(before, Snapshot(newPlace), "undone in the new place, original back");
    }

    public static void TestAReinstallElsewhereIsNotTreatedAsAMove()
    {
        string root = TempFolder.Create();
        string oldPlace = Path.Combine(root, "old"), newPlace = Path.Combine(root, "new");
        Directory.CreateDirectory(oldPlace);
        File.WriteAllText(Path.Combine(oldPlace, "shared.cfg"), "original");
        string manifest = Path.Combine(TempFolder.Create(), "step.json");
        ModInstaller.InstallZip(Bytes(("shared.cfg", "modded"), ("a.dll", "x")), oldPlace, manifest);
        Directory.Delete(oldPlace, recursive: true); // uninstalled, then installed fresh elsewhere
        Directory.CreateDirectory(newPlace);
        File.WriteAllText(Path.Combine(newPlace, "game.exe"), "fresh");
        string before = Snapshot(newPlace);
        ModInstaller.Uninstall(manifest, newPlace);
        Check.Equal(before, Snapshot(newPlace), "fresh install untouched");
        Check.True(!File.Exists(manifest), "record dropped");
    }

    public static void TestAnEntryOutsideTheTargetIsRefusedAndNothingIsWritten()
    {
        string root = TempFolder.Create();
        string target = Path.Combine(root, "game");
        Directory.CreateDirectory(target);
        string manifest = Path.Combine(root, "step.json");
        bool refused = false;
        try { ModInstaller.InstallZip(Bytes(("ok.txt", "fine"), ("../escaped.txt", "evil")), target, manifest); }
        catch (InvalidDataException) { refused = true; }
        Check.True(refused, "refused");
        Check.True(!File.Exists(Path.Combine(root, "escaped.txt")) && !File.Exists(Path.Combine(target, "ok.txt")), "nothing written");
        Check.True(!File.Exists(manifest), "no manifest");
    }
}
