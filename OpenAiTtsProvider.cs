using System.Net.Http;
using System.Net.Http.Headers;
using System.Text.Json;
using System.Security.Cryptography;
using System.Text;
using NAudio.Wave;

internal sealed record OpenAiOptions(string Endpoint = "", string Model = "tts-1",
    string Voice = "alloy", string ProtectedToken = "")
{
    public Uri Validate()
    {
        if (string.IsNullOrWhiteSpace(Model) || string.IsNullOrWhiteSpace(Voice))
            throw new ArgumentException("请填写模型和音色。");

        return SpeechUri();
    }

    public Uri SpeechUri()
    {
        if (!Uri.TryCreate(Endpoint, UriKind.Absolute, out var uri)
            || uri.Scheme is not ("http" or "https") || uri.UserInfo != ""
            || uri.Query != "" || uri.Fragment != "")
            throw new ArgumentException("请填写 HTTP 或 HTTPS 服务地址，不含账号、查询参数或片段。");
        var path = uri.AbsolutePath.TrimEnd('/');
        if (path.EndsWith("/audio/speech", StringComparison.Ordinal)) return new Uri(uri.GetLeftPart(UriPartial.Authority) + path);
        return new Uri(uri.GetLeftPart(UriPartial.Authority) + path +
            (path.EndsWith("/v1", StringComparison.Ordinal) ? "" : "/v1") + "/audio/speech");
    }

    public static string Protect(string token)
    {
        if (token.Length == 0) return "";
        if (token.Any(c => c <= ' ' || c > '~'))
            throw new ArgumentException("请只填写 Token，不含空格或 Bearer 前缀。");
        return Convert.ToBase64String(ProtectedData.Protect(Encoding.UTF8.GetBytes(token), null,
            DataProtectionScope.CurrentUser));
    }

    public string ReadToken()
    {
        if (string.IsNullOrEmpty(ProtectedToken)) return "";
        try
        {
            return Encoding.UTF8.GetString(ProtectedData.Unprotect(Convert.FromBase64String(ProtectedToken),
                null, DataProtectionScope.CurrentUser));
        }
        catch (Exception ex) when (ex is CryptographicException or FormatException)
        {
            throw new InvalidDataException("无法读取 Token，请在设置中重新填写。", ex);
        }
    }
}

internal sealed record OpenAiItem(string Id, string? Name, string? Description, string[]? Languages)
{
    public string Label => string.IsNullOrWhiteSpace(Name) || Name == Id ? Id : $"{Name} · {Id}";
    public string Details => string.Join(" · ", new[] { Description, string.Join(", ", Languages ?? []) }
        .Where(value => !string.IsNullOrWhiteSpace(value)));
}

internal sealed class OpenAiTtsProvider : ITtsProvider
{
    private static readonly HttpClient Client = new(new HttpClientHandler { AllowAutoRedirect = false, UseCookies = false })
    {
        MaxResponseContentBufferSize = 32 * 1024 * 1024
    };

    public const string ProviderId = "openai";
    public string Id => ProviderId;
    public string Name => "自定义 · OpenAI 兼容";
    public string Description => "试听和生成会将文字发送至指定服务。请使用可信地址，远程连接建议使用 HTTPS。";
    public Voice[] Voices => [];

    private sealed record Listing(OpenAiItem?[]? Data);

    public static async Task<OpenAiItem[]> ListAsync(OpenAiOptions api, bool voices, CancellationToken token)
    {
        var uri = new Uri(api.SpeechUri(), voices ? "../voices" : "../models");
        using var request = new HttpRequestMessage(HttpMethod.Get, uri);
        var data = await SendAsync(request, api, token);
        try
        {
            var items = JsonSerializer.Deserialize<Listing>(data, JsonSerializerOptions.Web)?.Data
                ?? throw new JsonException();
            return items.OfType<OpenAiItem>().Where(item => !string.IsNullOrWhiteSpace(item.Id))
                .DistinctBy(item => item.Id).ToArray();
        }
        catch (JsonException ex)
        {
            throw new InvalidDataException("列表格式无效，请检查 data 数组。", ex);
        }
    }

    private static async Task<byte[]> SendAsync(HttpRequestMessage request, OpenAiOptions api, CancellationToken token)
    {
        var secret = api.ReadToken();
        if (secret.Length > 0) request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", secret);

        using var response = await Client.SendAsync(request, token);
        if (!response.IsSuccessStatusCode)
        {
            var hint = (int)response.StatusCode switch
            {
                401 or 403 => "请检查 Token 和访问权限。",
                400 or 422 when request.Method == HttpMethod.Post => "请检查模型、音色和输入文字。",
                429 => "请求过于频繁或额度不足。",
                _ => "请检查服务地址和服务状态。"
            };
            throw new HttpRequestException($"语音服务返回 HTTP {(int)response.StatusCode}，{hint}");
        }

        return await response.Content.ReadAsByteArrayAsync(token);
    }

    public async Task<Speech> GenerateAsync(string text, TtsOptions options, CancellationToken token)
    {
        var api = options.OpenAi;
        using var request = new HttpRequestMessage(HttpMethod.Post, api.Validate())
        {
            Content = new StringContent(JsonSerializer.Serialize(new
            {
                model = api.Model, input = text, voice = api.Voice, speed = options.Rate, response_format = "mp3"
            }), Encoding.UTF8, "application/json")
        };
        var data = await SendAsync(request, api, token);
        if (data.Length == 0) throw new InvalidDataException("语音服务返回了空音频。");
        using var stream = new MemoryStream(data);
        using var pcm = new MemoryStream();
        try
        {
            using WaveStream reader = data.AsSpan().StartsWith("RIFF"u8)
                ? new WaveFileReader(stream)
                : new Mp3FileReaderBase(stream, format => new AcmMp3FrameDecompressor(format));
            if (reader.WaveFormat.Encoding is not (WaveFormatEncoding.Pcm or WaveFormatEncoding.IeeeFloat))
                throw new InvalidDataException();
            await reader.CopyToAsync(pcm, token);
            if (pcm.Length == 0) throw new InvalidDataException();
            return new Speech(pcm.ToArray(), reader.WaveFormat);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            throw new InvalidDataException("无法解码语音，请确认接口直接返回 MP3 或 PCM WAV 音频。", ex);
        }
    }
}
