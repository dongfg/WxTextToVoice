using System.ComponentModel;
using System.Windows;
using System.Windows.Input;
using System.Windows.Interop;

namespace TextToMic;

public partial class MainWindow : Window
{
    private readonly ITtsProvider[] providers = [new EdgeTtsProvider(), new MeloTtsProvider(), new WindowsTtsProvider()];
    private AppSettings settings = new();
    private Speech? speech;
    private CancellationTokenSource? operation;
    private bool ready, closing, dialogOpen;
    private HotkeyService hotkeys = null!;
    private Tray? tray;
    private ForegroundTarget? target;
    private string WakeLabel => string.Join(" + ", settings.Application.Hotkey);

    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        hotkeys = new HotkeyService(new WindowInteropHelper(this).Handle, Wake);
        try { hotkeys.Register(Shortcut.Parse(settings.Application.Hotkey)); }
        catch (Exception ex) { Status.Text = ex.Message; }
        tray = new Tray(() => OpenFromTray(false), () => OpenFromTray(true), Close);
        RefreshHint();
    }

    private void RefreshHint()
    {
        Hint.Text = hotkeys.Current == null ? "唤起键未注册，请在设置中更换快捷键" :
            target == null ? $"在目标聊天按 {WakeLabel} 唤起　·　Esc 隐藏" :
            "已记录目标窗口　·　Ctrl + Enter 生成并发送";
    }

    private void OpenEditor()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Editor.Focus();
        RefreshHint();
    }

    private void Wake()
    {
        if (operation != null || dialogOpen || closing) return;
        if (Keyboard.GetForegroundWindow() != new WindowInteropHelper(this).Handle)
            target = ForegroundTarget.Capture();
        OpenEditor();
        if (!IsActive || Keyboard.GetForegroundWindow() != new WindowInteropHelper(this).Handle)
            target = null;
        RefreshHint();
        Status.Text = target == null ? "无法确定目标窗口，请从聊天中重新唤起。" :
            speech == null ? "输入文字后点击发送语音，或按 Ctrl + Enter。" : "语音已就绪，可直接发送。";
    }

    private void OpenFromTray(bool configure)
    {
        if (dialogOpen || closing || operation != null && !IsVisible) return;
        target = null;
        OpenEditor();
        if (configure && operation == null) SettingsClick(this, new RoutedEventArgs());
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (WindowState == WindowState.Minimized && tray != null) Hide();
    }

    protected override void OnDeactivated(EventArgs e)
    {
        base.OnDeactivated(e);
        if (target != null)
        {
            target = null;
            RefreshHint();
        }
    }

    protected override void OnClosed(EventArgs e)
    {
        hotkeys?.Dispose();
        tray?.Dispose();
        foreach (var disposable in providers.OfType<IDisposable>()) disposable.Dispose();
        base.OnClosed(e);
    }

    public MainWindow()
    {
        InitializeComponent();
        Provider.ItemsSource = providers;
        try
        {
            settings = AppSettings.Load();
            Status.Text = settings.Audio.OutputDeviceId == "" ? "请先在设置中选择发送和试听设备。" : "输入文字后生成语音。";
        }
        catch (Exception ex) { Status.Text = "读取配置失败，请重新设置。" + ex.Message; }
        ApplyVoice();
        ready = true;
        RefreshControls();
        Loaded += (_, _) => Editor.Focus();
    }

    private void ApplyVoice()
    {
        Provider.SelectedValue = settings.Tts.Provider;
        Voices.SelectedValue = settings.Tts.Voice;
        if (Voices.SelectedItem == null) Status.Text = "默认服务或音色不可用，请重新选择。";
        Rate.Value = settings.Tts.Rate;
    }

    private void ProviderChanged(object sender, RoutedEventArgs e)
    {
        var selected = Provider.SelectedItem as ITtsProvider;
        Voices.ItemsSource = selected?.Voices;
        if (selected?.Id == settings.Tts.Provider) Voices.SelectedValue = settings.Tts.Voice;
        if (Voices.SelectedIndex < 0 && Voices.Items.Count > 0) Voices.SelectedIndex = 0;
        Placeholder.Text = selected?.Description ?? "请选择语音服务。";
        InvalidateAudio(sender, e);
        if (ready) Status.Text = Placeholder.Text;
    }

    private void InvalidateAudio(object sender, RoutedEventArgs e)
    {
        if (!ready) return;
        speech = null;
        Progress.Value = 0;
        Status.Text = "等待生成语音。";
        RefreshControls();
    }

    private void RefreshControls()
    {
        bool idle = operation == null;
        Editor.IsReadOnly = !idle;
        Provider.IsEnabled = Options.IsEnabled = SettingsButton.IsEnabled = idle;
        Placeholder.Visibility = Editor.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Duration.Text = speech == null ? "— 秒" : $"{speech.Duration.TotalSeconds:F2} 秒";
        Generate.IsEnabled = idle && Voices.SelectedItem != null && !string.IsNullOrWhiteSpace(Editor.Text);
        Preview.IsEnabled = idle && speech != null;
        Send.IsEnabled = Generate.IsEnabled;
        Send.ToolTip = speech == null ? "生成后直接发送" : "发送已生成的语音";
        Generate.Visibility = Preview.Visibility = Send.Visibility = idle ? Visibility.Visible : Visibility.Collapsed;
        Cancel.Visibility = idle ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SettingsClick(object sender, RoutedEventArgs e)
    {
        try
        {
            dialogOpen = true;
            var dialog = new SettingsWindow(settings, providers, hotkeys) { Owner = this };
            if (dialog.ShowDialog() != true) return;
            var previous = settings.Tts;
            settings = dialog.Result;
            if (previous != settings.Tts) ApplyVoice();
            Status.Text = "设置已保存。";
        }
        catch (Exception ex) { Status.Text = ex.Message; }
        finally { dialogOpen = false; RefreshHint(); }
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && System.Windows.Input.Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            if (!e.IsRepeat && Generate.IsEnabled) _ = ExecuteAsync(true, true);
        }
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (operation == null) Hide();
            else operation.Cancel();
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (operation == null) return;
        e.Cancel = true;
        closing = true;
        operation.Cancel();
    }

    private void CancelClick(object sender, RoutedEventArgs e) => operation?.Cancel();
    private async void GenerateClick(object sender, RoutedEventArgs e) => await ExecuteAsync(true, false);
    private async void PreviewClick(object sender, RoutedEventArgs e) => await ExecuteAsync(false, false);
    private async void SendClick(object sender, RoutedEventArgs e) => await ExecuteAsync(speech == null, true);

    private async Task ExecuteAsync(bool generate, bool send)
    {
        if (operation != null) return;
        RecordingProgress? indicator = null;
        var destination = target;
        if (send && destination == null)
        {
            Status.Text = hotkeys.Current == null ? "请先在设置中注册唤起键。" : $"请切到目标聊天，按 {WakeLabel} 唤起后发送。";
            return;
        }
        using var current = new CancellationTokenSource();
        operation = current;
        var token = current.Token;
        Progress.Value = 0;
        try
        {
            if (generate)
            {
                speech = null;
                RefreshControls();
                Status.Text = "正在生成语音…";
                Progress.IsIndeterminate = true;
                var text = Editor.Text.Trim();
                var provider = (ITtsProvider)Provider.SelectedItem;
                var voice = (string)Voices.SelectedValue;
                double rate = Rate.Value;
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                if (provider.Id == "edge") timeout.CancelAfter(TimeSpan.FromSeconds(60));
                try
                {
                    speech = await Task.Run(() => provider.GenerateAsync(text, voice, rate, timeout.Token), timeout.Token);
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    throw new TimeoutException("合成超时，请检查网络后重试。");
                }
                token.ThrowIfCancellationRequested();
                Progress.IsIndeterminate = false;
                Status.Text = speech.Duration.TotalSeconds > settings.Recording.MaxDurationSeconds
                    ? $"超过 {settings.Recording.MaxDurationSeconds} 秒上限，仅可试听。" : "语音已生成。";
                if (!send) return;
            }
            if (speech == null) throw new InvalidOperationException("请先生成语音。");
            RefreshControls();
            var audio = speech;
            var id = send ? settings.Audio.OutputDeviceId : settings.Audio.PreviewDeviceId;
            Task<nint> Restore() => Dispatcher.InvokeAsync(() =>
            {
                if (destination == null || destination != target || !IsActive ||
                    Keyboard.GetForegroundWindow() != new WindowInteropHelper(this).Handle)
                    throw new InvalidOperationException("前台窗口已改变，请从目标聊天重新唤起。");
                return destination.RestoreAsync(() =>
                {
                    Hide();
                    indicator = new RecordingProgress();
                    indicator.Update(0);
                    indicator.Show();
                }, token);
            }).Task.Unwrap();

            var progress = new Progress<double>(value =>
            {
                if (operation != current) return;
                Progress.Value = value;
                indicator?.Update(value);
                if (send) tray?.Update($"录音中 {value:P0}");
            });
            void SetStatus(string text) => Dispatcher.InvokeAsync(() => { if (operation == current) Status.Text = text; });
            await Task.Run(() => AudioService.RunAsync(audio, id, send ? settings.Recording : null,
                Restore, progress, SetStatus, token), token);
            if (send) tray?.Update("录音键已释放，请确认发送结果");
            Status.Text = send ? "录音键已释放，请在聊天中确认发送结果。" : "试听结束。";
        }
        catch (OperationCanceledException) { Status.Text = "已取消。"; }
        catch (Exception ex)
        {
            Status.Text = ex.Message;
            if (!closing && !IsVisible) OpenEditor();
        }
        finally
        {
            indicator?.Close();
            if (Progress.Value < 1 || IsVisible) tray?.Update("打开窗口");
            Progress.IsIndeterminate = false;
            operation = null;
            RefreshControls();
            if (closing) Close();
        }
    }
}

