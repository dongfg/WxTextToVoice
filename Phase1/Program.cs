using NAudio.CoreAudioApi;
using NAudio.Wave;

Console.OutputEncoding = System.Text.Encoding.UTF8;
using var cancel = new CancellationTokenSource();
Console.CancelKeyPress += (_, e) => { e.Cancel = true; cancel.Cancel(); };
bool recordingStarted = false;
try
{
    using var endpoints = new MMDeviceEnumerator();
    var devices = new List<(string Id, string Name)>();
    foreach (var endpoint in endpoints.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
    {
        using (endpoint)
            devices.Add((endpoint.ID, endpoint.FriendlyName));
    }
    if (args is [] or ["list"])
    {
        Console.WriteLine("可用播放设备");
        for (int i = 0; i < devices.Count; i++)
            Console.WriteLine($"{i + 1}. {devices[i].Name}  {devices[i].Id}");
        Console.WriteLine("用法：TextToMic list | play <编号或ID> [WAV] | record <编号或ID> [WAV] [启动毫秒] [结束毫秒]");
        return 0;
    }

    bool record = args[0] == "record";
    if ((!record && args[0] != "play") || args.Length < 2 || args.Length > (record ? 5 : 3))
        throw new ArgumentException("参数错误，请运行 TextToMic list 查看用法。");

    var index = int.TryParse(args[1], out var number) ? number - 1 :
        devices.FindIndex(d => d.Id.Equals(args[1], StringComparison.OrdinalIgnoreCase));
    if (index < 0 || index >= devices.Count)
        throw new ArgumentException("找不到指定的播放设备，请重新运行 list。");
    var selected = devices[index];
    int Delay(int i) => args.Length <= i ? 300 :
        int.TryParse(args[i], out var ms) && ms is >= 0 and <= 5000 ? ms :
        throw new ArgumentException("延迟范围为 0 到 5000 毫秒。");
    int start = Delay(3), end = Delay(4);
    var path = args.Length >= 3 ? args[2] : Path.Combine(AppContext.BaseDirectory, "sample.wav");
    using var wav = new WaveFileReader(path);
    if (wav.Length == 0 || wav.WaveFormat.Encoding != WaveFormatEncoding.Pcm ||
        wav.WaveFormat.BitsPerSample != 16 || wav.WaveFormat.Channels is not (1 or 2))
        throw new ArgumentException("请使用非空的 16 位 PCM 单声道或双声道 WAV。");
    Console.WriteLine($"{selected.Name} | {Path.GetFileName(path)} | {wav.TotalTime.TotalSeconds:F3} 秒");
    if (record && wav.TotalTime > TimeSpan.FromSeconds(55))
        throw new ArgumentException("录音测试限制为 55 秒。");

    var token = cancel.Token;
    nint target = 0;
    using var instance = new EventWaitHandle(false, EventResetMode.ManualReset,
        @"Local\TextToMic.AudioTest", out bool first);
    if (!first) throw new InvalidOperationException("已有音频测试在运行。");
    if (record)
    {
        Console.WriteLine($"将按住 右 Alt，启动/结束延迟 {start}/{end} ms。松键可能立即发送语音！");
        if (Console.IsInputRedirected)
            throw new InvalidOperationException("录音测试需要交互式终端，请直接在 PowerShell 中运行。");
        Console.Write("输入 yes 确认（不区分大小写），其他输入取消：");
        if (!string.Equals(Console.ReadLine()?.Trim(), "yes", StringComparison.OrdinalIgnoreCase))
        {
            Console.WriteLine("未确认，已取消录音。");
            return 1;
        }
        var original = Keyboard.GetForegroundWindow();
        Console.WriteLine("正在等待 F8。请在 60 秒内切到测试聊天，按一下 F8 并保持窗口在前台。");
        try
        {
            target = await Keyboard.WaitForTargetAsync(original, token);
        }
        catch (OperationCanceledException) when (!token.IsCancellationRequested)
        {
            throw new TimeoutException("等待 F8 超时，未开始录音。");
        }
    }

    using var device = endpoints.GetDevice(selected.Id);
    if (device.State != DeviceState.Active) throw new InvalidOperationException("设备已离线。");
    using var player = new WasapiOut(device, AudioClientShareMode.Shared, true, 80);
    player.Init(wav);
    var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
    player.PlaybackStopped += (_, e) =>
    {
        if (e.Exception != null) done.TrySetException(e.Exception);
        else done.TrySetResult();
    };

    async Task Play()
    {
        token.ThrowIfCancellationRequested();
        player.Play();
        try
        {
            var timeout = wav.TotalTime + TimeSpan.FromSeconds(5);
            var completion = done.Task.WaitAsync(timeout, token);
            while (!completion.IsCompleted)
            {
                if (record) Keyboard.CheckTarget(target);
                Console.Write($"\r播放 {wav.CurrentTime.TotalSeconds:F1} / {wav.TotalTime.TotalSeconds:F1} 秒");
                await Task.WhenAny(completion, Task.Delay(100));
            }
            await completion;
            if (wav.Position < wav.Length) throw new IOException("播放提前停止。");
            Console.WriteLine();
        }
        finally
        {
            player.Stop();
        }
    }

    if (record)
    {
        token.ThrowIfCancellationRequested();
        Keyboard.CheckTarget(target);
        await Keyboard.HoldAsync(async () =>
        {
            recordingStarted = true;
            await Task.Delay(start, token);
            Keyboard.CheckTarget(target);
            await Play();
            await Task.Delay(end, token);
            Keyboard.CheckTarget(target);
        });
        Console.WriteLine("快捷键已释放。请在目标窗口核实语音气泡、内容和送达情况。");
    }
    else
    {
        await Play();
        Console.WriteLine("播放结束。");
    }
    return 0;
}
catch (Exception ex)
{
    Console.Error.WriteLine(ex is OperationCanceledException ? "操作已取消。" : ex.Message);
    if (recordingStarted) Console.Error.WriteLine("可能已经发送了不完整的语音，请检查目标窗口。");
    return 1;
}
