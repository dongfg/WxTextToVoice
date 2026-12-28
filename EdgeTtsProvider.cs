using System.Buffers.Binary;
using System.Net.WebSockets;
using System.Text;
using System.Xml.Linq;
using EdgeTTS.Network;
using NAudio.Wave;

internal sealed class EdgeTtsProvider : ITtsProvider
{
    public string Id => "edge";
    public string Name => "Edge TTS · 在线";
    public string Description => "生成时将文字发送给微软 Edge TTS。";
    public Voice[] Voices { get; } = [
        new("zh-CN-YunxiNeural", "云希 · 普通话男声"),
        new("zh-CN-XiaoxiaoNeural", "晓晓 · 普通话女声"),
        new("zh-CN-YunjianNeural", "云健 · 普通话男声"),
        new("zh-CN-XiaoyiNeural", "晓伊 · 普通话女声"),
        new("zh-HK-HiuMaanNeural", "曉曼 · 粤语女声"),
        new("en-US-JennyNeural", "Jenny · 美式英语")
    ];

    public async Task<Speech> GenerateAsync(string text, TtsOptions options, CancellationToken token)
    {
        if (string.IsNullOrWhiteSpace(text)) throw new ArgumentException("请先输入文字。");
        var voice = options.Voice;
        var locale = voice[..5];
        var name = $"Microsoft Server Speech Text to Speech Voice ({locale}, {voice[6..]})";
        XNamespace ns = "http://www.w3.org/2001/10/synthesis";
        var ssml = new XElement(ns + "speak", new XAttribute("version", "1.0"),
            new XAttribute(XNamespace.Xml + "lang", locale),
            new XElement(ns + "voice", new XAttribute("name", name),
                new XElement(ns + "prosody", new XAttribute("pitch", "+0Hz"),
                    new XAttribute("rate", $"{Math.Round(100 * options.Rate - 100):+0;-0;+0}%"),
                    new XAttribute("volume", "+0%"), text))).ToString(SaveOptions.DisableFormatting);
        if (Encoding.UTF8.GetByteCount(ssml) > 60000)
            throw new ArgumentException("文本过长，请缩短后重新生成。");

        using var ws = await EdgeTTSWebSocket.CreateWebSocketAsync(null, token);
        const string config = """{"context":{"synthesis":{"audio":{"metadataoptions":{"sentenceBoundaryEnabled":"false","wordBoundaryEnabled":"false"},"outputFormat":"audio-24khz-48kbitrate-mono-mp3"}}}}""";
        async Task Send(string headers, string body)
        {
            var frame = $"X-Timestamp:{DateTime.UtcNow:R}\r\n{headers}\r\n\r\n{body}";
            await ws.SendAsync(Encoding.UTF8.GetBytes(frame).AsMemory(), WebSocketMessageType.Text, true, token);
        }
        await Send("Content-Type:application/json; charset=utf-8\r\nPath:speech.config", config);
        await Send($"X-RequestId:{Guid.NewGuid():N}\r\nContent-Type:application/ssml+xml\r\nPath:ssml", ssml);

        using var mp3 = new MemoryStream();
        var buffer = new byte[65536];
        while (true)
        {
            int length = 0;
            ValueWebSocketReceiveResult result;
            do
            {
                if (length == buffer.Length) throw new InvalidDataException("语音服务响应过大。");
                result = await ws.ReceiveAsync(buffer.AsMemory(length), token);
                if (result.MessageType == WebSocketMessageType.Close)
                    throw new IOException("语音连接提前关闭，请重试。");
                length += result.Count;
            } while (!result.EndOfMessage);

            if (result.MessageType == WebSocketMessageType.Text)
            {
                if (Encoding.UTF8.GetString(buffer, 0, length).Split("\r\n").Contains("Path:turn.end")) break;
                continue;
            }
            if (length < 2) throw new InvalidDataException("无效的音频帧。");
            int offset = 2 + BinaryPrimitives.ReadUInt16BigEndian(buffer);
            if (offset > length || !Encoding.ASCII.GetString(buffer, 2, offset - 2).Contains("Path:audio"))
                throw new InvalidDataException("无法读取音频帧。");
            mp3.Write(buffer, offset, length - offset);
        }
        if (mp3.Length == 0) throw new InvalidDataException("未收到语音，请检查文字或更换音色。");
        mp3.Position = 0;
        using var reader = new Mp3FileReaderBase(mp3, format => new AcmMp3FrameDecompressor(format));
        using var pcm = new MemoryStream();
        await reader.CopyToAsync(pcm, token);
        if (pcm.Length == 0) throw new InvalidDataException("音频解码失败。");
        return new Speech(pcm.ToArray(), reader.WaveFormat);
    }
}

