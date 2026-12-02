using System.Security.AccessControl;
using System.Security.Principal;
using Hub.Core;
using Hub.Core.Mods;
using Trainers.Dow4;
using Trainers.Rotr;

namespace Hub.Tests;

public static class HubAppSupportTests
{
    public static void TestLibraryArtIsFoundInHashedAndFlatCacheFolders()
    {
        string steam = TempFolder.Create();
        string hashed = Path.Combine(steam, "appcache", "librarycache", "100", "abc123");
        string flat = Path.Combine(steam, "appcache", "librarycache", "200");
        Directory.CreateDirectory(hashed);
        Directory.CreateDirectory(flat);
        File.WriteAllText(Path.Combine(hashed, "library_hero.jpg"), "hero");
        File.WriteAllText(Path.Combine(flat, "logo.png"), "logo");
        var library = new SteamLibrary(steam);
        Check.Equal(Path.Combine(hashed, "library_hero.jpg"), library.FindLibraryArt(100, "library_hero.jpg"), "hashed");
        Check.Equal(Path.Combine(flat, "logo.png"), library.FindLibraryArt(200, "logo.png"), "flat");
        Check.Equal(null, library.FindLibraryArt(300, "logo.png"), "missing");
    }

    public static void TestGroupsKeepTheirOrderAndBalanceAcrossTwoColumns()
    {
        static ToggleCheat Cheat(string group, int n) => new($"{group}{n}", "t", "h", group, true);
        var definitions = Enumerable.Range(0, 6).Select(n => Cheat("Economy", n))
            .Concat(Enumerable.Range(0, 7).Select(n => Cheat("Speed", n)))
            .Concat(Enumerable.Range(0, 15).Select(n => Cheat("Army", n)))
            .Concat(Enumerable.Range(0, 2).Select(n => Cheat("Rules", n))).ToList();
        var columns = CheatLayout.Columns(definitions, 2);
        Check.Equal("Economy,Army|Speed,Rules", string.Join("|", columns.Select(column => string.Join(",", column.Select(group => group.Name)))), "columns");
        Check.Equal(15, columns[0][1].Cheats.Count, "army keeps all its cheats");
    }

    public static void TestOneGroupStaysInOneColumn()
    {
        var columns = CheatLayout.Columns([new ToggleCheat("a", "t", "h", "Cheats", true)], 2);
        Check.Equal(1, columns.Count, "single column");
    }

    public static void TestOnlyANewerReleaseCountsAsAnUpdate()
    {
        Check.True(UpdateCheck.IsNewer("v1.0.1", new Version(1, 0, 0)), "patch newer");
        Check.True(UpdateCheck.IsNewer("1.1.0", new Version(1, 0, 9)), "no v prefix");
        Check.True(!UpdateCheck.IsNewer("v1.0.0", new Version(1, 0, 0)), "same");
        Check.True(!UpdateCheck.IsNewer("nightly", new Version(1, 0, 0)), "unparseable");
    }

    public static void TestTheLatestTagIsReadFromTheRelease()
    {
        var client = new ReleaseClient(new HttpClient(new FakeHttp(new()
        {
            ["https://api.github.com/repos/o/r/releases/latest"] = FakeHttp.Json("{\"tag_name\":\"v2.3.4\",\"assets\":[]}"),
        })));
        Check.Equal("v2.3.4", client.LatestTag("o", "r").Result, "tag");
    }

    public static void TestSidebarWordsFollowTheTrainerState()
    {
        Check.Equal(("Active", StatusTone.Live), TrainerStatusText.Describe(new TrainerStatus(TrainerState.Active, "x"), elevationMissing: false), "active");
        Check.Equal(("Waiting for the game", StatusTone.Idle), TrainerStatusText.Describe(new TrainerStatus(TrainerState.Waiting, "x"), elevationMissing: false), "waiting");
        Check.Equal(("Needs attention", StatusTone.Alert), TrainerStatusText.Describe(new TrainerStatus(TrainerState.Error, "x"), elevationMissing: false), "error");
        Check.Equal(("Needs administrator", StatusTone.Alert), TrainerStatusText.Describe(null, elevationMissing: true), "elevation first");
        Check.Equal(("Starting", StatusTone.Idle), TrainerStatusText.Describe(null, elevationMissing: false), "no status yet");
    }

    public static void TestASavedSliderValueOutsideItsRangeIsClamped()
    {
        CheatDefinition[] definitions = [new SliderCheat("Damage", "d", "", "g", 1, 10, 1, 1, "×")];
        Check.Equal(10.0, CheatValues.FromDefaults(definitions, _ => 50).Value("Damage"), "clamped to max");
    }

    public static void TestAFolderItsNonAdminOwnerCanReopenIsUnsafe()
    {
        var folder = new DirectoryInfo(TempFolder.Create());
        var locked = new DirectorySecurity();
        locked.SetAccessRuleProtection(isProtected: true, preserveInheritance: false);
        foreach (var sid in new[] { WellKnownSidType.BuiltinAdministratorsSid, WellKnownSidType.LocalSystemSid })
            locked.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(sid, null), FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
        folder.SetAccessControl(locked);
        try { Check.True(FolderSafety.IsWritableByNonAdmins(folder.FullName), "owner can grant itself write access"); }
        finally
        {
            locked.AddAccessRule(new FileSystemAccessRule(WindowsIdentity.GetCurrent().User!, FileSystemRights.FullControl,
                InheritanceFlags.ContainerInherit | InheritanceFlags.ObjectInherit, PropagationFlags.None, AccessControlType.Allow));
            folder.SetAccessControl(locked);
        }
    }

    public static void TestARuleThatLetsUsersWriteTheFilesInsideIsUnsafe()
    {
        var security = new DirectorySecurity();
        security.AddAccessRule(new FileSystemAccessRule(new SecurityIdentifier(WellKnownSidType.BuiltinUsersSid, null), FileSystemRights.Modify,
            InheritanceFlags.ObjectInherit, PropagationFlags.InheritOnly, AccessControlType.Allow));
        Check.True(FolderSafety.GrantsNonAdmins(security, FolderSafety.TargetRights, isTarget: true), "files inside are writable");
        Check.True(!FolderSafety.GrantsNonAdmins(security, FolderSafety.TargetRights, isTarget: false), "a parent's files don't matter");
    }

    public static void TestSavedValuesReplaceDefaultsButActionsStayUnpressed()
    {
        CheatDefinition[] definitions = [new ToggleCheat("Train", "t", "", "g", true), new SliderCheat("Damage", "d", "", "g", 1, 10, 1, 1, "×")];
        var values = CheatValues.FromDefaults(definitions, definition => definition.Id == "Damage" ? 4 : null);
        Check.True(values.IsOn("Train"), "unsaved toggle keeps its default");
        Check.Equal(4.0, values.Value("Damage"), "saved slider");
    }

    public static void TestAUserWritableFolderIsUnsafeForAnElevatedStart()
    {
        Check.True(FolderSafety.IsWritableByNonAdmins(TempFolder.Create()), "temp folder is user-writable");
        Check.True(!FolderSafety.IsWritableByNonAdmins(Environment.SystemDirectory), "System32 is admin-only");
    }

    public static void TestRotrTicksFasterThanTheDefault()
    {
        ITrainer rotr = new RotrHubTrainer((out string failure) => { failure = "none"; return null; });
        ITrainer dow4 = new Dow4Trainer(() => false);
        Check.Equal(100, rotr.TickMilliseconds, "rotr");
        Check.Equal(250, dow4.TickMilliseconds, "default");
    }

    public static void TestDow4StandsDownWhileTheStandaloneAppRuns()
    {
        var trainer = new Dow4Trainer(standaloneRunning: () => true);
        var status = trainer.Tick(CheatValues.FromDefaults(trainer.Definitions));
        Check.Equal(TrainerState.Waiting, status.State, "state");
        Check.True(status.Detail.Contains("DoW4 Cheats"), status.Detail);
    }
}
