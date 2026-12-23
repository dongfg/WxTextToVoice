using System.Runtime.InteropServices;

internal static partial class Keyboard
{
    [DllImport("user32.dll")]
    internal static extern nint GetForegroundWindow();

    internal static void CheckTarget(nint target)
    {
        if (target == 0 || GetForegroundWindow() != target)
            throw new InvalidOperationException("前台窗口发生变化，已中止。");
    }

    internal static async Task<nint> WaitForTargetAsync(nint original, CancellationToken token)
    {
        const int f8 = 0x77;
        using var deadline = CancellationTokenSource.CreateLinkedTokenSource(token);
        deadline.CancelAfter(TimeSpan.FromSeconds(60));
        while (GetAsyncKeyState(f8) < 0) await Task.Delay(20, deadline.Token);
        while (GetAsyncKeyState(f8) >= 0) await Task.Delay(20, deadline.Token);
        var target = GetForegroundWindow();
        if (target == 0 || target == original)
            throw new InvalidOperationException("请先切换到测试窗口。");
        while (GetAsyncKeyState(f8) < 0) await Task.Delay(20, deadline.Token);
        await Task.Delay(200, deadline.Token);
        CheckTarget(target);
        return target;
    }
}
