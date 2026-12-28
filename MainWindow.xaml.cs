using System.ComponentModel;
using System.Windows;
using System.Windows.Input;


namespace TextToMic;

public partial class MainWindow : Window
{
    private readonly ITtsProvider[] providers = [new EdgeTtsProvider(), new WindowsTtsProvider(), new OpenAiTtsProvider()];
    private AppSettings settings = new();
    private Speech? speech;
    private CancellationTokenSource? operation;
    private bool ready, closing, dialogOpen;
    private ITtsProvider? Provider => providers.FirstOrDefault(p => p.Id == settings.Tts.Provider
        && (p is OpenAiTtsProvider || p.Voices.Any(v => v.Id == settings.Tts.Voice)));
    private bool TooLong => speech != null && speech.Duration.TotalSeconds > settings.Recording.MaxDurationSeconds;
    private Tray? tray;
    protected override void OnSourceInitialized(EventArgs e)
    {
        base.OnSourceInitialized(e);
        tray = new Tray(() => OpenFromTray(false), () => OpenFromTray(true), Close);
        if (Status.Text.Length == 0) RefreshHint();
    }

    private void RefreshHint()
    {
        if (operation == null)
        {
            if (Provider == null) Status.Text = "请在设置中选择可用的服务和音色。";
            else if (TooLong) Status.Text = $"超过 {settings.Recording.MaxDurationSeconds} 秒上限，仅可试听。";
            else if (settings.Audio.OutputDeviceId == "") Status.Text = "请在设置中选择发送设备。";
            else Status.Text = speech == null ? "" : "已生成";
        }
        RefreshControls();
    }

    private void DragBar(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton != MouseButtonState.Pressed) return;
        DragMove();
    }

    private void DismissClick(object sender, RoutedEventArgs e) => Hide();

    private void OpenEditor()
    {
        if (!IsVisible) Show();
        if (WindowState == WindowState.Minimized) WindowState = WindowState.Normal;
        Activate();
        Editor.Focus();
        System.Windows.Input.Keyboard.Focus(Editor);
    }

    private void OpenFromTray(bool configure)
    {
        if (dialogOpen || closing || operation != null && !IsVisible) return;
        OpenEditor();
        RefreshHint();
        if (configure && operation == null) SettingsClick(this, new RoutedEventArgs());
    }

    protected override void OnStateChanged(EventArgs e)
    {
        base.OnStateChanged(e);
        if (WindowState == WindowState.Minimized && tray != null) Hide();
    }

    protected override void OnClosed(EventArgs e)
    {
        tray?.Dispose();
        base.OnClosed(e);
    }

    public MainWindow()
    {
        InitializeComponent();
        try
        {
            settings = AppSettings.Load();
            if (settings.Tts.Provider is "melo" or "aishell3")
            {
                var windows = providers.OfType<WindowsTtsProvider>().Single();
                var voice = windows.Voices.FirstOrDefault(v => v.Name.Contains(" · zh-"));
                settings = settings with { Tts = new("windows", voice?.Id ?? "", settings.Tts.Rate) };
            }
        }
        catch (Exception ex) { Status.Text = "读取配置失败，请重新设置。" + ex.Message; }
        ready = true;
        RefreshControls();
        Loaded += (_, _) => Editor.Focus();
    }

    private void InvalidateAudio(object sender, RoutedEventArgs e)
    {
        if (!ready) return;
        bool changed = speech != null;
        speech = null;
        Progress.Value = 0;
        RefreshHint();
        if (changed && Editor.Text.Length > 0) Status.Text = "文字已修改，请重新生成。";
    }

    private void RefreshControls()
    {
        bool idle = operation == null;
        Editor.IsReadOnly = !idle;
        SettingsButton.IsEnabled = Dismiss.IsEnabled = idle;
        Placeholder.Visibility = Editor.Text.Length == 0 ? Visibility.Visible : Visibility.Collapsed;
        Duration.Text = speech == null ? "" : $"{speech.Duration.TotalSeconds:F2} 秒";
        Generate.IsEnabled = idle && Provider != null && !string.IsNullOrWhiteSpace(Editor.Text);
        Generate.ToolTip = Provider?.Description ?? "请先设置音色";
        Preview.IsEnabled = idle && speech != null && settings.Audio.PreviewDeviceId != "";
        Preview.ToolTip = speech == null ? "请先生成语音" : settings.Audio.PreviewDeviceId == "" ? "请先设置试听设备" : "试听语音";
        Send.IsEnabled = idle && speech != null && !TooLong && settings.Audio.OutputDeviceId != "";
        Send.ToolTip = speech == null ? "请先生成语音" : TooLong ? "语音过长" :
            settings.Audio.OutputDeviceId == "" ? "请先设置发送设备" : $"点击后切到微信，按 {settings.Recording.ConfirmHotkey} 确认发送";
        Send.Visibility = idle ? Visibility.Visible : Visibility.Collapsed;
        Cancel.Visibility = Progress.Visibility = idle ? Visibility.Collapsed : Visibility.Visible;
    }

    private void SettingsClick(object sender, RoutedEventArgs e)
    {
        try
        {
            dialogOpen = true;
            var dialog = new SettingsWindow(settings, providers) { Owner = this };
            if (dialog.ShowDialog() != true) { RefreshHint(); return; }
            var previous = settings.Tts;
            settings = dialog.Result;
            if (previous != settings.Tts) speech = null;
        }
        catch (Exception ex) { Status.Text = ex.Message; return; }
        finally { dialogOpen = false; Editor.Focus(); }
        RefreshHint();
    }

    private void OnKey(object sender, KeyEventArgs e)
    {
        if (e.Key == Key.Enter && System.Windows.Input.Keyboard.Modifiers == ModifierKeys.Control)
        {
            e.Handled = true;
            if (e.IsRepeat || operation != null) return;
            if (speech == null && Generate.IsEnabled) _ = ExecuteAsync(true, false);
            else if (Send.IsEnabled) _ = ExecuteAsync(false, true);
            else RefreshHint();
        }
        if (e.Key == Key.Escape)
        {
            e.Handled = true;
            if (operation == null) Hide();
            else CancelOperation();
        }
    }

    private void OnClosing(object? sender, CancelEventArgs e)
    {
        if (operation == null) return;
        e.Cancel = true;
        closing = true;
        operation.Cancel();
    }

    private void CancelOperation()
    {
        if (operation == null) return;
        Status.Text = "正在取消…";
        operation.Cancel();
    }

    private void CancelClick(object sender, RoutedEventArgs e) => CancelOperation();
    private async void GenerateClick(object sender, RoutedEventArgs e) => await ExecuteAsync(true, false);
    private async void PreviewClick(object sender, RoutedEventArgs e) => await ExecuteAsync(false, false);
    private async void SendClick(object sender, RoutedEventArgs e) => await ExecuteAsync(false, true);

    private async Task ExecuteAsync(bool generate, bool send)
    {
        if (operation != null || (!generate && speech == null) || (send && !Send.IsEnabled)) return;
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
                var provider = Provider ?? throw new InvalidOperationException("请在设置中选择音色。");
                var tts = settings.Tts;
                using var timeout = CancellationTokenSource.CreateLinkedTokenSource(token);
                if (provider is EdgeTtsProvider or OpenAiTtsProvider) timeout.CancelAfter(TimeSpan.FromSeconds(60));
                var clock = System.Diagnostics.Stopwatch.StartNew();
                var timer = new System.Windows.Threading.DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
                timer.Tick += (_, _) =>
                {
                    if (!token.IsCancellationRequested) Duration.Text = $"已用 {clock.Elapsed.TotalSeconds:F0} 秒";
                };
                timer.Start();
                try
                {
                    var result = await Task.Run(() => provider.GenerateAsync(text, tts, timeout.Token), timeout.Token);
                    timeout.Token.ThrowIfCancellationRequested();
                    speech = result;
                }
                catch (OperationCanceledException) when (!token.IsCancellationRequested)
                {
                    throw new TimeoutException("合成超时，请检查网络后重试。");
                }
                finally { timer.Stop(); }
                token.ThrowIfCancellationRequested();
                Progress.IsIndeterminate = false;
                Status.Text = TooLong ? $"超过 {settings.Recording.MaxDurationSeconds} 秒上限，仅可试听。" :
                    settings.Audio.OutputDeviceId == "" ? "已生成 · 请设置发送设备。" :
                    "已生成";
                return;
            }
            if (speech == null) throw new InvalidOperationException("请先生成语音。");
            RefreshControls();
            Status.Text = send ? "正在准备录音…" : "正在准备试听…";
            var audio = speech;
            var id = send ? settings.Audio.OutputDeviceId : settings.Audio.PreviewDeviceId;
            Task Confirm() => Dispatcher.InvokeAsync(() =>
            {
                var label = settings.Recording.ConfirmHotkey;
                return ConfirmShortcut.Parse(label).WaitAsync(label, text => Status.Text = text, token);
            }).Task.Unwrap();
            var progress = new Progress<double>(value =>
            {
                if (operation != current) return;
                Progress.Value = value;
                if (send) tray?.Update($"录音中 {value:P0}");
                else Duration.Text = $"{audio.Duration.TotalSeconds * value:F1} / {audio.Duration.TotalSeconds:F1} 秒";
            });
            void SetStatus(string text) => Dispatcher.InvokeAsync(() => { if (operation == current) Status.Text = text; });
            await Task.Run(() => AudioService.RunAsync(audio, id, send ? settings.Recording : null,
                send ? Confirm : null, progress, SetStatus, token), token);
            if (send)
            {
                speech = null;
                Editor.IsUndoEnabled = false;
                Editor.Clear();
                Editor.IsUndoEnabled = true;
            }
            Status.Text = send ? "" : "试听结束。";
        }
        catch (OperationCanceledException) { Status.Text = "已取消。"; }
        catch (Exception ex)
        {
            Status.Text = (generate ? "生成失败 · " : "") + ex.Message;
            if (!closing && !IsVisible) OpenEditor();
        }
        finally
        {
            tray?.Update("打开窗口");
            Progress.IsIndeterminate = false;
            operation = null;
            RefreshControls();
            if (closing) Close();
            else if (IsActive) Editor.Focus();
        }
    }
}
