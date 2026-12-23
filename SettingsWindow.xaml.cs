using System.Globalization;
using System.Windows;

namespace TextToMic;

public partial class SettingsWindow : Window
{

    private CancellationTokenSource? test;
    private bool closeAfterTest;
    private string suggested = "";
    internal AppSettings Result { get; private set; }

    internal SettingsWindow(AppSettings settings, ITtsProvider[] providers)
    {
        InitializeComponent();
        Result = settings;

        Provider.ItemsSource = providers;
        Provider.SelectedValue = settings.Tts.Provider;
        Rate.Text = settings.Tts.Rate.ToString("0.##", CultureInfo.InvariantCulture);
        var devices = AudioService.ListDevices();
        foreach (var id in new[] { settings.Audio.OutputDeviceId, settings.Audio.PreviewDeviceId }.Distinct())
            if (id != "" && !devices.Any(d => d.Id == id)) devices.Add(new(id, "设备离线 · 请重新选择"));
        devices.Insert(0, new("", "未选择"));
        Output.ItemsSource = devices;
        Preview.ItemsSource = devices.ToArray();
        Output.SelectedValue = settings.Audio.OutputDeviceId;
        Preview.SelectedValue = settings.Audio.PreviewDeviceId;
        ConfirmKey.Text = settings.Recording.ConfirmHotkey;
        Hotkey.Text = string.Join(" + ", settings.Recording.Hotkey);
        Start.Text = settings.Recording.StartDelayMs.ToString();
        End.Text = settings.Recording.EndDelayMs.ToString();
        Limit.Text = settings.Recording.MaxDurationSeconds.ToString();
    }

    private void ProviderChanged(object sender, RoutedEventArgs e)
    {
        var provider = Provider.SelectedItem as ITtsProvider;
        Description.Text = provider?.Description ?? "请选择语音服务。";
        Voices.ItemsSource = provider?.Voices;
        if (provider?.Id == Result.Tts.Provider) Voices.SelectedValue = Result.Tts.Voice;
        if (Voices.SelectedIndex < 0 && Voices.Items.Count > 0) Voices.SelectedIndex = 0;
    }

    private void VoiceChanged(object sender, RoutedEventArgs e)
    {
        if (Voices.SelectedItem is not Voice voice) return;
        if (Sample.Text == suggested)
        {
            suggested = voice.Id.StartsWith("en-") || voice.Name.Contains(" · en-")
                ? "Hello! This is a voice preview."
                : "你好，今天的天气真不错。";
            Sample.Text = suggested;
        }
        TestStatus.Text = "";
    }

    private TtsOptions ReadSpeechOptions()
    {
        if (!double.TryParse(Rate.Text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var rate)
            || !double.IsFinite(rate) || rate is < 0.5 or > 2)
            throw new ArgumentException("语速范围为 0.5–2.0。");
        if (Provider.SelectedItem is not ITtsProvider provider || Voices.SelectedItem is not Voice voice)
            throw new ArgumentException("请选择可用的语音服务和音色。");
        return new(provider.Id, voice.Id, rate);
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        if (test == null) return;
        e.Cancel = true;
        closeAfterTest = true;
        test.Cancel();
    }

    private async void TestClick(object sender, RoutedEventArgs e)
    {
        if (test != null)
        {
            test.Cancel();
            TestStatus.Text = "正在停止…";
            return;
        }
        using var current = new CancellationTokenSource();
        test = current;
        Error.Text = TestStatus.Text = "";
        try
        {
            var tts = ReadSpeechOptions();
            var provider = (ITtsProvider)Provider.SelectedItem;
            string text = Sample.Text.Trim();
            if (text.Length == 0) throw new ArgumentException("请输入试听文字。");
            if (Preview.SelectedValue is not string id || !AudioService.ListDevices().Any(d => d.Id == id))
                throw new ArgumentException("请选择可用的试听设备。");

            SpeechControls.IsEnabled = Preview.IsEnabled = Sample.IsEnabled = SaveButton.IsEnabled = false;
            TestLabel.Text = "停止";
            TestIcon.Text = "\uE71A";
            TestStatus.Text = "正在生成试听语音…";
            using var timeout = CancellationTokenSource.CreateLinkedTokenSource(current.Token);
            if (provider.Id == "edge") timeout.CancelAfter(TimeSpan.FromSeconds(60));
            var audio = await Task.Run(() => provider.GenerateAsync(text, tts.Voice, tts.Rate, timeout.Token), timeout.Token);
            timeout.Token.ThrowIfCancellationRequested();
            TestStatus.Text = "正在试听…";
            await Task.Run(() => AudioService.RunAsync(audio, id, null, null, new Progress<double>(), _ => { }, current.Token), current.Token);
            TestStatus.Text = $"试听结束 · {audio.Duration.TotalSeconds:F1} 秒";
        }
        catch (OperationCanceledException)
        {
            TestStatus.Text = current.IsCancellationRequested ? "已停止试听。" : "语音合成超时，请重试。";
        }
        catch (Exception ex) { TestStatus.Text = ex.Message; }
        finally
        {
            test = null;
            SpeechControls.IsEnabled = Preview.IsEnabled = Sample.IsEnabled = SaveButton.IsEnabled = true;
            TestLabel.Text = "试听";
            TestIcon.Text = "\uE768";
            if (closeAfterTest) Close();
        }
    }

    private void SaveClick(object sender, RoutedEventArgs e)
    {
        try
        {
            var tts = ReadSpeechOptions();
            if (!int.TryParse(Start.Text, out var start) || !int.TryParse(End.Text, out var end)
                || !int.TryParse(Limit.Text, out var limit)) throw new ArgumentException("延迟和时长请填整数。");
            var value = new AppSettings
            {
                Tts = tts,
                Audio = new((string)Output.SelectedValue, (string)Preview.SelectedValue),
                Recording = new()
                {
                    ConfirmHotkey = ConfirmKey.Text.Trim().ToUpperInvariant(),
                    Hotkey = Hotkey.Text.ToUpperInvariant().Split('+', StringSplitOptions.TrimEntries),
                    StartDelayMs = start, EndDelayMs = end, MaxDurationSeconds = limit
                }
            };
            value.Save();
            Result = value;
            DialogResult = true;
        }
        catch (Exception ex) { Error.Text = ex.Message; }
    }
}
