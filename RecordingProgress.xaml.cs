using System.Runtime.InteropServices;
using System.Windows;
using System.Windows.Interop;

namespace TextToMic;

public partial class RecordingProgress : Window
{
    [DllImport("user32.dll")]
    private static extern int GetWindowLongW(nint hwnd, int index);
    [DllImport("user32.dll")]
    private static extern int SetWindowLongW(nint hwnd, int index, int value);

    public RecordingProgress()
    {
        InitializeComponent();
        Left = SystemParameters.WorkArea.Right - Width - 24;
        Top = SystemParameters.WorkArea.Bottom - Height - 24;
    }

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        const int extendedStyle = -20, noActivate = 0x08000000, transparent = 0x20, toolWindow = 0x80;
        var hwnd = new WindowInteropHelper(this).Handle;
        SetWindowLongW(hwnd, extendedStyle, GetWindowLongW(hwnd, extendedStyle) | noActivate | transparent | toolWindow);
    }

    internal void Update(double value)
    {
        Bar.Value = value;
        Percent.Text = $"{value:P0}";
    }
}
