# TextToMic 阶段一

Windows x64 控制台验证程序。只播放本地 WAV，按需模拟 右 Alt。不会识别微信、聊天对象或送达状态，不更改系统默认设备。暂未开发 WPF 和在线合成。

## 准备

1. 自行安装 [VB-CABLE](https://vb-audio.com/Cable/)，按安装程序提示完成驱动安装。
2. 在微信中将麦克风选为 CABLE Output (VB-Audio Virtual Cable)，确认长按 右 Alt 录音、松开发送已启用。若设备未刷新，先尝试重开微信。
3. 程序播放到 CABLE Input (VB-Audio Virtual Cable)。注意区别 CABLE In 16ch。测试前检查系统默认播放设备是否仍为扬声器或耳机，避免其他声音进入录音。关闭使用该虚拟麦克风的其他通话。
4. 打开文件传输助手或专用测试聊天，确保微信和终端以相同权限运行。松键可能直接发送，请先确认会话。

## 运行

从项目根目录打开 PowerShell。已发布的版本无需另装 .NET。保留 bin\test 目录内的配套文件。

```powershell
.\bin\test\TextToMic.exe list
.\bin\test\TextToMic.exe play 3
.\bin\test\TextToMic.exe record 3
```

每次以 list 为准，3 仅为示例。也可以把编号替换为加引号的完整设备 ID。play 只播放，选普通扬声器可以试听。默认使用随程序提供的 sample.wav，由 Windows 本地语音生成。

record 模式核对设备后输入 yes（不区分大小写）回车。看到“正在等待 F8”后，在 60 秒内切换到测试聊天，按下并松开 F8。F8 会传给前台程序，请避免快捷键冲突。保持该窗口和聊天不变，等待约 10 秒。程序只核对窗口句柄，无法发现同一窗口内切换聊天。等待时可以在终端按 Ctrl+C 取消。录音途中切换窗口或发生错误会尝试释放按键，可能发送残缺语音。请勿强制结束进程。如按键卡住，手动按下并松开右 Alt。

自选 WAV 和前后延迟的示例

```powershell
.\bin\test\TextToMic.exe record 3 ".\sample.wav" 500 400
```

支持 16 位 PCM 单声道或双声道，录音限 55 秒。启动和结束延迟各默认 300 毫秒，可分别设置为 0 到 5000 毫秒。进度按 WAV 读取位置估算，完成以 WASAPI 播放停止事件为准。

## 微信实测清单

- 是否触发录音并出现可播放的原生语音气泡？
- 回听是否清楚听到 Start、One 到 Five 和 End？如果首尾被截断，分别增大对应延迟后复测。
- 如需测试后台快捷键，先确认微信仍选中测试聊天，再另行运行 record，将记事本空白窗口置前并按 F8。此操作仍可能发送语音。记录前台和后台结果。

## 构建与发布

使用 .NET 10 x64 SDK。若已全局安装，可把下方的 & $dotnet 换成 dotnet。本机使用独立 SDK。

```powershell
$dotnet = "$env:LOCALAPPDATA\TextToMic\sdk\dotnet.exe"
& $dotnet build -p:Probe=true -c Release
& $dotnet publish -p:Probe=true -c Release -r win-x64 --self-contained true -p:PublishSingleFile=true -o bin\test
```

