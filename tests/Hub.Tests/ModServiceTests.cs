using Hub.Core;
using Hub.Core.Mods;
using static Hub.Tests.ModTestSupport;

namespace Hub.Tests;

public static class ModServiceTests
{
    sealed class Harness
    {
        public readonly string Game = TempFolder.Create(), State = TempFolder.Create();
        public readonly List<string> Runs = [];
        public readonly Dictionary<string, byte[]> Http = [];
        public Func<string, int> Exit = _ => 0;

        public ModService Service(bool elevated = false) => new(new ReleaseClient(new HttpClient(new FakeHttp(Http))), State,
            (exe, args, folder) => { Runs.Add(Path.GetFileName(exe) + " " + args); return Exit(args); }, elevated: elevated);

        public ModEntry Humankind() => new("hk", "Fixes", "humankind", "",
        [
            new ExtractStep("loader", Serve("loader", Zip(("winhttp.dll", "new loader"))), _ => Game, SkipIfExists: "winhttp.dll"),
            new ExtractStep("plugins", Serve("plugins", Zip(("BepInEx/config/shared.cfg", "modded"), ("BepInEx/plugins/ZKidz/Fix.dll", "dll"))), _ => Game),
        ]);

        public AssetSource Serve(string repo, string zipPath)
        {
            byte[] bytes = File.ReadAllBytes(zipPath);
            string url = $"https://github.com/o/{repo}/releases/download/v1/{repo}.zip";
            Http[$"https://api.github.com/repos/o/{repo}/releases/latest"] = FakeHttp.Json(
                "{\"tag_name\":\"v1\",\"assets\":[{\"name\":\"" + repo + ".zip\",\"browser_download_url\":\"" + url + "\",\"digest\":\"sha256:" + Sha256(bytes) + "\"}]}");
            Http[url] = bytes;
            return new AssetSource("o", repo, null, repo);
        }
    }

    public static void TestAnExtractStepWhoseMarkerExistsIsSkippedAndLeftOnUninstall()
    {
        var h = new Harness();
        File.WriteAllText(Path.Combine(h.Game, "winhttp.dll"), "existing loader");
        var mod = new ModEntry("hk", "Fixes", "humankind", "",
        [
            new ExtractStep("loader", h.Serve("loader", Zip(("winhttp.dll", "new loader"))), _ => h.Game, SkipIfExists: "winhttp.dll"),
            new ExtractStep("plugins", h.Serve("plugins", Zip(("BepInEx/plugins/ZKidz/Fix.dll", "dll"))), _ => h.Game),
        ]);
        var service = h.Service();
        service.Install(mod).Wait();
        Check.True(service.IsInstalled(mod), "installed");
        Check.Equal("existing loader", File.ReadAllText(Path.Combine(h.Game, "winhttp.dll")), "loader untouched");
        service.Uninstall(mod);
        Check.True(!service.IsInstalled(mod), "uninstalled");
        Check.Equal("winhttp.dll=existing loader", Snapshot(h.Game), "only the pre-existing loader remains");
    }

    public static void TestUpdatingKeepsTheLoaderTheHubInstalled()
    {
        var h = new Harness();
        var service = h.Service();
        service.Install(h.Humankind()).Wait();
        service.Install(h.Humankind()).Wait();
        Check.Equal("new loader", File.ReadAllText(Path.Combine(h.Game, "winhttp.dll")), "loader still there after an update");
    }

    public static void TestReinstallAfterAnInterruptedInstallRestoresTheOriginals()
    {
        var h = new Harness();
        Directory.CreateDirectory(Path.Combine(h.Game, "BepInEx", "config"));
        File.WriteAllText(Path.Combine(h.Game, "BepInEx", "config", "shared.cfg"), "original");
        string before = Snapshot(h.Game);
        var service = h.Service();
        service.Install(h.Humankind()).Wait();
        File.Delete(Path.Combine(h.State, "hk", "installed.txt")); // closed before the install finished
        service.Install(h.Humankind()).Wait();
        service.Uninstall(h.Humankind());
        Check.Equal(before, Snapshot(h.Game), "originals back after uninstall");
    }

    public static void TestUninstallSucceedsAfterTheModFolderWasDeleted()
    {
        var h = new Harness();
        var service = h.Service();
        service.Install(h.Humankind()).Wait();
        Directory.Delete(Path.Combine(h.Game, "BepInEx"), recursive: true);
        service.Uninstall(h.Humankind());
        Check.True(!service.IsInstalled(h.Humankind()), "uninstalled");
    }

    public static void TestAFailedInstallerRunIsUndone()
    {
        var h = new Harness { Exit = args => args == "install" ? 1 : 0 };
        var mod = new ModEntry("civ7", "Unit visuals", "civ7", "",
            [new InstallerStep("installer", h.Serve("civ", Zip(("ZKidz Unit Visuals/zk-unit-visuals.exe", "exe"))), "ZKidz Unit Visuals/zk-unit-visuals.exe", "install", "uninstall")]);
        try { h.Service().Install(mod).Wait(); } catch (AggregateException) { }
        Check.Equal("zk-unit-visuals.exe install|zk-unit-visuals.exe uninstall", string.Join("|", h.Runs), "undone with its own uninstaller");
    }

    public static void TestAnInstallerStepRunsItsInstallerAndLaterItsUninstaller()
    {
        var h = new Harness();
        var mod = new ModEntry("civ7", "Unit visuals", "civ7", "",
            [new InstallerStep("installer", h.Serve("civ", Zip(("ZKidz Unit Visuals/zk-unit-visuals.exe", "exe"))), "ZKidz Unit Visuals/zk-unit-visuals.exe", "install", "uninstall")]);
        var service = h.Service();
        service.Install(mod).Wait();
        service.Uninstall(mod);
        Check.Equal("zk-unit-visuals.exe install|zk-unit-visuals.exe uninstall", string.Join("|", h.Runs), "runs");
    }

    public static void TestAMissingTargetFolderStopsTheInstallWithAReason()
    {
        var h = new Harness();
        var mod = new ModEntry("anno", "Tiers", "anno1800", "", [new ExtractStep("mod", h.Serve("anno", Zip(("a.xml", "x"))), _ => null)]);
        bool refused = false;
        try { h.Service().Install(mod).Wait(); }
        catch (AggregateException error) when (error.InnerException is ModInstallException) { refused = true; }
        Check.True(refused, "refused");
        Check.True(!h.Service().IsInstalled(mod), "not installed");
    }

    public static void TestTheCatalogPinsEveryPackageAndCoversEveryMod()
    {
        var mods = ModCatalog.All;
        Check.Equal("civ7,humankind,anno1800,anno117,el2,gladius,gladius,gladius,gladius,gladius,gladius,gladius,gladius,gladius", string.Join(",", mods.Select(mod => mod.GameId)), "games");
        var loader = mods.Single(mod => mod.GameId == "humankind").Steps.OfType<ExtractStep>().First().Source;
        Check.Equal("6c57a714a892efb4e9e1fef63d608a3391f30ec984031c465404e4ee381a0755", loader.PinnedSha256, "BepInEx pin");
        foreach (var source in mods.SelectMany(mod => mod.Steps).Select(step => step.Source))
            Check.True(source.Tag is not null && source.PinnedSha256?.Length == 64, source.NamePrefix + " pinned");
    }

    public static void TestPackagesOnOneReleaseHaveDistinctNamePrefixes()
    {
        // the asset lookup takes the first name starting with the prefix, so one prefix must never start another
        var sources = ModCatalog.All.SelectMany(mod => mod.Steps).Select(step => step.Source).ToList();
        foreach (var source in sources)
            foreach (var other in sources.Where(other => other != source && other.Owner == source.Owner && other.Repo == source.Repo && other.Tag == source.Tag))
                Check.True(!other.NamePrefix.StartsWith(source.NamePrefix, StringComparison.Ordinal), $"{source.NamePrefix} also matches {other.NamePrefix}");
    }

    public static void TestGladiusModsGoToTheProxyStudiosModsFolder()
    {
        string documents = TempFolder.Create();
        string gladius = Path.Combine("Proxy Studios", "Gladius");
        Check.Equal(null, ModCatalog.DocumentsMods(documents, gladius, "Mods"), "game never started");
        Directory.CreateDirectory(Path.Combine(documents, gladius));
        Check.Equal(Path.Combine(documents, gladius, "Mods"), ModCatalog.DocumentsMods(documents, gladius, "Mods"), "Mods folder");
    }

    public static void TestGladiusModsComeFromTheirOwnRelease()
    {
        foreach (var mod in ModCatalog.All.Where(mod => mod.GameId == "gladius"))
        {
            var source = mod.Steps.Single().Source;
            Check.Equal("wh40k-gladius-mods@v1.1.0", $"{source.Repo}@{source.Tag}", mod.Id + " release");
            Check.Equal($"mods-{mod.Id}-", source.NamePrefix, mod.Id + " asset");
        }
    }

    public static void TestTheSummaryCountsInstalledModsOfAGame()
    {
        var h = new Harness();
        var service = h.Service();
        ModEntry Mod(string id) => new(id, id, "gladius", "", [new ExtractStep("files", h.Serve(id, Zip(($"{id}/Data/a.xml", "x"))), _ => h.Game)]);
        var console = Mod("console");
        var pack = Mod("pack");
        Check.Equal("Not installed", service.InstalledSummary([console]), "one mod, none");
        Check.Equal("Not installed", service.InstalledSummary([console, pack]), "two mods, none");
        service.Install(console).Wait();
        Check.Equal("Installed", service.InstalledSummary([console]), "one mod, installed");
        Check.Equal("1 of 2 installed", service.InstalledSummary([console, pack]), "two mods, one");
        service.Install(pack).Wait();
        Check.Equal("2 of 2 installed", service.InstalledSummary([console, pack]), "two mods, both");
    }

    public static void TestAGladiusModInstallsBesideOtherModsAndUninstallsCleanly()
    {
        var h = new Harness();
        Directory.CreateDirectory(Path.Combine(h.Game, "MyOwnMod", "Data"));
        File.WriteAllText(Path.Combine(h.Game, "MyOwnMod", "Data", "Units.xml"), "mine");
        string before = Snapshot(h.Game);
        var mod = new ModEntry("gladius-cheat-pack", "Cheat Pack", "gladius", "",
            [new ExtractStep("mod", h.Serve("pack", Zip(("ZKidzCheatPack/Data/World/Factions/Orks.xml.ext", "<faction/>"))), _ => h.Game)]);
        var service = h.Service();
        service.Install(mod).Wait();
        Check.Equal("<faction/>", File.ReadAllText(Path.Combine(h.Game, "ZKidzCheatPack", "Data", "World", "Factions", "Orks.xml.ext")), "installed");
        service.Uninstall(mod);
        Check.Equal(before, Snapshot(h.Game), "only the player's own mod remains");
    }

    public static void TestTheDevConsoleComesFromItsOwnReleaseAndGoesIntoPlugins()
    {
        string root = TempFolder.Create(), steam = Path.Combine(root, "Steam");
        Directory.CreateDirectory(Path.Combine(steam, "steamapps"));
        File.WriteAllText(Path.Combine(steam, "steamapps", "appmanifest_3407390.acf"), "\"AppState\" { \"installdir\" \"ENDLESS Legend 2\" }");
        var steps = ModCatalog.All.Single(mod => mod.GameId == "el2").Steps.OfType<ExtractStep>().ToList();
        string game = Path.Combine(steam, "steamapps", "common", "ENDLESS Legend 2");
        Check.Equal("BepInEx,endless-legend-2-dev-console", string.Join(",", steps.Select(step => step.Source.Repo)), "sources");
        Check.Equal("winhttp.dll", steps[0].SkipIfExists, "an existing BepInEx is left alone");
        Check.Equal("v2.0.0", steps[1].Source.Tag, "console tag");
        Check.Equal(game, steps[0].Target(new SteamLibrary(steam)), "loader target");
        Check.Equal(Path.Combine(game, "BepInEx", "plugins"), steps[1].Target(new SteamLibrary(steam)), "console target");
    }

    public static void TestInstallingOverAnOlderConsoleRestoresItOnUninstall()
    {
        var h = new Harness();
        string plugins = Path.Combine(h.Game, "BepInEx", "plugins");
        Directory.CreateDirectory(plugins);
        File.WriteAllText(Path.Combine(plugins, "DevConsole.dll"), "1.7.0");
        string before = Snapshot(h.Game);
        var mod = new ModEntry("el2", "Dev Console", "el2", "",
            [new ExtractStep("console", h.Serve("console", Zip(("DevConsole.dll", "2.0.0"), ("INSTALL.txt", "i"), ("LICENSE", "l"))), _ => plugins)]);
        var service = h.Service();
        service.Install(mod).Wait();
        Check.Equal("2.0.0", File.ReadAllText(Path.Combine(plugins, "DevConsole.dll")), "new console installed");
        service.Uninstall(mod);
        Check.Equal(before, Snapshot(h.Game), "older console back, nothing left behind");
    }

    public static void TestAnElevatedHubLeavesModsAlone()
    {
        var h = new Harness();
        bool refused = false;
        try { h.Service(elevated: true).Install(h.Humankind()).Wait(); }
        catch (AggregateException error) when (error.InnerException is ModInstallException) { refused = true; }
        Check.True(refused, "refused");
        Check.Equal("", Snapshot(h.Game), "nothing written");
    }

    public static void TestASecondChangeWhileOneRunsIsRefused()
    {
        var h = new Harness();
        using var release = new ManualResetEventSlim();
        using var started = new ManualResetEventSlim();
        h.Exit = _ => { started.Set(); release.Wait(5000); return 0; };
        var mod = new ModEntry("civ7", "Unit visuals", "civ7", "",
            [new InstallerStep("installer", h.Serve("civ", Zip(("ZKidz Unit Visuals/zk-unit-visuals.exe", "exe"))), "ZKidz Unit Visuals/zk-unit-visuals.exe", "install", "uninstall")]);
        var service = h.Service();
        var first = Task.Run(() => service.Install(mod));
        started.Wait(5000);
        Check.True(service.IsBusy(mod), "busy while installing");
        bool refused = false;
        try { service.Uninstall(mod); }
        catch (ModInstallException) { refused = true; }
        release.Set();
        first.Wait();
        Check.True(refused, "second change refused");
        Check.True(service.IsInstalled(mod) && !service.IsBusy(mod), "first one finished");
    }

    public static void TestAFailedUpdateIsNotReportedAsInstalled()
    {
        var h = new Harness();
        var service = h.Service();
        service.Install(h.Humankind()).Wait();
        using (new FileStream(Path.Combine(h.Game, "BepInEx", "plugins", "ZKidz", "Fix.dll"), FileMode.Open, FileAccess.Read, FileShare.None))
        {
            try { service.Install(h.Humankind()).Wait(); } catch (AggregateException) { }
        }
        Check.True(!service.IsInstalled(h.Humankind()), "half-removed is not installed");
        Check.True(service.HasRecords(h.Humankind()), "what's left can still be uninstalled");
        Check.True(service.LastError(h.Humankind())?.Length > 0, "the reason is kept for the page");
        service.Install(h.Humankind()).Wait();
        Check.True(service.IsInstalled(h.Humankind()) && service.LastError(h.Humankind()) is null, "a retry finishes and clears it");
    }

    static ModEntry Civ7(Harness h) => new("civ7", "Unit visuals", "civ7", "",
        [new InstallerStep("installer", h.Serve("civ", Zip(("ZKidz Unit Visuals/zk-unit-visuals.exe", "exe"))), "ZKidz Unit Visuals/zk-unit-visuals.exe", "install", "uninstall")]);

    static string KeptExe(Harness h) => Path.Combine(h.State, "civ7", "installer", "ZKidz Unit Visuals", "zk-unit-visuals.exe");

    public static void TestAQuarantinedInstallerIsClearedOnRetry()
    {
        var h = new Harness();
        h.Exit = _ => { File.Delete(KeptExe(h)); throw new System.ComponentModel.Win32Exception(2); };
        try { h.Service().Install(Civ7(h)).Wait(); } catch (AggregateException) { }
        h.Exit = _ => 0;
        h.Service().Install(Civ7(h)).Wait();
        Check.True(h.Service().IsInstalled(Civ7(h)), "the retry finishes");
    }

    public static void TestAnInstallerRemovedAfterItRanIsReportedNotForgotten()
    {
        var h = new Harness();
        var service = h.Service();
        service.Install(Civ7(h)).Wait();
        File.Delete(KeptExe(h)); // antivirus, weeks later
        bool reported = false;
        try { service.Uninstall(Civ7(h)); }
        catch (ModInstallException) { reported = true; }
        Check.True(reported && service.IsInstalled(Civ7(h)), "reported, not silently dropped");
        service.Install(Civ7(h)).Wait();
        service.Uninstall(Civ7(h));
        Check.Equal("uninstall", h.Runs[^1].Split(' ')[^1], "a reinstall makes uninstall possible again");
    }

    public static void TestAReinstallThatIsQuarantinedAgainKeepsTheRecord()
    {
        var h = new Harness();
        h.Service().Install(Civ7(h)).Wait();
        File.Delete(KeptExe(h));
        h.Exit = _ => { File.Delete(KeptExe(h)); throw new System.ComponentModel.Win32Exception(2); };
        try { h.Service().Install(Civ7(h)).Wait(); } catch (AggregateException) { }
        Check.True(h.Service().HasRecords(Civ7(h)), "record kept: the first install's changes are still in the game");
        bool reported = false;
        try { h.Service().Uninstall(Civ7(h)); }
        catch (ModInstallException) { reported = true; }
        Check.True(reported, "uninstall still says why");
    }

    public static void TestAnInstallerThatCannotStartLeavesNoStuckState()
    {
        var h = new Harness { Exit = _ => throw new System.ComponentModel.Win32Exception(2) };
        var mod = new ModEntry("civ7", "Unit visuals", "civ7", "",
            [new InstallerStep("installer", h.Serve("civ", Zip(("ZKidz Unit Visuals/zk-unit-visuals.exe", "exe"))), "ZKidz Unit Visuals/zk-unit-visuals.exe", "install", "uninstall")]);
        bool reported = false;
        try { h.Service().Install(mod).Wait(); }
        catch (AggregateException error) when (error.InnerException is ModInstallException) { reported = true; }
        Check.True(reported, "reported as a mod error");
        h.Exit = _ => 0;
        h.Service().Install(mod).Wait();
        Check.True(h.Service().IsInstalled(mod), "a later install works");
    }
}
