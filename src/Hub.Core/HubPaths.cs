namespace Hub.Core;

public static class HubPaths
{
    /// <summary>The hub's per-user folder: settings and installed-mod state.</summary>
    public static string AppData => Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData), "ZKidz Trainer Hub");
}
