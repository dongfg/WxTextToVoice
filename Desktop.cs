using System.Runtime.InteropServices;
using System.Windows.Interop;

namespace TextToMic;

internal readonly record struct Shortcut(uint Modifiers, uint Key)
{
    internal static Shortcut Parse(string[] keys)
    {
        if (keys == null || keys.Length < 2 || keys[^1] is not [>= 'A' and <= 'Z' or >= '0' and <= '9'])
            throw new ArgumentException("唤起键需要修饰键和一个字母或数字，例如 CTRL + SHIFT + V。");
        uint mask = 0;
        foreach (string key in keys[..^1])
        {
            uint flag = key switch
            {
                "ALT" => 1, "CTRL" => 2, "SHIFT" => 4, "WIN" => 8,
                _ => throw new ArgumentException("唤起修饰键支持 CTRL、SHIFT、ALT、WIN。")
            };
            if ((mask & flag) != 0) throw new ArgumentException("唤起修饰键重复。");
            mask |= flag;
        }
        return new(mask, keys[^1][0]);
    }
}

internal sealed class HotkeyService : IDisposable
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(nint hwnd, int id);

    private readonly HwndSource source;
    private readonly Action wake;
    private int active;
    internal Shortcut? Current { get; private set; }

    internal HotkeyService(nint window, Action wake)
    {
        this.wake = wake;
        source = HwndSource.FromHwnd(window)!;
        source.AddHook(WindowMessage); // Only dispatch WM_HOTKEY on our own WPF window.
    }

    private nint WindowMessage(nint hwnd, int msg, nint wParam, nint lParam, ref bool handled)
    {
        if (msg == 0x312 && active != 0 && wParam == active)
        {
            handled = true;
            wake();
        }
        return 0;
    }

    // Keep the old registration until the replacement and disk write both succeed.
    internal void Register(Shortcut next, Action? save = null)
    {
        if (Current == next) { save?.Invoke(); return; }
        int id = active == 1 ? 2 : 1;
        if (!RegisterHotKey(source.Handle, id, next.Modifiers | 0x4000, next.Key))
            throw new InvalidOperationException($"唤起快捷键注册失败（{Marshal.GetLastWin32Error()}），可能已被占用，请更换。");
        try { save?.Invoke(); }
        catch { UnregisterHotKey(source.Handle, id); throw; }
        if (active != 0) UnregisterHotKey(source.Handle, active);
        active = id;
        Current = next;
    }

    public void Dispose()
    {
        if (active != 0) UnregisterHotKey(source.Handle, active);
        active = 0;
        source.RemoveHook(WindowMessage);
    }
}

internal sealed record ForegroundTarget(nint Handle, uint ProcessId, uint ThreadId)
{
    [DllImport("user32.dll")]
    private static extern uint GetWindowThreadProcessId(nint hwnd, out uint processId);
    [DllImport("user32.dll")]
    private static extern bool IsWindowVisible(nint hwnd);
    [DllImport("user32.dll")]
    private static extern bool IsIconic(nint hwnd);
    [DllImport("user32.dll")]
    private static extern bool SetForegroundWindow(nint hwnd);

    internal static ForegroundTarget? Capture()
    {
        var handle = Keyboard.GetForegroundWindow();
        var thread = GetWindowThreadProcessId(handle, out var pid);
        if (handle == 0 || thread == 0 || pid == Environment.ProcessId || !IsWindowVisible(handle) || IsIconic(handle))
            return null;
        return new(handle, pid, thread);
    }

    private void Validate()
    {
        if (GetWindowThreadProcessId(Handle, out var pid) != ThreadId || pid != ProcessId ||
            !IsWindowVisible(Handle) || IsIconic(Handle))
            throw new InvalidOperationException("原窗口已关闭、隐藏或最小化，请重新唤起。");
    }

    internal async Task<nint> RestoreAsync(Action hide, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        Validate();
        hide();
        if (Keyboard.GetForegroundWindow() != Handle) SetForegroundWindow(Handle);
        for (int i = 0; i < 15 && Keyboard.GetForegroundWindow() != Handle; i++)
            await Task.Delay(25, token);
        Keyboard.CheckTarget(Handle);
        await Task.Delay(120, token);
        Validate();
        Keyboard.CheckTarget(Handle);
        return Handle;
    }
}
