# 初音未来桌宠 · Windows 试玩版

Windows 玩家只需下载小型安装器 **MikuDesktop-Setup.exe** 并双击。安装器会自动下载分卷、校验并解压，装好就会打开桌宠。[直接下载安装器](https://github.com/ElPsyConGari/miku-desktop-pet/releases/latest/download/MikuDesktop-Setup.exe) · [查看最新版](https://github.com/ElPsyConGari/miku-desktop-pet/releases/latest)

右键点初音打开菜单。播放页有两首原创演示曲，小游戏页有钢琴和四方向跳舞机。安装后可以离线使用，包括本地聊天。如果已经拿到本地完整 ZIP，全部解压后双击「启动初音桌宠.exe」也可以玩。Built with Llama.

## 重建程序

准备 Windows x64、Python 3、PowerShell 7、.NET SDK 和 .NET Framework 4.8 开发工具包。下载上游官方发行附件 `Public.Release.X3.3.0-HOTFIX-1.zip`。在本源码的根目录运行下列命令。引号内填写下载位置。[Mate Engine 官方发行版](https://github.com/shinyflvre/Mate-Engine/releases/tag/Public-Release-X3.3.0)

```powershell
pwsh -NoProfile -File trial/build_from_public_source.ps1 -UpstreamZip "D:\Downloads\Public.Release.X3.3.0-HOTFIX-1.zip"
```

脚本校验发行包、读取 Unity 引用、运行 C# 构建及校验，然后在 `trial/build/runtime` 输出桌宠启动器、曲包导入器和四个程序集。编译程序只需上游官方依赖包与本仓库源码。若需将新编译的程序放回试玩包，两个 EXE 放在试玩版根目录，四个 DLL 放在 `MateEngine/MateEngineX_Data/Managed`。建议使用新解压的试玩版作为目标。

## 源码与素材

- `tools/` 和 `qa/` 包括桌宠运行时、构建脚本、程序集链接程序以及随运行时编译的检查程序。`tools/trial/` 包括 Windows 启动器和首次使用时的配置逻辑。
- `trial/src/` 包括曲包导入器和运行时的曲库选择。`trial/build_player.py` 从工作版本生成实际发布的 C#。`trial/build/code/` 随附本次编译所用的 C# 快照，可直接核对。
- `trial/installer/` 包括 Windows 安装器、构建脚本和本地传输测试。安装器从同一个 GitHub Release 获取分卷、校验并安装。
- `trial/build_demo_music.py` 和 `trial/build_demo_dances.py` 生成两首演示曲、琴谱、琴键音色和舞蹈。运行音乐脚本需要 NumPy 和 ffmpeg，动作脚本使用公开版 VRM 的静态骨骼尺寸。可将试玩包内的 VRM 路径传给 `--avatar`。公开版台词和中译位于 `tools/trial/make_public_assets.py`。制作使用 `tools/speech-python` 中安装的 pyopenjtalk-plus 0.4.1.post10 及 HTS Voice Mei。用 `--input-avatar-dir` 指向解压试玩包的 `avatar`，用 `--input-audio-dir` 指向其 `MateEngine/MateEngineX_Data/StreamingAssets/YYBAudio`，可以直接重建配音与公开模型。
- `upstream/MateEngine/` 附有本版使用的上游角色与交互主程序、LLMUnity 运行时 C# 和包清单。完整 Unity 项目、相关插件与原始资产可从同一提交取得。[固定上游源码](https://github.com/shinyflvre/Mate-Engine/tree/fb33b3e5f8636365c2dec48f88626394cf4bb33c)
- 上游归档 SHA-256 为 `be7f41f0882dba35afe46d508d20d6d73bc188dc5884d7a5287cf956287a360c`。
- 玩家可将已有且适合个人使用的兼容曲包导入自己的电脑。商业录音、来源受限的舞步以及个人版声线均由各自权利人保有权利。

## 借物与许可

本项目依照上游 MateEngine Pro License v2.1 发布。角色为 Crypton Future Media, INC. 的初音未来，模型由三目YYB／YYB 制作，公开试玩日语配音使用 MMDAgent 的 Mei。随附许可与借物说明分别记载程序、模型、角色、语音和第三方依赖的条款。模型保留自己的使用条件。[原引擎许可](LICENSE.md) · [项目借物说明](trial/credits/public/借物与制作.txt) · [YYB 原模型](https://bowlroll.net/file/52777)
