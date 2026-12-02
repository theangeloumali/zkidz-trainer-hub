using Hub.Core;

namespace Hub.Tests;

public static class SteamLibraryTests
{
    const string LibraryFolders = """
        "libraryfolders"
        {
            "0"
            {
                "path"		"C:\\Program Files (x86)\\Steam"
                "apps" { "228980" "1" }
            }
            "1"
            {
                "path"		"D:\\SteamLibrary"
                "apps" { "2272360" "1" }
            }
        }
        """;

    public static void TestParsesEveryLibraryAndUnescapesBackslashes()
    {
        var libraries = SteamLibrary.ParseLibraryFolders(LibraryFolders);
        Check.Equal(2, libraries.Count, "library count");
        Check.Equal(@"C:\Program Files (x86)\Steam", libraries[0], "first library");
        Check.Equal(@"D:\SteamLibrary", libraries[1], "second library");
    }

    public static void TestFindsInstallFolderFromAppManifestInAnyLibrary()
    {
        string root = TempFolder.Create();
        string steam = Path.Combine(root, "Steam"), second = Path.Combine(root, "Lib2");
        Directory.CreateDirectory(Path.Combine(steam, "steamapps"));
        Directory.CreateDirectory(Path.Combine(second, "steamapps", "common", "Dawn of War IV"));
        File.WriteAllText(Path.Combine(steam, "steamapps", "libraryfolders.vdf"),
            $"\"libraryfolders\" {{ \"0\" {{ \"path\" \"{steam.Replace(@"\", @"\\")}\" }} \"1\" {{ \"path\" \"{second.Replace(@"\", @"\\")}\" }} }}");
        File.WriteAllText(Path.Combine(second, "steamapps", "appmanifest_2272360.acf"),
            "\"AppState\" { \"appid\" \"2272360\" \"installdir\" \"Dawn of War IV\" }");

        var library = new SteamLibrary(steam);
        Check.Equal(Path.Combine(second, "steamapps", "common", "Dawn of War IV"), library.FindInstallFolder(2272360), "install folder");
        Check.Equal<string?>(null, library.FindInstallFolder(1677280), "missing game");
    }

    public static void TestWithoutLibraryFoldersFileOnlySteamItselfIsSearched()
    {
        string steam = TempFolder.Create();
        Check.Equal(1, new SteamLibrary(steam).Libraries.Count, "fallback library count");
    }
}

static class TempFolder
{
    public static string Create()
    {
        string path = Path.Combine(Path.GetTempPath(), "hub-tests", Guid.NewGuid().ToString("N"));
        Directory.CreateDirectory(path);
        return path;
    }
}
