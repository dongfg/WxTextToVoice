using System.Text.Json;

internal sealed record TtsOptions(string Provider = "edge", string Voice = "zh-CN-YunxiNeural", double Rate = 1);
internal sealed record AudioOptions(string OutputDeviceId = "", string PreviewDeviceId = "");
internal sealed record RecordingOptions
{
    public string[] Hotkey { get; init; } = ["RALT"];
    public int StartDelayMs { get; init; } = 300;
    public int EndDelayMs { get; init; } = 300;
    public int MaxDurationSeconds { get; init; } = 55;
}
internal sealed record ApplicationOptions
{
    public string[] Hotkey { get; init; } = ["CTRL", "SHIFT", "V"];
}
internal sealed record AppSettings
{
    public ApplicationOptions Application { get; init; } = new();
    public TtsOptions Tts { get; init; } = new();
    public AudioOptions Audio { get; init; } = new();
    public RecordingOptions Recording { get; init; } = new();

    private static readonly JsonSerializerOptions Json = new(JsonSerializerDefaults.Web) { WriteIndented = true };
    private static readonly string FilePath = Path.Combine(
        Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData), "TextToMic", "settings.json");

    internal void Validate()
    {
        if (Tts == null || string.IsNullOrWhiteSpace(Tts.Provider) || string.IsNullOrWhiteSpace(Tts.Voice)
            || Tts.Rate is < 0.5 or > 2 || !double.IsFinite(Tts.Rate))
            throw new InvalidDataException("请检查语音服务、音色和语速。");
        if (Audio?.OutputDeviceId == null || Audio.PreviewDeviceId == null)
            throw new InvalidDataException("音频设备配置无效。");
        if (Recording == null || Recording.StartDelayMs is < 0 or > 5000 ||
            Recording.EndDelayMs is < 0 or > 5000 || Recording.MaxDurationSeconds is < 1 or > 600)
            throw new InvalidDataException("延迟范围为 0–5000 毫秒，时长上限为 1–600 秒。");
        Keyboard.ParseKeys(Recording.Hotkey);
        var wake = TextToMic.Shortcut.Parse(Application?.Hotkey ?? []);
        if (Recording.Hotkey.Length > 1 && Recording.Hotkey[^1] is [>= 'A' and <= 'Z'])
        {
            var combo = Recording.Hotkey.Select(k => k switch
            {
                "LWIN" or "RWIN" => "WIN", "RALT" => "ALT", _ => k
            }).ToArray();
            if (TextToMic.Shortcut.Parse(combo) == wake)
                throw new ArgumentException("唤起快捷键和录音快捷键不能相同。");
        }
    }

    internal static AppSettings Load()
    {
        if (!File.Exists(FilePath)) return new();
        var value = JsonSerializer.Deserialize<AppSettings>(File.ReadAllText(FilePath), Json)
            ?? throw new InvalidDataException("配置为空。");
        value.Validate();
        return value;
    }

    internal void Save()
    {
        Validate();
        Directory.CreateDirectory(Path.GetDirectoryName(FilePath)!);
        string temp = FilePath + "." + Guid.NewGuid().ToString("N");
        try
        {
            File.WriteAllText(temp, JsonSerializer.Serialize(this, Json));
            File.Move(temp, FilePath, true);
        }
        finally { File.Delete(temp); }
    }
}


