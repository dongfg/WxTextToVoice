# TextToMic 开发指南

安装和日常使用见 [README](README.md)。项目为单个 Windows x64 WPF 应用，使用 .NET 10 SDK。运行和调试语音合成不需要 VB-CABLE，验证发送链路需要安装驱动并配置目标应用。

## 代码入口

| 文件 | 职责 |
| --- | --- |
| [MainWindow.xaml.cs](MainWindow.xaml.cs) | 管理浮窗、生成结果、试听、等待确认和录音状态，输入或合成选项变化时使音频失效。 |
| [SettingsWindow.xaml.cs](SettingsWindow.xaml.cs) | 校验语音、音频和录音设置，使用未保存的选项试听。 |
| [ITtsProvider.cs](ITtsProvider.cs) | 定义合成接口。新服务应返回完整 PCM 和音频格式，在主窗口的服务列表注册。 |
| [EdgeTtsProvider.cs](EdgeTtsProvider.cs) 和 [LocalTts.cs](LocalTts.cs) | 分别实现 Edge 在线合成和 Windows 本机合成。离线服务不可用时不得自动上传文本。 |
| [OpenAiTtsProvider.cs](OpenAiTtsProvider.cs) | 请求 OpenAI 兼容接口。自定义音色取自 `tts.openAi.voice`，`tts.voice` 保留给内置服务。 |
| [AudioService.cs](AudioService.cs) | 用 NAudio 枚举播放设备，按设备 ID 通过 WASAPI 播放，处理录音延迟、进度及清理。 |
| [ConfirmShortcut.cs](ConfirmShortcut.cs) 和 [Keyboard.cs](Keyboard.cs) | 等待确认期间临时注册快捷键，确认后使用 SendInput 按下录音键并逆序释放。 |
| [AppSettings.cs](AppSettings.cs) | 用 System.Text.Json 读写本地设置。 |

## 配置约束

- 设备按 ID 保存。播放与试听各自选择输出端点，设备离线时不回退到系统默认设备。
- 确认键支持 F1–F11，或用 CTRL、SHIFT、ALT、WIN 搭配字母或数字。只在等待确认的 60 秒内注册。
- 录音键默认 `RALT`，可用 `+` 组合 1 至 4 个不同的键。支持 RALT、ALT、CTRL、SHIFT、LWIN、RWIN、SPACE 和 A–Z。按配置顺序按下，逆序释放。
- 语速范围为 0.5–2.0 倍，启动和结束延迟各为 0–5000 毫秒，时长上限为 1–600 秒。

## 验证要点

- 在设置中切换服务、音色和语速，检查试听设备与发送设备互相独立。
- 检查自定义服务的模型和音色列表读取 `data[].id`。音色名称与 ID 不同时，确认请求使用 ID。单个列表返回 404 时，另一个列表应正常加载，手填值应保留。
- 自定义服务分别测试空 Token 和带 Token 的请求，确认修改地址会清空密钥。检查未保存配置的试听、保存后重启、HTTP 401、空响应及取消合成。
- 生成后修改文本，确认旧音频失效。超过时长限制时应允许试听、禁止发送。
- 取消等待或等待超时后，检查快捷键已注销，文本和音频仍在。录音结束后应释放模拟按键。
- 在文件传输助手中人工验证语音气泡及首尾完整性。应用不检查目标窗口或送达状态，不要把按键释放当作消息回执。

## 本地构建与打包

Windows 10 2004 或更高版本，x64、.NET 10 SDK、WPF。项目使用 NAudio.Wasapi 和 NAudio.WinMM。托盘图标使用 Windows 桌面框架内置的 NotifyIcon。开发机可在 PowerShell 中运行以下命令。

```powershell
$dotnet = "$env:LOCALAPPDATA\TextToMic\sdk\dotnet.exe"
if (!(Test-Path $dotnet)) { $dotnet = "dotnet" }
& $dotnet build -c Release
& $dotnet run
.\Publish.ps1
```

Publish.ps1 在 bin/releases/版本号 下生成两个 ZIP。手动运行脚本时可用 `-Version 26.12.1` 指定版本，省略时默认使用本月序号 1。本地打包不会发布到 GitHub。分发时直接提供 ZIP，用户解压后运行 TextToMic.exe 即可。VB-CABLE 驱动仍需单独安装。

建议使用 PowerShell 7.2 或更高版本打包，以启用 ZIP 的 `SmallestSize` 压缩级别。旧环境回退到 `Optimal`。两个包都需要 Windows 语音合成使用的 `Microsoft.Windows.SDK.NET.dll` 和 `WinRT.Runtime.dll`。

## 手动发布

在 GitHub 的 Actions 页面选择 **Publish Windows release → Run workflow**，选择 master 或需要发布的分支后确认。提交和标签推送不会自动发布。工作流使用仓库自带的 GITHUB_TOKEN 创建 Release 并上传两个 Windows x64 包。

- **self-contained** 内置 .NET 10 桌面运行时。
- **framework-dependent** 使用系统安装的 .NET 10 桌面运行时。缺少时 Windows 应用宿主会提示下载。也可以手动安装 [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0)。

自包含版仅附带简体中文卫星资源，依赖系统运行时的版本使用本机运行时资源。

版本号按北京时间计算，格式为 YY.MM.Index。当月首次为 1，之后取当月已发布版本的最大序号加 1。例如 26.12.1、26.12.2、27.01.1。草稿不计入，发布任务串行执行。

## 第三方代码

[AtmoOmen/EdgeTTS](https://github.com/AtmoOmen/EdgeTTS/tree/77733c6cd06515aebcce377ffbe8946016b36638/Network) 的三个网络客户端文件位于 ThirdParty/EdgeTTS，随发布包保留 [MIT 许可证](ThirdParty/EdgeTTS/LICENSE)。
