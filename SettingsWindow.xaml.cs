using System.Globalization;
using System.Windows;

namespace TextToMic;

public partial class SettingsWindow : Window
{

    private CancellationTokenSource? test;
    private bool closeAfterTest;
    private bool tokenChanged;
    private CancellationTokenSource? refresh;
    private string suggested = "";
    internal AppSettings Result { get; private set; }

    internal SettingsWindow(AppSettings settings, ITtsProvider[] providers)
    {
        InitializeComponent();
        Result = settings;

        var api = settings.Tts.OpenAi;
        Endpoint.Text = api.Endpoint;
        Model.Text = api.Model;
        CustomVoice.Text = api.Voice;
        try { ApiToken.Password = api.ReadToken(); }
        catch (InvalidDataException ex) { Error.Text = ex.Message; tokenChanged = true; }
        ApiToken.PasswordChanged += (_, _) => { tokenChanged = true; ResetLists(); };
        Endpoint.TextChanged += (_, _) => { ApiToken.Clear(); ResetLists(); };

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
        bool custom = provider is OpenAiTtsProvider;
        PresetVoice.Visibility = custom ? Visibility.Collapsed : Visibility.Visible;
        CustomControls.Visibility = custom ? Visibility.Visible : Visibility.Collapsed;
        Voices.ItemsSource = provider?.Voices;
        if (custom)
        {
            UpdateSample(false);
            return;
        }
        if (provider?.Id == Result.Tts.Provider) Voices.SelectedValue = Result.Tts.Voice;
        if (Voices.SelectedIndex < 0 && Voices.Items.Count > 0) Voices.SelectedIndex = 0;
    }

    private void VoiceChanged(object sender, RoutedEventArgs e)
    {
        if (Voices.SelectedItem is not Voice voice) return;
        UpdateSample(voice.Id.StartsWith("en-") || voice.Name.Contains(" · en-"));
    }

    private void UpdateSample(bool english)
    {
        if (Sample.Text == suggested)
        {
            suggested = english
                ? "Hello! This is a voice preview."
                : "你好，今天的天气真不错。";
            Sample.Text = suggested;
        }
        TestStatus.Text = "";
    }

    private OpenAiOptions ReadApi()
    {
        var encrypted = tokenChanged ? OpenAiOptions.Protect(ApiToken.Password.Trim())
            : Result.Tts.OpenAi.ProtectedToken;
        return new(Endpoint.Text.Trim(), Model.Text.Trim(), CustomVoice.Text.Trim(), encrypted);
    }

    private static void SetItems(System.Windows.Controls.ComboBox box, OpenAiItem[]? items)
    {
        string id = box.Text;
        box.ItemsSource = items;
        box.Text = id;
    }

    private void ResetLists()
    {
        refresh?.Cancel();
        refresh = null;
        RefreshLists.IsEnabled = true;
        SetItems(Model, null);
        SetItems(CustomVoice, null);
        ListStatus.Text = "";
    }

    private async void RefreshClick(object sender, RoutedEventArgs e)
    {
        using var current = new CancellationTokenSource(TimeSpan.FromSeconds(15));
        refresh = current;
        RefreshLists.IsEnabled = false;
        ListStatus.Text = "正在获取模型和音色…";
        try
        {
            var api = ReadApi();
            api.SpeechUri();
            async Task<string> LoadList(bool voices)
            {
                string label = voices ? "音色" : "模型";
                try
                {
                    var items = await OpenAiTtsProvider.ListAsync(api, voices, current.Token);
                    if (refresh == current) SetItems(voices ? CustomVoice : Model, items);
                    return $"{label} {items.Length} 个";
                }
                catch (OperationCanceledException) { return $"{label}请求超时"; }
                catch (Exception ex) { return $"{label}获取失败，{ex.Message}"; }
            }

            var results = await Task.WhenAll(LoadList(false), LoadList(true));
            if (refresh == current) ListStatus.Text = string.Join(" · ", results) + "。可手动输入 ID。";
        }
        catch (Exception ex) { ListStatus.Text = ex.Message; }
        finally
        {
            if (refresh == current)
            {
                refresh = null;
                RefreshLists.IsEnabled = true;
            }
        }
    }

    private TtsOptions ReadSpeechOptions()
    {
        if (!double.TryParse(Rate.Text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var rate)
            || !double.IsFinite(rate) || rate is < 0.5 or > 2)
            throw new ArgumentException("语速范围为 0.5–2.0。");
        var previous = Result.Tts;
        if (Provider.SelectedItem is OpenAiTtsProvider)
        {
            var api = ReadApi();
            api.Validate();
            return previous with { Provider = OpenAiTtsProvider.ProviderId, Rate = rate, OpenAi = api };
        }
        if (Provider.SelectedItem is not ITtsProvider provider || Voices.SelectedItem is not Voice voice)
            throw new ArgumentException("请选择可用的语音服务和音色。");
        return previous with { Provider = provider.Id, Voice = voice.Id, Rate = rate };
    }

    private void OnClosing(object? sender, System.ComponentModel.CancelEventArgs e)
    {
        refresh?.Cancel();
        refresh = null;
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
            if (provider is EdgeTtsProvider or OpenAiTtsProvider) timeout.CancelAfter(TimeSpan.FromSeconds(60));
            var audio = await Task.Run(() => provider.GenerateAsync(text, tts, timeout.Token), timeout.Token);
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
