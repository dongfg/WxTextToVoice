using System.Globalization;
using System.Windows;

namespace TextToMic;

public partial class SettingsWindow : Window
{

    private readonly HotkeyService hotkeys;
    internal AppSettings Result { get; private set; }

    internal SettingsWindow(AppSettings settings, ITtsProvider[] providers, HotkeyService hotkeys)
    {
        InitializeComponent();
        Result = settings;

        this.hotkeys = hotkeys;
        WakeKeys.Text = string.Join(" + ", settings.Application.Hotkey);
        Provider.ItemsSource = providers;
        Provider.SelectedValue = settings.Tts.Provider;
        Voices.SelectedValue = settings.Tts.Voice;
        Rate.Text = settings.Tts.Rate.ToString("0.##", CultureInfo.InvariantCulture);
        var devices = AudioService.ListDevices();
        foreach (var id in new[] { settings.Audio.OutputDeviceId, settings.Audio.PreviewDeviceId }.Distinct())
            if (id != "" && !devices.Any(d => d.Id == id)) devices.Add(new(id, "设备离线 · 请重新选择"));
        devices.Insert(0, new("", "未选择"));
        Output.ItemsSource = devices;
        Preview.ItemsSource = devices.ToArray();
        Output.SelectedValue = settings.Audio.OutputDeviceId;
        Preview.SelectedValue = settings.Audio.PreviewDeviceId;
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

    private void SaveClick(object sender, RoutedEventArgs e)
    {
        try
        {
            if (!double.TryParse(Rate.Text, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out var rate)
                || rate is < 0.5 or > 2) throw new ArgumentException("语速范围为 0.5–2.0。");
            if (!int.TryParse(Start.Text, out var start) || !int.TryParse(End.Text, out var end)
                || !int.TryParse(Limit.Text, out var limit)) throw new ArgumentException("延迟和时长请填整数。");
            if (Provider.SelectedItem is not ITtsProvider provider || Voices.SelectedItem == null)
                throw new ArgumentException("请选择可用的语音服务和音色。");
            var value = new AppSettings
            {
                Application = new() { Hotkey = WakeKeys.Text.ToUpperInvariant().Split('+', StringSplitOptions.TrimEntries) },
                Tts = new(provider.Id, (string)Voices.SelectedValue, rate),
                Audio = new((string)Output.SelectedValue, (string)Preview.SelectedValue),
                Recording = new()
                {
                    Hotkey = Hotkey.Text.ToUpperInvariant().Split('+', StringSplitOptions.TrimEntries),
                    StartDelayMs = start, EndDelayMs = end, MaxDurationSeconds = limit
                }
            };
            value.Validate();
            hotkeys.Register(Shortcut.Parse(value.Application.Hotkey), value.Save);
            Result = value;
            DialogResult = true;
        }
        catch (Exception ex) { Error.Text = ex.Message; }
    }
}
