# TextToMic

在 Windows 上输入文字，试听合成的声音，再通过微信发送**原生语音气泡**。浮窗默认置顶，你可以在切回聊天窗口前准备好语音。

<img src="docs/images/main.png" width="474" alt="TextToMic 浮窗，文字已生成 6.88 秒语音，可试听或发送">

## 下载与安装

适用于 Windows 10 2004 及以上版本的 64 位电脑。前往 [下载最新版](https://github.com/dongfg/WxTextToVoice/releases/latest)，选择一个 ZIP，完整解压后运行 `TextToMic.exe`。

| 包名包含 | 适合谁 |
| --- | --- |
| **self-contained** | 推荐。不确定电脑有没有安装 .NET 时选这个，解压即可运行。 |
| **framework-dependent** | 下载体积更小。需要 [.NET 10 桌面运行时 x64](https://dotnet.microsoft.com/download/dotnet/10.0)，缺少时启动会提示下载。 |

只想试听可以直接使用耳机或音箱。要让微信录到合成的声音，还需安装 [VB-CABLE 虚拟音频驱动](https://vb-audio.com/Cable/)。安装后重新打开微信。若设备列表没有刷新，请重启 Windows。

## 首次设置

点击浮窗左下角的齿轮。**TextToMic 把声音送入 Input，微信从 Output 录音。** 两端名称很相似，请按下表选择。

| 在哪里设置 | 选择哪个设备 |
| --- | --- |
| TextToMic → 发送设备 | **CABLE Input** (VB-Audio Virtual Cable)，注意避开 CABLE In 16ch |
| 微信 → 麦克风 | **CABLE Output** (VB-Audio Virtual Cable) |
| TextToMic → 试听设备 | 自己的耳机或扬声器 |

选择语音服务、音色和语速，编辑示例文字，点击 **试听**。满意后点击 **保存**。

- **Edge TTS · 在线** 默认使用，支持普通话、粤语和英语等。文字会发送给微软，网络或服务变化可能影响合成。
- **Windows · 离线** 使用电脑上已安装的音色，在本机合成。缺少中文音色时，在 Windows **设置 → 时间和语言 → 语音 → 管理语音 → 添加语音** 中安装中文语音，然后重启 TextToMic。可参考[微软安装说明](https://support.microsoft.com/zh-cn/accessibility/windows/narrator/appendix-a-supported-languages-and-voices)。
- **自定义 · OpenAI 兼容** 可连接自建或第三方语音服务。试听和生成时，文字都会发送至你填写的地址。

<img src="docs/images/settings.png" width="530" alt="设置示例，试听使用扬声器，发送使用 CABLE Input，确认键为 F8，录音键为右 Alt">

### 自定义语音服务

选择 **自定义 · OpenAI 兼容**，填写服务地址、模型和音色 ID。地址可以是 `http://localhost:8000`、`http://localhost:8000/v1` 或完整的 `http://localhost:8000/v1/audio/speech`。模型和音色默认为 `tts-1` 和 `alloy`，请按服务实际支持的名称修改。

无需鉴权时留空 Token。需要鉴权时只填密钥，应用会自动添加 `Bearer` 前缀。保存时使用 Windows 当前用户的 DPAPI 加密 Token。修改地址会清空输入框中的 Token，换电脑或 Windows 账户后也需重新填写。远程服务建议使用 HTTPS，HTTP 会明文传输文字和密钥。

填写地址和可选的 Token 后，点击 **刷新列表**。应用会同时请求 `GET /v1/models` 和 `GET /v1/voices`，与合成接口共用鉴权。模型按 ID 显示，音色可查看名称、ID、描述和语言。刷新会保留当前输入，请从下拉框选择服务支持的模型和音色，例如 `ownvoice-v2pro` 和 `myvoice`。如果服务不提供列表，也可以手动输入 ID。

点击 **试听** 可在保存前验证配置。应用向 `POST /v1/audio/speech` 发送 `model`、`input`、`voice`、`speed` 和 `response_format: "mp3"`。服务需直接返回 MP3 或 PCM WAV 音频，不支持返回 JSON 下载链接或重定向。合成超时为 60 秒，响应上限为 32 MiB。

## 发送第一条语音

建议先在微信 **文件传输助手** 中测试。点击聊天输入框，确认你的微信能用长按右 Alt 录音、松开发送。如果使用其他录音键，请先在 TextToMic 设置中修改。

1. 在浮窗输入文字，点击 **生成**。看到时长后可以先 **试听**。
2. 点击 **发送**，浮窗进入等待确认状态。此时还没有开始录音。
3. 在 60 秒内切到微信，核对聊天对象，**点击聊天输入框，再按一下 F8**。如果改变主意，可以在等待时取消。
4. 等待播放完毕。应用会自动按住并释放右 Alt，期间请勿切换窗口或手动按录音键。最后在微信中检查语音气泡。

> TextToMic 不会识别当前窗口、输入框或聊天对象。请确认光标在正确的聊天输入框中再按 F8。录音中断时，微信仍可能发出不完整的语音。

录音流程正常结束后，浮窗会清空文字和音频。请在微信中确认是否送达。取消等待、超时或发送异常时会保留内容。修改文字、服务、音色或语速后需要重新生成。

## 快捷键与浮窗

| 操作 | 效果 |
| --- | --- |
| Ctrl + Enter | 未生成时生成语音，已生成且可发送时进入等待确认 |
| F8 | 仅在等待确认期间生效。被占用时，可在设置中换成 F9 或 Ctrl + Shift + V 等组合键 |
| Esc 或 × | 空闲时隐藏浮窗。点击托盘图标重新打开，右键可进入设置或退出 |
| 拖动底栏空白处 | 移动置顶浮窗 |

## 常见问题

- **能试听，微信却没有声音？** 检查两端设备是否选反，确认微信输入框已激活。设备重装后请重新选择并保存。
- **开头或结尾缺字？** 分别调大启动延迟或结束延迟，默认各 300 毫秒。
- **可以试听，不能发送？** 检查是否已选择发送设备。默认时长上限为 55 秒，可缩短文字、提高语速或调整上限。微信本身也可能限制时长。
- **切回真人通话怎么做？** 把微信麦克风改回自己的麦克风。其他使用 CABLE Output 的通话也可能收到合成声音。

## 隐私与设置

TextToMic 不读取聊天记录，不更改 Windows 默认音频设备，也不在磁盘上保存输入文字和合成音频。Windows 离线语音不可用时不会自动切换到在线服务。设置保存在 `%LOCALAPPDATA%\TextToMic\settings.json`。
