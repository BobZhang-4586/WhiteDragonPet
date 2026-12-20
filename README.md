# White Dragon Pet · 小白

A Windows desktop companion with a Chinese interface. 小白 climbs over the taskbar, wanders while Codex is closed, rests at her desk between tasks and types when work is underway. The desktop app runs locally and can show task progress, pinned conversations, unread completions, Dot notifications and remaining usage.

## 快速开始 · Windows x64

Windows 10 / 11 64 位，需要 .NET Framework 4.8。下载并完整解压 `WhiteDragonPet-Windows-x64.zip`，双击 `WhiteDragonPet.exe` 即可使用。程序未签名，请核对来源。源码包需要自行编译。

双击小白或托盘头像，打开「连接诊断」。如果识别不到任务，请选择本机 Codex 数据目录（通常是 `.codex`）或其中的 `sessions`，然后运行一条本地任务。仅使用命令行时，请开启「无桌面窗口时跟随本地任务」。不需要提供密钥。

## v1.1.2

- 修复部分较长的 Codex 完成记录被漏读，导致已结束的任务仍显示为运行中的问题。兼容含 `ordinal` 字段的新格式和旧格式。
- 切换对话后，即使任务数量和阶段相同，小白也会在检测到切换时刷新主气泡。

希望主气泡优先跟随当前对话时，双击小白进入「任务气泡」，开启「跟随当前对话」，关闭「优先显示运行中的置顶对话」。其他运行中的任务仍可悬停查看。升级不会替你更改这两个开关。

升级时请先从托盘退出旧版，再替换原位置的 `WhiteDragonPet.exe`。偏好和位置会沿用。若更换目录，请先从旧版关闭登录启动，再在新版中重新开启。

## v1.1.1

- 打开 Codex 后，小白会自动查找本地会话。可识别数据根目录和直接指向 `sessions` 的路径。如果自定义环境目录失效，又找到了可能属于其他账号的默认目录，小白会先询问。
- 选择「不读，罢工！」后，小白保持站立，重启、恢复默认或导入配置都不会恢复读取。在「连接诊断」里选择目录或恢复自动识别即可复工。
- 在「桌面偏好」里导出、导入本地 JSON 配置。默认不导出本机目录。路径可能含有用户名，分享时请不要附带。导入会保留本机位置和登录启动设置，忽略失效路径并重新识别。文件不含任务记录、额度数据或读取许可。
- 小白没有数据上传或遥测接口。如需让导出的文件只留在本机，请选择其他软件不会自动同步的文件夹。

## v1.1.0

本版统一了站姿和坐姿的角色比例与配色，调整了眨眼、托腮、歪头笑、手机消息、伸懒腰和拖拽落座等动作。初次使用或恢复默认时采用经典气泡和微软雅黑。

## Build from source

Use 64-bit Windows 10 or 11 with .NET Framework 4.8 and Windows PowerShell 5.1 or PowerShell 7. Extract the whole project into a writable directory. Open PowerShell there and run

```powershell
.\build.ps1
.\WhiteDragonPet.exe
```

The build uses the .NET Framework C# compiler under the Windows directory and requires no package download. The build embeds the 84 finished four-frame PNG strips under [character/strips](character/strips/) and compiles the Windows app. The [animation](animation/) folder contains pose mappings, timelines, clips and transitions. [PoseRenderer](rendering/PoseRenderer.cs) renders the character and furniture. Choose a new output name with `-OutputName` if a previous build exists.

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
