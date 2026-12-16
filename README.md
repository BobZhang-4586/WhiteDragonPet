# White Dragon Pet · 小白

A Windows desktop companion with a Chinese interface. 小白 climbs over the taskbar, wanders while Codex is closed, rests at her desk between tasks and types when work is underway. The desktop app runs locally and can show task progress, pinned conversations, unread completions, Dot notifications and remaining usage.

## 快速开始 · Windows x64

Windows 10 / 11 64 位，需要 .NET Framework 4.8。下载并完整解压 `WhiteDragonPet-Windows-x64.zip`，双击 `WhiteDragonPet.exe` 即可使用。程序未签名，请核对来源。源码包需要自行编译。

双击小白或托盘头像，打开「连接诊断」。如果识别不到任务，请选择本机 Codex 数据目录（通常是 `.codex`）或其中的 `sessions`，然后运行一条本地任务。仅使用命令行时，请开启「无桌面窗口时跟随本地任务」。不需要提供密钥。

## Build from source

Use 64-bit Windows 10 or 11 with .NET Framework 4.8 and Windows PowerShell 5.1 or PowerShell 7. Extract the whole project into a writable directory. Open PowerShell there and run

```powershell
.\build.ps1
.\WhiteDragonPet.exe
```

The build uses the .NET Framework C# compiler under the Windows directory and requires no package download. Four drawing sources turn the 25 PNG inputs in [art](art/) into 84 embedded animation strips. The seven application sources compile with those strips into one executable. Close the running pet before rebuilding the same output.

You can copy the executable alone to another compatible Windows computer. Keep the sources and artwork together to rebuild it. Position, preferences, login startup and Codex data belong to the local Windows user. If you relocate the executable, switch login startup off before moving it, then enable it again from the new location.

## Controls

- Drag the pet to move her. Release near the taskbar to dock.
- Double-click the pet or the smiling tray icon for settings. Press Escape or click × to close the panel.
- Right-click the pet or tray icon to show, hide, configure or quit.
- Hover over a task bubble for details. Scroll to see additional conversations. Hover over a usage indicator for its reset time.
- Settings include motion timing, task reactions, bubble styles, usage displays, size, docking and optional login startup. Previews use synthetic data.

## Codex detection

Double-click the pet or tray icon and open **连接诊断**. Check the window, session and usage rows separately. The pet detects a visible Codex window by process and package identity without requiring a fixed install drive. It does not launch Codex.

- **自动识别** uses the process's `CODEX_HOME` when set, otherwise `%USERPROFILE%\.codex`. Restart the pet after changing the environment. A missing or invalid override does not silently switch accounts.
- **选择目录** takes precedence. Select the local Codex data folder containing `sessions` or that `sessions` folder itself. Do not select the program installation folder. **重新检测** reloads the selected source. If there are no records yet, run a local task.
- **无桌面窗口时跟随本地任务** is off by default. Enable it for local CLI tasks that write compatible rollout files. Without a host window, pinning, current chat selection, unread marks and Dot are unavailable. Quiet jobs with no completion event may look active for up to six hours.
- The reader tolerates JSON spacing changes and reordered fields in short records. An incompatible format, missing permissions or cloud-only, WSL and remote sessions can still prevent detection. Only local Windows paths are accepted. The gray usage indicator waits for a valid report.

## Local data and privacy

No API key, cloud service or account setup is needed for the pet. The application makes no network requests. By default, with no detected Codex desktop window, it runs in leisure mode.

The local monitor checks for a visible host window. It reads local session events, titles and usage reports under the selected Codex data folder, including `sessions` and `session_index.jsonl`. It queries `.codex-global-state.sqlite` and `logs_2.sqlite` read-only for thread selection, pins, unread state and activity. Dot detection uses recent desktop logs in the local Windows app package directory. These features depend on compatible local records and can vary with the installed Codex version. A five-hour meter appears only with a valid matching Plus report.

**Screen sharing** — Task bubbles can show real conversation titles, file names and short request excerpts. Disable **展开时显示最近的请求摘要** for excerpts, disable **显示任务气泡** for the whole task display, or hide the pet from the tray. Display settings control what is visible. Hiding the pet also suspends monitoring.

The pet saves position and preferences (including any manually selected folder) in `%LOCALAPPDATA%\WhiteDragonPet.position` and `%LOCALAPPDATA%\WhiteDragonPet.preferences.json` with a possible `.bak` copy. Enabling login startup creates a per-user Startup shortcut. No conversation or account export is included in this repository.

## 版权与署名 · Copyright and attribution

小白是个人制作的非商业同人桌宠，作者不以本项目获利。角色造型参考 [ZipZipPipe](https://space.bilibili.com/4168597) 的 GPT 白龙娘。项目使用了 AI 生成的图像，并为桌宠重新制作了动作帧。

原角色和原画的相关权利归各自权利人所有。维护者尚未确认原作者的二创说明是否涵盖在公开仓库中分发整套动作素材及内嵌素材的程序。本声明不授予第三方素材或标识的使用许可，也不为源代码指定开源许可证。

本项目独立开发，与原作者和 OpenAI 均无官方关联，未获其背书。OpenAI、ChatGPT、Codex、Dot 及相关标识的权利归各自权利人所有。有关标识使用，请参阅 [OpenAI 品牌指南](https://openai.com/brand/)。

White Dragon Pet is an independent, non-commercial fan project inspired by ZipZipPipe’s GPT white dragon girl. The animation frames incorporate AI-generated artwork. Neither the original artist nor OpenAI sponsors or endorses this project.

The maintainer has not verified permission to redistribute the full sprite set or executables containing it. This notice grants no rights to third-party designs, artwork or marks. No open-source license has been selected for the code.
