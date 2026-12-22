# TextToMic

Windows x64 桌面工具。将文字合成为语音，经指定的 WASAPI 设备播放，再由目标应用通过虚拟麦克风录制。应用只模拟键盘输入，不读取聊天内容，不更改 Windows 默认音频设备。

## 首次运行

1. 安装 [VB-CABLE](https://vb-audio.com/Cable/)，确认 Windows 中可以看到播放端 CABLE Input 和录音端 CABLE Output。驱动安装后若设备未刷新，请重开微信，必要时重启 Windows。
2. 将微信麦克风设为 **CABLE Output (VB-Audio Virtual Cable)**，确认手动长按右 Alt 能录制语音、松开能发送。注意 Ctrl + Win 在本机用于语音转文字。
3. 从 GitHub Releases 下载一个 Windows x64 压缩包，完整解压后运行 `TextToMic.exe`。自包含版无需安装运行时。
4. 打开设置，发送设备选择 **CABLE Input (VB-Audio Virtual Cable)**，注意区别 CABLE In 16ch。试听设备选择扬声器或耳机。保存后两者独立使用。
5. 建议先在文件传输助手测试。关闭其他使用虚拟麦克风的通话，避免它们同时收到语音。

## 选择语音服务

主窗口右上角可以直接切换，设置页可以保存默认服务和音色。三种服务都支持调速，不需要安装 Python、启动后台服务或申请密钥。

| 服务 | 连接方式 | 适用场景 |
| --- | --- | --- |
| Edge TTS | 在线 | 默认服务，提供多种普通话、粤语和英语音色。文字会发送给微软，非正式接口可能受网络或服务变更影响。 |
| MeloTTS | 离线 | 发布包自带一款中英双语女声。无需安装系统中文语音包。首次使用要加载模型，后续在本次运行中复用。 |
| Windows | 离线 | 使用 Windows 已安装的语音。音色名称后显示语言，例如 en-US。系统没有中文音色时，请用 MeloTTS 朗读中文。 |

离线服务不会自动切换到在线服务。MeloTTS 的取消请求在模型加载后或语句处理间隙生效，较长的句子可能需要等待。模型相关文件缺失时请完整解压发布包。

## 生成和发送

1. 让 TextToMic 保持运行，切到要发送语音的聊天，按 **Ctrl + Shift + V**。底部显示“已记录目标窗口”后即可输入。首次启动、从托盘打开或离开输入窗口后，需要从目标聊天重新唤起才能发送。
2. 输入多行文字，选择音色和语速。点击 **发送语音** 会按需生成语音并自动录制，也可按 **Ctrl + Enter** 重新生成并发送。若需先听效果，点击“生成语音”后选择“试听”。修改文字、服务、音色或语速会清除旧音频。
3. 应用会在音频完整生成、时长和设备检查通过后隐藏窗口，恢复并验证原前台窗口，长按右 Alt，等待 300 毫秒，播放音频，播放完成后再等 300 毫秒释放按键。右下角显示录音进度。请自行核对语音气泡和内容，程序无法确认消息是否送达。

应用只验证窗口句柄、进程和线程，无法判断聊天对象或识别同一窗口里的会话切换。请从正确的聊天唤起，并保持窗口不变。Windows 拒绝切换、目标窗口失效或修饰键未松开时会中止发送。录音中断仍可能发送残缺语音。

### 托盘与快捷键

- 空闲时按 Esc 或最小化可隐藏到系统托盘。单击托盘图标重新打开，右键菜单可打开窗口、设置或退出。关闭主窗口会退出程序。
- 合成和试听期间可点击取消或按 Esc。退出会取消正在运行的任务并尝试释放录音键。请勿强制终止进程，若按键卡住请手动按下并松开录音键。
- 全局唤起键和长按录音键分别配置。唤起键支持 CTRL、SHIFT、ALT、WIN 加一个字母或数字。默认组合会占用部分应用的纯文本粘贴快捷键，可在设置中更换。若新键注册失败，原注册保持有效。
- 默认时长上限 55 秒，超长可试听，不能发送，不自动拆分。若首尾缺字，分别调大启动或结束延迟。若按键无效，请检查应用权限级别、录音键配置和修饰键状态。

## 配置与隐私

设置保存到 `%LOCALAPPDATA%\TextToMic\settings.json`，使用设备 ID。设备重装或离线后请重新打开设置选择设备。主窗口调整服务、音色和语速只影响本次使用，持久化默认值在设置中修改。

录音键默认 RALT。可用 + 按顺序组合 1 至 4 个键，支持 RALT、ALT、CTRL、SHIFT、LWIN、RWIN、SPACE 和 A–Z。释放顺序与按下相反。前后延迟各 0–5000 毫秒，最大语音时长 1–600 秒，目标应用可能另有限制。

应用不把输入文字和合成音频保存到磁盘。可通过实现 `ITtsProvider` 更换服务，接口返回完整 PCM 音频和格式。

## 手动发布

在 GitHub 的 Actions 页面选择 **Publish Windows release → Run workflow**，选择 master 或需要发布的分支后确认。提交和标签推送不会自动发布。工作流使用仓库自带的 GITHUB_TOKEN 创建 Release 并上传两个 Windows x64 包。

- **self-contained** 内置 .NET 10 桌面运行时。
- **framework-dependent** 使用系统安装的 .NET 10 桌面运行时。缺少时 Windows 应用宿主会提示下载。也可以手动安装 [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0)。

两个版本均含离线模型。自包含版仅附带简体中文卫星资源，依赖系统运行时的版本使用本机运行时资源。

版本号按北京时间计算，格式为 YY.MM.Index。当月首次为 1，之后取当月已发布版本的最大序号加 1。例如 26.12.1、26.12.2、27.01.1。草稿不计入，发布任务串行执行。

## 本地构建与打包

Windows 10 2004 或更高版本，x64、.NET 10 SDK、WPF。项目使用 NAudio.Wasapi 和 NAudio.WinMM。托盘图标使用 Windows 桌面框架内置的 NotifyIcon。开发机可在 PowerShell 中运行以下命令。

```powershell
$dotnet = "$env:LOCALAPPDATA\TextToMic\sdk\dotnet.exe"
if (!(Test-Path $dotnet)) { $dotnet = "dotnet" }
.\Prepare-Models.ps1
& $dotnet build -c Release
& $dotnet run
.\Publish.ps1
```

首次从源码构建时，Prepare-Models.ps1 会将模型下载到 Models/Melo，使用 Models/Melo.sha256 校验文件。模型文件不提交到 Git。Publish.ps1 会自动执行此准备步骤，在 bin/releases/版本号 下生成两个 ZIP。手动运行脚本时可用 `-Version 26.12.1` 指定版本，省略时默认使用本月序号 1。本地打包不会发布到 GitHub。分发时直接提供 ZIP，用户解压后运行 TextToMic.exe 即可。VB-CABLE 驱动仍需单独安装。

[阶段一 WAV 验证程序](Phase1/README.md) 使用同一项目，构建时增加 `-p:Probe=true`。

## 第三方代码

[AtmoOmen/EdgeTTS](https://github.com/AtmoOmen/EdgeTTS/tree/77733c6cd06515aebcce377ffbe8946016b36638/Network) 的三个网络客户端文件位于 ThirdParty/EdgeTTS，随发布包保留 [MIT 许可证](ThirdParty/EdgeTTS/LICENSE)。

离线合成使用 [sherpa-onnx](https://github.com/k2-fsa/sherpa-onnx/tree/v2.0.4)、ONNX Runtime 和 [MeloTTS 中英文模型](https://huggingface.co/csukuangfj/vits-melo-tts-zh_en/tree/a0d5c6a264c0ef92d70d8661d8cc502d79627cd6)。发布包提供 ThirdParty/Offline 中的许可证和 Models/Melo/LICENSE。
