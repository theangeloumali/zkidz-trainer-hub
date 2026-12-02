using System.IO;
using Forms = System.Windows.Forms;

namespace Hub.App;

/// <summary>The window hides here while the trainers keep running.</summary>
sealed class TrayIcon : IDisposable
{
    readonly Forms.NotifyIcon icon;
    bool hintShown;

    public TrayIcon(Stream iconStream, Action show, Action exit)
    {
        var menu = new Forms.ContextMenuStrip();
        menu.Items.Add("Show ZKidz Trainer Hub", null, (_, _) => show());
        menu.Items.Add("Exit (puts every game back to normal)", null, (_, _) => exit());
        icon = new Forms.NotifyIcon { Icon = new System.Drawing.Icon(iconStream), Text = "ZKidz Trainer Hub — running", ContextMenuStrip = menu, Visible = false };
        icon.MouseClick += (_, click) => { if (click.Button == Forms.MouseButtons.Left) show(); };
    }

    public void Show()
    {
        icon.Visible = true;
        if (hintShown) return;
        hintShown = true;
        icon.ShowBalloonTip(3000, "ZKidz Trainer Hub is still running", "Click the tray icon to bring the window back.", Forms.ToolTipIcon.None);
    }

    public void Hide() => icon.Visible = false;

    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
    }
}
