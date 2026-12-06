# 初音未来桌宠

一个以初音未来为主角的非官方 Windows 桌宠，基于 Mate Engine 制作，使用三目YYB 的双马尾模型。

**[下载 Windows 试玩版（双击安装）](https://github.com/ElPsyConGari/miku-desktop-pet/releases/latest/download/MikuDesktop-Setup.exe)** · [所有版本](https://github.com/ElPsyConGari/miku-desktop-pet/releases)

把鼠标移到初音身边，她会转头看你。按住头顶来回摸一摸，她会用日语回应，旁边会冒出中文气泡。给她一根葱，她会甩起来；换上吉他，你可以自己弹；递给她两根应援棒，可以用 1、2、3、4 切换她的应援动作。

### 怎么玩

1. 在 64 位 Windows 10 或 11 上，下载上面的 **MikuDesktop-Setup.exe**（约 **147 MB**），双击后点 **安装并启动**。角色、道具和互动语音都在这一个文件里，发给朋友也能直接离线安装。安装时请预留 **600 MB** 空间，之后从桌面快捷方式就能打开。
2. **右键点初音**打开菜单。点礼物，把道具拖给她。点动作面板里的床，可以让她躺下休息。
3. 给她吉他后，关掉面板，用同一排的 **A S D F G H J** 弹七个音。喜欢钢琴或八音盒，可以点手柄图标，选钢琴自由弹。

**关于歌曲**　公开试玩版的歌单初始为空。自由弹琴和日常互动随时能玩。已经有配套五首曲包的玩家可以导入自己的 `.mikupack`，看初音跳舞、跟谱练琴或玩四方向跳舞机。

**关于聊天**　从 v0.1.1 起，安装包已移除 AI 聊天模型和推理后端，安装或启动时都不会下载模型。点开对话框，可以试着跟初音说「你好」「谢谢」或「晚安」，她会用预设短句回应。摸头、送礼时仍能听到日语台词，气泡里会显示中文。

以前玩过 v0.1.0 的话，请从上面的链接下载新版安装器。想腾出空间，可以先退出旧版。通过安装器安装的旧程序放在 `%LOCALAPPDATA%\Programs\MikuDesktopTrial` 下，文件夹名以 `v0.1.0-` 开头，可以单独删除。试玩版设置和已导入的曲包保存在 `%LOCALAPPDATA%\YYB-Miku-Desktop-Trial`。

<details>
<summary>曲包、源码与署名</summary>

### 已有个人曲包

退出桌宠，在程序目录双击「导入曲包.exe」，选择配套的五首 `.mikupack` 文件，再启动桌宠。从右键菜单打开播放页，就能选择《把你给 Miku Miku 掉♪》《不为人知的鹅妈妈歌谣》《千本樱》《蜘蛛丝》和《罗密欧与辛德瑞拉》。钢琴的跟练与合奏使用曲包里的《拼凑的断音》琴谱。

### 从哪里读起

| 想了解的部分 | 源码 |
| --- | --- |
| 视线、触碰与桌面动作 | [视线跟随](tools/NearbyGaze.cs) · [部位互动](tools/BodyTouch.cs) |
| 弹吉他和玩跳舞机 | [七键吉他](tools/PetGuitar.cs) · [四方向跳舞机](tools/PetDancePad.cs) |
| 钢琴与八音盒的单音 | [乐器采样](trial/build_instrument_samples.py) · [自由演奏](tools/PetPiano.cs) |
| 安装和实机测试 | [Windows 安装器](trial/installer/Setup.cs) · [播放器测试](trial/run_trial_smoke.py) |

### 在 Windows 上编译

准备 Python 3、PowerShell 7、.NET SDK 和 .NET Framework 4.8 开发工具包，从 Mate Engine 的官方发布页取得 `Public.Release.X3.3.0-HOTFIX-1.zip`，在仓库根目录执行下面的命令，将示例路径换为下载位置。[上游发行页](https://github.com/shinyflvre/Mate-Engine/releases/tag/Public-Release-X3.3.0)

```powershell
pwsh -NoProfile -File trial/build_from_public_source.ps1 -UpstreamZip "D:\Downloads\Public.Release.X3.3.0-HOTFIX-1.zip"
```

脚本校验上游包，编译运行时和 Windows 启动器，产物位于 `trial/build/runtime`。试玩版实际编译所用的 C# 位于 `trial/build/code`。本仓库还附有对应的上游 C# 源码和包清单。[固定上游版本](https://github.com/shinyflvre/Mate-Engine/tree/fb33b3e5f8636365c2dec48f88626394cf4bb33c)

### 项目与署名

初音未来的角色权利归 Crypton Future Media, INC. 所有。三目YYB 制作了原模型，Shiny（Johnson Jason）及贡献者开发了 Mate Engine。公开试玩版的日语录音使用 MMDAgent 的 Mei 声线。桌宠制作组完成角色转换、桌面互动、礼物、乐器音色和音乐小游戏。[YYB 原模型](https://bowlroll.net/file/52777) · [借物与制作](trial/credits/public/借物与制作.txt) · [引擎许可](LICENSE.md)

</details>
