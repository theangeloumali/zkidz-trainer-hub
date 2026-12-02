using System.Runtime.InteropServices;
using System.Windows;
using Hub.Core;

// An elevated process must never pick up a native DLL from its own folder.
[assembly: DefaultDllImportSearchPaths(DllImportSearchPath.System32)]

namespace Hub.App;

static class Program
{
    public const string OpenFlag = "--open";
    const string ProductName = "ZKidz Trainer Hub";
    const uint LoadLibrarySearchSystem32 = 0x800;
    const int ExitOk = 0, ExitUnsafeFolder = 3, ExitAlreadyRunning = 4;

    [DllImport("kernel32.dll", ExactSpelling = true)]
    [return: MarshalAs(UnmanagedType.Bool)]
    static extern bool SetDefaultDllDirectories(uint directoryFlags);

    [STAThread]
    static int Main(string[] args)
    {
        SetDefaultDllDirectories(LoadLibrarySearchSystem32);
        if (Elevation.IsProcessElevated() && FolderSafety.IsWritableByNonAdmins(AppContext.BaseDirectory))
        {
            MessageBox.Show("The hub is running as administrator, so it will not start from a folder that ordinary programs can change.\n\n"
                + "Copy the whole folder to a place only administrators can write to, for example C:\\Program Files\\ZKidz Trainer Hub, and start it from there.", ProductName);
            return ExitUnsafeFolder;
        }

        int open = Array.IndexOf(args, OpenFlag);
        string? openGameId = open >= 0 && open + 1 < args.Length ? args[open + 1] : null;
        using var singleInstance = OpenSingleInstance(out bool isFirstInstance);
        // an elevated restart waits for the instance that launched it to close
        if (!isFirstInstance && !(openGameId is not null && singleInstance is not null && WaitFor(singleInstance)))
        {
            MessageBox.Show("The hub is already running. Find it in the tray.", ProductName);
            return ExitAlreadyRunning;
        }

        var session = HubSession.CreateDefault();
        var app = new Application();
        var window = new MainWindow(session, openGameId);
        session.Start();
        app.Run(window);
        return ExitOk;
    }

    // A normal start can't open the mutex an elevated hub owns: that hub is the one already running.
    static Mutex? OpenSingleInstance(out bool isFirstInstance)
    {
        try { return new Mutex(initiallyOwned: true, @"Local\ZKidzDev.TrainerHub", out isFirstInstance); }
        catch (UnauthorizedAccessException) { isFirstInstance = false; return null; }
    }

    static bool WaitFor(Mutex mutex)
    {
        try { return mutex.WaitOne(TimeSpan.FromSeconds(30)); }
        catch (AbandonedMutexException) { return true; }
    }
}
