using System.Drawing;
using System.Runtime.InteropServices;
using Forms = System.Windows.Forms;

namespace TextToMic;

internal sealed class Tray : IDisposable
{
    [DllImport("user32.dll")]
    private static extern bool DestroyIcon(nint handle);
    private readonly Forms.ContextMenuStrip menu = new();
    private readonly Forms.NotifyIcon icon = new();
    private readonly Icon logo;

    internal Tray(Action open, Action settings, Action exit)
    {
        using var bitmap = new Bitmap(32, 32);
        using var graphics = Graphics.FromImage(bitmap);
        graphics.Clear(Color.FromArgb(17, 104, 93));
        using var pen = new Pen(Color.White, 3);
        int[] heights = [4, 14, 24, 16, 6];
        for (int i = 0; i < heights.Length; i++)
            graphics.DrawLine(pen, 6 + i * 5, 16 - heights[i] / 2, 6 + i * 5, 16 + heights[i] / 2);
        var handle = bitmap.GetHicon();
        try { logo = (Icon)Icon.FromHandle(handle).Clone(); }
        finally { DestroyIcon(handle); }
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
