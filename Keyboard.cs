using System.ComponentModel;
using System.Runtime.InteropServices;

internal static partial class Keyboard
{
    private const ushort RightAlt = 0xA5; // VK_RMENU
    private const uint ExtendedKey = 0x01, KeyUp = 0x02;
    private static readonly ushort[] Modifiers = [0x11, 0x10, 0x12, 0x5B, 0x5C];

    // Win64 INPUT contains an aligned union sized for MOUSEINPUT.
    [StructLayout(LayoutKind.Explicit, Size = 40)]
    private struct Input
    {
        [FieldOffset(0)] public uint Type;
        [FieldOffset(8)] public ushort VirtualKey;
        [FieldOffset(10)] public ushort ScanCode;
        [FieldOffset(12)] public uint Flags;
    }

    [DllImport("user32.dll", SetLastError = true)]
    private static extern uint SendInput(uint count, ref Input input, int size);

    [DllImport("user32.dll")]
    private static extern short GetAsyncKeyState(int key);

    [DllImport("user32.dll")]
    internal static extern nint GetForegroundWindow();

    [DllImport("user32.dll")]
    private static extern uint MapVirtualKeyW(uint code, uint mapType);

    internal static ushort[] ParseKeys(string[] names)
    {
        if (names == null || names.Length is < 1 or > 4)
            throw new ArgumentException("请设置 1 至 4 个录音按键。");
        ushort[] keys = names.Select<string, ushort>(name => name switch
        {
            "RALT" => RightAlt, "ALT" => 0x12, "CTRL" => 0x11, "SHIFT" => 0x10,
            "LWIN" => 0x5B, "RWIN" => 0x5C, "SPACE" => 0x20,
            [>= 'A' and <= 'Z'] => name[0],
            _ => throw new ArgumentException("按键支持 RALT、ALT、CTRL、SHIFT、LWIN、RWIN、SPACE 和 A–Z。")
        }).ToArray();
        if (keys.Distinct().Count() != keys.Length) throw new ArgumentException("录音按键不能重复。");
        return keys;
    }

    private static bool Send(ushort key, bool up)
    {
        var input = new Input
        {
            Type = 1, VirtualKey = key, ScanCode = (ushort)MapVirtualKeyW(key, 0),
            Flags = (key is RightAlt or 0x5B or 0x5C ? ExtendedKey : 0u) | (up ? KeyUp : 0u)
        };
        return SendInput(1, ref input, Marshal.SizeOf<Input>()) == 1;
    }

    internal static void CheckTarget(nint target)
    {
        if (target == 0 || GetForegroundWindow() != target)
            throw new InvalidOperationException("前台窗口发生变化，已中止。");
    }

    internal static async Task HoldAsync(nint target, Func<Task> action, string[]? names = null)
    {
        var keys = ParseKeys(names ?? ["RALT"]);
        if (Modifiers.Concat(keys).Any(key => GetAsyncKeyState(key) < 0))
            throw new InvalidOperationException("请先松开录音键和所有修饰键。");

        int held = 0;
        try
        {
            for (; held < keys.Length; held++)
            {
                CheckTarget(target);
                if (!Send(keys[held], false))
                    throw new Win32Exception(Marshal.GetLastWin32Error(), "SendInput 按键失败。");
            }
            await action();
        }
        finally
        {
            bool failed = false;
            while (held > 0)
            {
                var key = keys[--held];
                if (Send(key, true)) continue;
                Thread.Sleep(15);
                if (!Send(key, true)) failed = true;
            }
            if (failed) throw new InvalidOperationException("按键释放失败，请手动按下并松开录音键。");
        }
    }
}
