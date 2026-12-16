# 音量卫士 / VolumeGuard

> 一个给 Windows 用的**最大音量限制**工具：把每个音频设备的系统音量钳制在你自己设定的上限以内，
> 防止误触音量键、拖动滑块或软件自动调高导致音量突然过大、损伤听力。
>
> A **maximum volume limiter** for Windows: it clamps each audio device's system volume to the cap you set,
> so accidental volume-key presses, slider drags or apps raising the volume cannot suddenly blow up the sound and hurt your ears.

> 当前版本 / Current version: **v0.6.2**

## 功能 / Features

- **按设备独立设上限 / Per-device volume caps**：每个设备单独设置上限（新设备默认 10%，可调；扬声器默认 60%）。
  Every device has its own cap (new devices default to 10%, adjustable; speakers default to 60%).
- **音量列直接改音量 / Edit volume directly**：不用先切换设备，就能直接调整任意设备的系统音量。
  Change any device's system volume directly, without switching to it first.
- **切换默认输出设备 / Switch default output**：设备列表里点单选钮即可切换当前输出设备。
  Click the radio button in the device list to switch the current output device.
- **音量超过上限自动拉回 / Auto clamp**：音量超过该设备上限时立刻写回上限值。
  Volume above the device cap is immediately written back to the cap.
- **设备插拔重夹 / Re-clamp on device change**：新插入设备 1–2 秒内自动套用上限。
  Newly connected devices get the cap applied within 1–2 seconds.
- **暂停保护 / Pause protection**：时/分/秒自定义（最长 23:59:59）、倒计时、暂停/继续/取消、永久暂停。
  Custom h/m/s (up to 23:59:59), countdown, pause/resume/cancel, or pause forever.
- **开机自启 / Auto start**：开关 + 后台启动 / 前台启动二选一（后台启动不弹窗、不占任务栏）。
  A switch plus "Start in background" / "Start with window" (background mode shows no window and no taskbar button).
- **关闭行为 / Close behavior**：点 X 最小化到任务栏，或隐藏到托盘。
  Clicking X minimizes to the taskbar, or hides to the tray.
- **全局热键 / Global hotkey**：默认 `Ctrl+Alt+V` 唤出窗口，可自定义或关闭。
  `Ctrl+Alt+V` by default to show the window; customizable or disableable.
- **独占模式检测 / Exclusive-mode detection**：检测到其他应用以独占模式占用设备时状态栏提示"保护可能失效"。
  When another app holds a device in exclusive mode, the status bar warns that protection may not work.
- **中英双语界面 / Bilingual UI**：界面内嵌中英双语，无切换按钮。
  Chinese/English shown inline, no toggle button.
- **向作者反馈 / Feedback to author**：生成诊断报告（在桌面，关闭窗口后自动删除），通过 GitHub Issues 或网页邮箱发给作者；不依赖邮箱授权码。
  Generate a diagnostics report (on the desktop, auto-deleted when the window closes) and send it to the author via GitHub Issues or web mail; no mail auth code needed.
- **单实例 / Single instance**：重复启动会唤出已有窗口。
  Launching again brings up the existing window.

## 下载与运行（绿色版）/ Download and run (portable)

1. 到 [Releases](../../releases) 下载 `VolumeGuard-vX.Y.Z.zip` 并解压到任意目录。
   Download `VolumeGuard-vX.Y.Z.zip` from [Releases](../../releases) and extract it anywhere.
2. 双击 `CreateShortcuts.bat`：桌面和开始菜单会出现「音量卫士」快捷方式。
   Double-click `CreateShortcuts.bat` to create desktop and Start Menu shortcuts.
3. 以后从桌面图标或开始菜单启动。
   Launch from the desktop icon or Start Menu from then on.

> 绿色版，无需安装。也可以直接双击 `VolumeGuard.exe` 运行。
> Portable — no installation needed. You can also run `VolumeGuard.exe` directly.

## 系统要求 / Requirements

- Windows 10 / 11（64 位）/ Windows 10 / 11 (64-bit)
- .NET Framework 4.8（Windows 10/11 自带，无需单独安装）/ .NET Framework 4.8 (built into Windows 10/11)

## 使用说明 / Usage

- 界面可设置每个设备的上限，并直接调整设备音量。
  Set each device's cap and adjust device volume directly from the window.
- 点右上角 X：默认最小化到任务栏；勾选「隐藏到托盘」后隐藏到托盘。
  Clicking X minimizes to the taskbar by default; tick "Hide to tray" to hide to the tray.
- 热键默认 `Ctrl+Alt+V`，可在界面里修改或关闭。
  Default hotkey is `Ctrl+Alt+V`; change or disable it in the window.
- 暂停保护：设置时/分/秒后点「开始」；可暂停/继续/取消，或永久暂停。
  Pause protection: set h/m/s and press Start; pause/resume/cancel, or pause forever.
- 退出：点窗口里的「退出程序」按钮。
  Exit: click the "Exit" button in the window.

## 已知限制 / Known limitations

- 只覆盖 **共享模式** 的音频。独占模式（WASAPI Exclusive）和 ASIO 应用不受控，检测到时会提示。
  Only **shared-mode** audio is covered. Exclusive-mode (WASAPI Exclusive) and ASIO apps are not affected and a notice is shown.
- 耳机线控、音箱旋钮、部分蓝牙耳机的本地音量在 Windows 音量之外，软件管不到。
  Headphone inline controls, speaker knobs and some Bluetooth devices' local volume are outside Windows control.
- 未签名 exe 首次运行可能被 SmartScreen 提示：点「更多信息 → 仍要运行」。
  The unsigned exe may trigger SmartScreen: click "More info → Run anyway".
- 托盘图标在部分电脑上可能不显示，此时用「最小化到任务栏 + 热键」唤出。
  The tray icon may not show on some PCs; use "minimize to taskbar + hotkey" instead.
- 开机自启写在「当前用户启动文件夹」；若安全软件拦截，需在安全软件里放行本程序。
  Auto start uses the current user's Startup folder; allow the app in security software if it is blocked.
- 「向作者反馈」的诊断报告生成在桌面，关闭反馈窗口后自动删除；通过 GitHub Issues 或网页邮箱发送。
  Feedback reports are generated on the desktop and auto-deleted when the window closes; send them via GitHub Issues or web mail.

## 构建 / Build

需要 [.NET SDK 8](https://dotnet.microsoft.com/download/dotnet)：
Requires [.NET SDK 8](https://dotnet.microsoft.com/download/dotnet):

```powershell
.\build.ps1
```

产物在 `dist\VolumeGuard\VolumeGuard.exe`。加 `-SkipTests` 可跳过单元测试。
Output goes to `dist\VolumeGuard\VolumeGuard.exe`. Pass `-SkipTests` to skip unit tests.

## 项目结构 / Project layout

```
volume-guard/
├─ src/
│  ├─ VolumeGuard.App/      WinForms 主程序（窗口、托盘、热键、自启、反馈）
│  │                        WinForms app (window, tray, hotkey, auto start, feedback)
│  ├─ VolumeGuard.Core/     纯逻辑（配置、上限策略、日志），可单测
│  │                        Pure logic (settings, cap policy, logging), unit-testable
│  └─ VolumeGuard.Audio/    Windows 音频接口封装（NAudio）
│                           Windows audio wrapper (NAudio)
├─ tests/
│  └─ VolumeGuard.Tests/    xUnit 单元测试 / xUnit tests
├─ docs/                    需求、进度、验收清单等 / requirements, progress, checklists
├─ installer/               NSIS 安装脚本 / NSIS install script
├─ assets/                  图标等资源 / icons and assets
├─ build.ps1                一键构建 / one-shot build
└─ VolumeGuard.sln
```

## 许可 / License

[MIT](LICENSE)
