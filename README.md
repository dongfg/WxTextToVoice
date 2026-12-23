# TextToMic

Windows x64 桌面工具。将文字合成为语音，经指定的 WASAPI 设备播放，再由目标应用通过虚拟麦克风录制。应用只模拟键盘输入，不读取聊天内容，不更改 Windows 默认音频设备。

## 首次运行

1. 安装 [VB-CABLE](https://vb-audio.com/Cable/)，确认 Windows 中可以看到播放端 CABLE Input 和录音端 CABLE Output。驱动安装后若设备未刷新，请重开微信，必要时重启 Windows。
2. 将微信麦克风设为 **CABLE Output (VB-Audio Virtual Cable)**，确认手动长按右 Alt 能录制语音、松开能发送。注意 Ctrl + Win 在本机用于语音转文字。
3. 从 GitHub Releases 下载一个 Windows x64 压缩包，完整解压后运行 `TextToMic.exe`。自包含版无需安装运行时。
4. 打开设置，发送设备选择 **CABLE Input (VB-Audio Virtual Cable)**，注意区别 CABLE In 16ch。试听设备选择扬声器或耳机。保存后两者独立使用。
5. 建议先在文件传输助手测试。关闭其他使用虚拟麦克风的通话，避免它们同时收到语音。

## 选择语音服务

点击浮窗左下角的齿轮，在设置里选择语音服务、音色和语速。可以编辑示例文字并点击“试听”，使用当前选项和试听设备测试，无需先保存。两种服务都支持调速，不需要安装 Python、启动后台服务或申请密钥。

| 服务 | 连接方式 | 适用场景 |
| --- | --- | --- |
| Edge TTS | 在线 | 默认服务，提供多种普通话、粤语和英语音色。文字会发送给微软，非正式接口可能受网络或服务变更影响。 |
| Windows | 离线 | 使用 Windows 已安装的语音。音色名称后显示语言，例如 en-US。 |

若没有可用音色或缺少中文音色，请在 Windows **设置 → 时间和语言 → 语音 → 管理语音 → 添加语音** 中安装所需语言，完成后重启本应用。参见[微软语音安装说明](https://support.microsoft.com/zh-cn/accessibility/windows/narrator/appendix-a-supported-languages-and-voices)。离线服务不会自动切换到在线服务。

## 生成和发送

1. 主窗口默认置顶。拖动底栏空白处可移动窗口。程序不注册常驻唤起键，也不自动寻找或切换聊天窗口。
2. 输入文字，点击 **生成**。生成完成后可以 **试听** 或点击 **发送**。Ctrl + Enter 在未生成时只生成，已生成时进入等待确认。修改文字、服务、音色或语速会清除旧音频。
3. 点击发送后，按浮窗提示在 60 秒内手动切到微信，确认聊天对象，点击输入框，按下并松开 **F8**（或你设置的确认发送键）。等待时可以点击取消。超时后不会开始录音。
4. 应用自动按住右 Alt，等待 300 毫秒，向发送设备播放音频，结束后再等 300 毫秒释放按键。录音流程正常结束后自动清空文字和音频。试听、取消、超时或发送异常时保留两者。请自行核实微信语音气泡和内容。

**桌面版不检查当前应用、窗口或输入焦点。** 请确认微信输入框已激活后再按确认键，录音期间不要切换窗口。松开录音键可能立即发送，录音中断也可能发送残缺语音。

### 托盘与快捷键

- 空闲时按 Esc 或点击 × 隐藏浮窗，点击托盘图标重新打开。右键托盘菜单可打开窗口、设置或退出。
- 在设置中分别配置确认发送键和长按录音键。确认键仅等待发送时临时注册，支持 F1–F11 或 CTRL、SHIFT、ALT、WIN 配合一个字母或数字，例如 CTRL + SHIFT + V。按键被占用时请更换。确认、取消或超时后自动注销。
- 录音键由程序按下和释放，请勿手动长按。默认时长上限 55 秒，超长仅可试听。开头或结尾缺字时可分别增大启动或结束延迟。

## 配置与隐私

设置保存到 `%LOCALAPPDATA%\TextToMic\settings.json`，使用设备 ID。设备重装或离线后请重新打开设置选择设备。语音服务、音色与语速在设置中统一修改。

录音键默认 RALT。可用 + 按顺序组合 1 至 4 个键，支持 RALT、ALT、CTRL、SHIFT、LWIN、RWIN、SPACE 和 A–Z。释放顺序与按下相反。前后延迟各 0–5000 毫秒，最大语音时长 1–600 秒，目标应用可能另有限制。

应用不把输入文字和合成音频保存到磁盘。可通过实现 `ITtsProvider` 更换服务，接口返回完整 PCM 音频和格式。

## 手动发布

在 GitHub 的 Actions 页面选择 **Publish Windows release → Run workflow**，选择 master 或需要发布的分支后确认。提交和标签推送不会自动发布。工作流使用仓库自带的 GITHUB_TOKEN 创建 Release 并上传两个 Windows x64 包。

- **self-contained** 内置 .NET 10 桌面运行时。
- **framework-dependent** 使用系统安装的 .NET 10 桌面运行时。缺少时 Windows 应用宿主会提示下载。也可以手动安装 [.NET 10 Desktop Runtime x64](https://dotnet.microsoft.com/download/dotnet/10.0)。

自包含版仅附带简体中文卫星资源，依赖系统运行时的版本使用本机运行时资源。

版本号按北京时间计算，格式为 YY.MM.Index。当月首次为 1，之后取当月已发布版本的最大序号加 1。例如 26.12.1、26.12.2、27.01.1。草稿不计入，发布任务串行执行。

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

[阶段一 WAV 验证程序](Phase1/README.md) 使用同一项目，构建时增加 `-p:Probe=true`。

## 第三方代码

[AtmoOmen/EdgeTTS](https://github.com/AtmoOmen/EdgeTTS/tree/77733c6cd06515aebcce377ffbe8946016b36638/Network) 的三个网络客户端文件位于 ThirdParty/EdgeTTS，随发布包保留 [MIT 许可证](ThirdParty/EdgeTTS/LICENSE)。
