using System.Runtime.InteropServices;
using NAudio.Wave;
using Windows.Media.SpeechSynthesis;

internal sealed class WindowsTtsProvider : ITtsProvider
{
    private const string InstallHelp = "请在 Windows 设置 → 时间和语言 → 语音 → 管理语音中添加语音，然后重启本应用。";
    public string Id => "windows";
    public string Name => "Windows · 离线";
    public string Description => Voices.Length == 0 ? "未检测到系统音色。" + InstallHelp :
        Voices.Any(v => v.Name.Contains(" · zh-")) ? "使用 Windows 已安装的音色，本机合成。" :
        "未检测到中文音色。" + InstallHelp;
    public Voice[] Voices { get; } = GetVoices();

    private static Voice[] GetVoices()
    {
        try
        {
            return SpeechSynthesizer.AllVoices
                .OrderByDescending(v => v.Language.StartsWith("zh", StringComparison.OrdinalIgnoreCase))
                .Select(v => new Voice(v.Id, $"{v.DisplayName} · {v.Language}")).ToArray();
        }
        catch (COMException) { return []; }
    }

    public async Task<Speech> GenerateAsync(string text, TtsOptions options, CancellationToken token)
    {
        try { return await SynthesizeAsync(text, options.Voice, options.Rate, token); }
        catch (COMException ex)
        {
            throw new InvalidOperationException("Windows 语音暂不可用。" + InstallHelp, ex);
        }
    }

    private static async Task<Speech> SynthesizeAsync(string text, string voice, double rate, CancellationToken token)
    {
        using var synth = new SpeechSynthesizer();
        synth.Voice = SpeechSynthesizer.AllVoices.FirstOrDefault(v => v.Id == voice)
            ?? throw new InvalidOperationException("此音色已不可用，请重新选择。" + InstallHelp);
        synth.Options.SpeakingRate = rate;
        using var stream = await synth.SynthesizeTextToStreamAsync(text).AsTask(token);
        using var wav = new WaveFileReader(stream.AsStreamForRead());
        using var pcm = new MemoryStream();
        await wav.CopyToAsync(pcm, token);
        if (pcm.Length == 0) throw new InvalidOperationException("系统没有生成语音，请检查音色语言。" + InstallHelp);
        return new(pcm.ToArray(), wav.WaveFormat);
    }
}
