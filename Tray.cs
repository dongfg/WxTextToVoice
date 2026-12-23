using System.Drawing;
using Forms = System.Windows.Forms;

namespace TextToMic;

internal sealed class Tray : IDisposable
{
    private readonly Forms.ContextMenuStrip menu = new();
    private readonly Forms.NotifyIcon icon = new();
    private readonly Icon logo;

    internal Tray(Action open, Action settings, Action exit)
    {
        using var stream = System.Windows.Application.GetResourceStream(
            new Uri("TextToMic.ico", UriKind.Relative)).Stream;
        logo = new Icon(stream, Forms.SystemInformation.SmallIconSize);
        menu.Items.Add("打开窗口", null, (_, _) => open());
        menu.Items.Add("设置", null, (_, _) => settings());
        menu.Items.Add("退出", null, (_, _) => exit());
        icon.ContextMenuStrip = menu;
        icon.Icon = logo;
        icon.Text = "TextToMic";
        icon.MouseClick += (_, e) => { if (e.Button == Forms.MouseButtons.Left) open(); };
        icon.Visible = true;
    }

    internal void Update(string message) => icon.Text = "TextToMic · " + message;
    public void Dispose()
    {
        icon.Visible = false;
        icon.Dispose();
        menu.Dispose();
        logo.Dispose();
    }
}
