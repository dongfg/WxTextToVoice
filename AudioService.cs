using NAudio.CoreAudioApi;
using NAudio.Wave;

internal record OutputDevice(string Id, string Name);

internal static class AudioService
{
    internal static List<OutputDevice> ListDevices()
    {
        using var api = new MMDeviceEnumerator();
        var list = new List<OutputDevice>();
        foreach (var device in api.EnumerateAudioEndPoints(DataFlow.Render, DeviceState.Active))
        {
            using (device) list.Add(new(device.ID, device.FriendlyName));
        }
        return list;
    }

    // Runs on a worker thread so WASAPI and key release never depend on the WPF dispatcher.
    internal static async Task RunAsync(Speech speech, string id, RecordingOptions? recording, Func<Task<nint>> restore,
        IProgress<double> progress, Action<string> status, CancellationToken token)
    {
        if (recording != null && speech.Duration.TotalSeconds > recording.MaxDurationSeconds)
            throw new InvalidOperationException($"语音超过 {recording.MaxDurationSeconds} 秒，请缩短文字。");
        using var gate = new EventWaitHandle(false, EventResetMode.ManualReset,
            @"Local\TextToMic.AudioTest", out bool first);
        if (!first) throw new InvalidOperationException("另一个播放或发送任务正在运行。");
        if (!ListDevices().Any(d => d.Id == id))
            throw new InvalidOperationException("请在设置中选择在线的播放设备。");

        using var api = new MMDeviceEnumerator();
        using var device = api.GetDevice(id);
        using var wave = new RawSourceWaveStream(new MemoryStream(speech.Pcm, false), speech.Format);
        using var player = new WasapiOut(device, AudioClientShareMode.Shared, true, 80);
        player.Init(wave);
        var done = new TaskCompletionSource(TaskCreationOptions.RunContinuationsAsynchronously);
        player.PlaybackStopped += (_, e) =>
        {
            if (e.Exception != null) done.TrySetException(e.Exception);
            else done.TrySetResult();
        };

        async Task Play(nint target)
        {
            token.ThrowIfCancellationRequested();
            if (target != 0) Keyboard.CheckTarget(target);
            try
            {
                player.Play();
                var completion = done.Task.WaitAsync(speech.Duration + TimeSpan.FromSeconds(5), token);
                while (!completion.IsCompleted)
                {
                    if (target != 0) Keyboard.CheckTarget(target);
                    progress.Report((double)wave.Position / wave.Length);
                    await Task.WhenAny(completion, Task.Delay(75));
                }
                await completion;
                if (wave.Position < wave.Length) throw new IOException("播放提前停止。");
                progress.Report(1);
            }
            finally { player.Stop(); }
        }

        if (recording == null)
        {
            status("正在试听…");
            await Play(0);
            return;
        }

        var target = await restore();
        async Task DelayWhileFocused(int milliseconds)
        {
            for (int left = milliseconds; left > 0; left -= 50)
            {
                Keyboard.CheckTarget(target);
                await Task.Delay(Math.Min(left, 50), token);
            }
            Keyboard.CheckTarget(target);
        }
        if (device.State != DeviceState.Active) throw new IOException("录音设备已离线。");
        token.ThrowIfCancellationRequested();
        bool started = false;
        try
        {
            await Keyboard.HoldAsync(target, async () =>
            {
                started = true;
                status("录音中，请保持目标聊天在前台…");
                await DelayWhileFocused(recording.StartDelayMs);
                await Play(target);
                await DelayWhileFocused(recording.EndDelayMs);
                Keyboard.CheckTarget(target);
            }, recording.Hotkey);
        }
        catch (Exception ex) when (started)
        {
            var reason = ex is OperationCanceledException ? "录音被取消。" : ex.Message;
            throw new IOException(reason + " 可能已发送不完整语音，请检查聊天。", ex);
        }
    }
}

