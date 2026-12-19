# CFG Manager · CS2 配置管理器

[![最新版本](https://img.shields.io/github/v/release/XaleidoscopiX/CFGManager?label=版本&color=167357)](https://github.com/XaleidoscopiX/CFGManager/releases/latest)
[![下载次数](https://img.shields.io/github/downloads/XaleidoscopiX/CFGManager/total?label=下载次数)](https://github.com/XaleidoscopiX/CFGManager/releases)
![Windows x64](https://img.shields.io/badge/Windows-x64-2563eb)

点键帽改绑键，按游戏分辨率预览准星，或只导入职业选手的一项设置。保存前能逐行核对改动，改错了可以从备份恢复。

**[下载最新版 EXE](https://github.com/XaleidoscopiX/CFGManager/releases/latest/download/CFGManager.exe)**　·　[绿色 ZIP 和校验文件](https://github.com/XaleidoscopiX/CFGManager/releases/latest)　·　[25 秒图文演示](https://raw.githubusercontent.com/XaleidoscopiX/CFGManager/main/docs/images/tour.mp4)　·　[中文使用说明](docs/使用说明.md)

[![CFG Manager 键位编辑界面，点击查看演示](docs/images/cover.png)](https://raw.githubusercontent.com/XaleidoscopiX/CFGManager/main/docs/images/tour.mp4)

## 第一次使用

1. **打开软件**　双击 `CFGManager.exe` 即可运行。选择 ZIP 的话，先完整解压。两种版本都无需另装 .NET。
2. **选配置**　点「＋ 添加/导入配置」→「本地发现」，勾选账号组或文件。想先试试，可以在「软件设置」打开演示模式。
3. **修改并核对**　改完后退出 CS2 和竞技平台，等 Steam 云同步完成。点「预览并保存」，核对文件和差异，再点「备份并写入」。

## 能做什么

| [键位与鼠标按键](docs/images/keyboard.png) | [准星预览](docs/images/crosshair.png) |
| --- | --- |
| ![可视化键盘](docs/images/keyboard.png) | ![准星模拟](docs/images/crosshair.png) |
| 搜索动作、手输复合指令，识别同文件别名，逐键解绑。 | 调 RGB、导入分享码，比较拉伸与黑边下的准星比例。 |
| **[我的预设](docs/images/presets.png)** | **[跑图脚本](docs/images/practice.png)** |
| ![按项对比预设](docs/images/presets.png) | ![逐行编辑脚本](docs/images/practice.png) |
| 粘贴 CFG 或选用职业选手预设，逐项对比，跨账号复用。 | 插入练习指令、调整顺序、开关注释，检查引用文件。 |

还可以调整灵敏度、画面、声音、持枪和雷达，给账号加备注，并在「冲突与兼容检查」里查找启动覆盖和旧指令。

## 常见问题

**为什么工作区是空的？** 只列出你主动加入的配置。找不到 Steam 时可手动选择文件或目录。从列表移除会保留磁盘原件。

**改完又恢复了怎么办？** 检查启动脚本、平台配置和云同步。启动脚本要单独勾选才会写入。需要撤销时，到「备份与还原」按文件和时间选择备份。

**下载时出现安全提示怎么办？** 当前版本未签名。请从本仓库的 [Releases](https://github.com/XaleidoscopiX/CFGManager/releases/latest) 下载并核对 SHA256SUMS，保留系统安全防护。GitHub 的 Source code 是源码包。

## 隐私与反馈

软件在本地编辑配置，不读游戏内存，不执行 CFG。请阅读[使用与隐私说明](docs/使用说明.md)。

[反馈故障、建议功能或报告配置兼容问题](https://github.com/XaleidoscopiX/CFGManager/issues/new/choose)。公开反馈请使用模拟样例，遮住账号、SteamID 和个人路径。安全漏洞请[私下报告](https://github.com/XaleidoscopiX/CFGManager/security/advisories/new)。

<details>
<summary>开发、兼容范围与资料来源</summary>


本项目使用 .NET 10、WPF 和 WPF UI。准星预览参考 [Valve 准星更新](https://www.counter-strike.net/newsentry/674006995886408819) 和 [CS2 参数表](https://raw.githubusercontent.com/SteamDatabase/GameTracking-CS2/master/DumpSource2/convars.txt)。旧版参数仅估算。

- 兼容 UTF-8（可带 BOM）和带 BOM 的 UTF-16。支持 LF、CRLF、CR 混排。对不支持的编码保留原始字节，禁用编辑。
- 识别引号、行注释、分号分隔的指令及嵌套分组。引号不闭合或分组结构异常时，提供行号并将文档设为只读。
- 兼容词典位于 [Compatibility.json](src/CFGManager.Core/Compatibility.json)。已知旧参数会显示中文提示，禁止直接改写。未知指令默认保留。不会自动迁移、删除或执行脚本。
- 修改以原始位置为准。保存前逐文件选择、校验、备份、替换并核对，批量失败时尝试回滚。若其他软件也修改了文件则中止覆盖，保留备份供检查。

兼容提示覆盖部分历史参数及简单绑定。复杂绑键仅作静态拆分，alias 不执行或递归展开，提示不能证明命令在特定游戏版本中的实际效果。当前解析仅针对配置常见语法，不解析 KeyValues 的条件表达式、文件包含或宏。分享码格式验证参考 [csgo-sharecode](https://github.com/akiver/csgo-sharecode) 的公开样例。

指令参考 [SteamDB CS2 指令表](https://raw.githubusercontent.com/SteamDatabase/GameTracking-CS2/master/DumpSource2/commands.txt) 和 [Valve 绑定限制说明](https://store.steampowered.com/news/posts/?appids=730&enddate=1724103958&feed=steam_community_announcements)。选手数值来自 [ProSettings](https://prosettings.net/games/cs2/)，核对时间为 2026-12-19，来源链接和日期见预设页。

## 开发与验证

使用 .NET 10 SDK，在仓库根目录运行以下命令。

```powershell
.\tools\Test.ps1
```

脚本优先使用项目内的 `.tools\sdk10`，否则使用系统 SDK。首次运行按锁文件还原依赖。之后可用 `.\tools\Test.ps1 -NoRestore` 离线复测。

桌面测试入口仅在指定 `SmokeBuild=true` 时编译，使用独立演示账号在 artifacts 下生成页面截图和验证日志。

```powershell
dotnet build src/CFGManager.Desktop -c Release -m:1 -p:SmokeBuild=true -o artifacts/smoke
.\artifacts\smoke\CFGManager.exe
```

使用项目内 SDK 与已还原的依赖执行 `.\tools\Package.ps1`，生成单文件 EXE、绿色 ZIP、许可说明和 SHA256 校验清单。构建产物在 dist 目录下，不提交到源码仓库。

测试只接受人工构造的虚拟数据。请勿复制、粘贴或提交真实配置、账号、路径、备份和日志。样例直接写入测试字符串，显式指定换行及编码。提交前运行 `git add` 后用 `./tools/Check-Staged.ps1` 检查暂存区，并人工复核差异。自动检查只能覆盖常见文件名和标识符。

</details>
