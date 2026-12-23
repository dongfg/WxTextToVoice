using System.Runtime.InteropServices;
using System.Windows.Interop;

internal readonly record struct ConfirmShortcut(uint Modifiers, uint Key)
{
    [DllImport("user32.dll", SetLastError = true)]
    private static extern bool RegisterHotKey(nint hwnd, int id, uint modifiers, uint key);
    [DllImport("user32.dll")]
    private static extern bool UnregisterHotKey(nint hwnd, int id);

    internal static ConfirmShortcut Parse(string text)
    {
        var keys = (text ?? "").ToUpperInvariant().Split('+', StringSplitOptions.TrimEntries);
        uint mods = 0;
        foreach (var name in keys[..^1])
        {
            uint flag = name switch
            {
                "ALT" => 1, "CTRL" => 2, "SHIFT" => 4, "WIN" => 8,
                _ => throw new ArgumentException("确认键的修饰键支持 CTRL、SHIFT、ALT、WIN。")
            };
            if ((mods & flag) != 0) throw new ArgumentException("确认键不能重复。");
            mods |= flag;
        }
        string key = keys[^1];
        if (key.StartsWith('F') && int.TryParse(key[1..], out int n) && n is >= 1 and <= 11)
            return new(mods, (uint)(0x70 + n - 1));
        if (mods != 0 && key is [>= 'A' and <= 'Z' or >= '0' and <= '9'])
            return new(mods, key[0]);
        throw new ArgumentException("确认键可用 F1–F11，或组合键，例如 CTRL + SHIFT + V。");
    }

    // Run on the WPF dispatcher. Register only during the confirmation prompt.
    internal async Task WaitAsync(string label, Action<string> status, CancellationToken token)
    {
        const int id = 0x544D, wmHotkey = 0x312;
        token.ThrowIfCancellationRequested();
        if (!RegisterHotKey(0, id, Modifiers | 0x4000, Key))
            throw new InvalidOperationException($"确认键 {label} 被占用或无法注册，请在设置中更换。");

        var pressed = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        void OnMessage(ref MSG message, ref bool handled)
        {
            if (message.message != wmHotkey || message.wParam != id || message.hwnd != 0) return;
            handled = true;
            pressed.TrySetResult();
        }
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(60));
        ComponentDispatcher.ThreadPreprocessMessage += OnMessage;
        try
        {
            status($"请在 60 秒内点击微信聊天输入框，按 {label} 发送。");
            await pressed.Task.WaitAsync(deadline.Token);
            status($"请松开 {label}，保持微信输入框激活。");
            await Keyboard.WaitForReleaseAsync((int)Key, deadline.Token);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException($"等待 {label} 超时，未开始录音。");
        }
        finally
        {
            ComponentDispatcher.ThreadPreprocessMessage -= OnMessage;
            UnregisterHotKey(0, id);
        }
    }
}
