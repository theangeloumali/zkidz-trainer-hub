using System.Globalization;
using System.Text.RegularExpressions;
using Microsoft.Win32;

namespace Hub.Core;

/// <summary>Finds installed Steam games through libraryfolders.vdf and each library's appmanifest.</summary>
public sealed partial class SteamLibrary
{
    public SteamLibrary(string steamFolder)
    {
        SteamFolder = steamFolder;
        string vdf = Path.Combine(steamFolder, "steamapps", "libraryfolders.vdf");
        Libraries = File.Exists(vdf) ? ParseLibraryFolders(File.ReadAllText(vdf)) : [steamFolder];
    }

    public string SteamFolder { get; }
    public IReadOnlyList<string> Libraries { get; }

    /// <summary>The Steam install from the registry, or null when Steam isn't installed.</summary>
    public static SteamLibrary? Detect() =>
        Registry.GetValue(@"HKEY_CURRENT_USER\Software\Valve\Steam", "SteamPath", null) is string steam ? new SteamLibrary(steam) : null;

    public static IReadOnlyList<string> ParseLibraryFolders(string vdfText) =>
        PathEntry().Matches(vdfText).Select(match => match.Groups[1].Value.Replace(@"\\", @"\")).ToList();

    public string? FindInstallFolder(int appId)
    {
        foreach (string library in Libraries)
        {
            string manifest = Path.Combine(library, "steamapps", $"appmanifest_{appId}.acf");
            if (!File.Exists(manifest)) continue;
            var installDir = InstallDirEntry().Match(File.ReadAllText(manifest));
            if (installDir.Success) return Path.Combine(library, "steamapps", "common", installDir.Groups[1].Value);
        }
        return null;
    }

    /// <summary>Steam's cached artwork for a game; newer clients keep it in a hashed subfolder.</summary>
    public string? FindLibraryArt(int appId, string fileName)
    {
        string folder = Path.Combine(SteamFolder, "appcache", "librarycache", appId.ToString(CultureInfo.InvariantCulture));
        if (!Directory.Exists(folder)) return null;
        string flat = Path.Combine(folder, fileName);
        return File.Exists(flat) ? flat : Directory.EnumerateFiles(folder, fileName, SearchOption.AllDirectories).FirstOrDefault();
    }

    [GeneratedRegex("\"path\"\\s+\"([^\"]+)\"")]
    private static partial Regex PathEntry();

    [GeneratedRegex("\"installdir\"\\s+\"([^\"]+)\"")]
    private static partial Regex InstallDirEntry();
}
