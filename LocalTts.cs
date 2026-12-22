using System.Runtime.InteropServices;
using NAudio.Wave;
using SherpaOnnx;
using Windows.Media.SpeechSynthesis;

internal sealed class WindowsTtsProvider : ITtsProvider
{
    public string Id => "windows";
    public string Name => "Windows · 离线";
    public string Description => Voices.Length == 0 ? "未检测到系统音色。" :
        Voices.Any(v => v.Name.Contains(" · zh-")) ? "使用 Windows 已安装的音色，本机合成。" :
        "本机没有中文系统音色，中文离线朗读请选择 MeloTTS。";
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

    public async Task<Speech> GenerateAsync(string text, string voice, double rate, CancellationToken token)
    {
        using var synth = new SpeechSynthesizer();
        synth.Voice = SpeechSynthesizer.AllVoices.FirstOrDefault(v => v.Id == voice)
            ?? throw new InvalidOperationException("此系统音色已不可用，请重新选择。");
        synth.Options.SpeakingRate = rate;
        using var stream = await synth.SynthesizeTextToStreamAsync(text).AsTask(token);
        using var wav = new WaveFileReader(stream.AsStreamForRead());
        using var pcm = new MemoryStream();
        await wav.CopyToAsync(pcm, token);
        if (pcm.Length == 0) throw new InvalidOperationException("系统没有生成语音，请检查音色语言。");
        return new(pcm.ToArray(), wav.WaveFormat);
    }
}

internal sealed class MeloTtsProvider : ITtsProvider, IDisposable
{
    private OfflineTts? engine;
    public void Dispose() => engine?.Dispose();

    public string Id => "melo";
    public string Name => "MeloTTS · 离线";
    public string Description => "使用随附的中英文模型，本机合成。";
    public Voice[] Voices { get; } = [new("zh_en", "中英双语女声")];

    private static OfflineTts LoadEngine()
    {
        string Asset(string name) => Path.Combine(AppContext.BaseDirectory, "Models", "Melo", name);
        string[] rules = ["phone.fst", "date.fst", "number.fst", "new_heteronym.fst"];
        // Verify the bundle before passing it to the native runtime.
        foreach (var line in File.ReadLines(Path.Combine(AppContext.BaseDirectory, "Models", "Melo.sha256")))
        {
            var path = Asset(line[66..]);
            if (!File.Exists(path)) throw new FileNotFoundException("MeloTTS 文件缺失，请重新解压完整发布包。");
            using var file = File.OpenRead(path);
            if (Convert.ToHexString(System.Security.Cryptography.SHA256.HashData(file)) != line[..64])
                throw new InvalidDataException("MeloTTS 文件校验失败，请重新解压完整发布包。");
        }
        var config = new OfflineTtsConfig();
        config.Model.NumThreads = Math.Clamp(Environment.ProcessorCount / 2, 1, 4);
        config.Model.Vits.Model = Asset("model.onnx");
        config.Model.Vits.Tokens = Asset("tokens.txt");
        config.Model.Vits.Lexicon = Asset("lexicon.txt");
        config.Model.Vits.DictDir = Asset("dict");
        config.RuleFsts = string.Join(",", rules.Select(Asset));
        return new OfflineTts(config);
    }

    public Task<Speech> GenerateAsync(string text, string voice, double rate, CancellationToken token)
    {
        token.ThrowIfCancellationRequested();
        engine ??= LoadEngine();
        token.ThrowIfCancellationRequested();
        var audio = engine.GenerateWithCallback(text, (float)rate, 0,
            (_, _) => token.IsCancellationRequested ? 0 : 1);
        float[] samples;
        int sampleRate;
        try
        {
            token.ThrowIfCancellationRequested();
            samples = audio.Samples;
            sampleRate = audio.SampleRate;
        }
        finally { audio.Dispose(); }
        if (samples.Length == 0) throw new InvalidOperationException("本地模型没有生成语音，请检查文字或模型文件。");
        var pcm = new byte[samples.Length * sizeof(short)];
        var output = MemoryMarshal.Cast<byte, short>(pcm.AsSpan());
        for (int i = 0; i < samples.Length; i++)
            output[i] = (short)Math.Clamp(samples[i] * short.MaxValue, short.MinValue, short.MaxValue);
        return Task.FromResult(new Speech(pcm, new WaveFormat(sampleRate, 16, 1)));
    }
}
