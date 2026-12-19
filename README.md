# CFG Manager

为 CS2 玩家开发的 Windows x64 离线配置管理器。双击发行包中的 **CFGManager.exe** 即可使用。详见[玩家使用说明和隐私说明](docs/使用说明.md)。

## 当前能力

- 工作区只保留主动选择的文件和账号组。支持按来源筛选本地候选、手动选文件或目录、Steam 昵称、备注、完整文件名和修改时间。移除只影响列表，不执行游戏命令。
- 显示模式、抗锯齿、分辨率和刷新率按玩家习惯合并展示。缺失项和参考值分开显示，高级参数附谨慎修改提示，保存预览可核对原始字段。
- 使用 .NET 10、WPF 与 WPF UI 实现深浅主题和高 DPI 缩放。可编辑键位、准星、鼠标、画面、声音、持枪及雷达常用项。支持分享码、跨账号预设、备份和还原。
- 兼容 UTF-8（可带 BOM）和带 BOM 的 UTF-16。支持 LF、CRLF、CR 混排。对不支持的编码保留原始字节，禁用编辑。
- 识别引号、行注释、分号分隔的指令及嵌套分组。引号不闭合或分组结构异常时，提供行号并将文档设为只读。
- 兼容词典位于 [Compatibility.json](src/CFGManager.Core/Compatibility.json)。已知旧参数会显示中文提示，禁止直接改写。未知指令默认保留。不会自动迁移、删除或执行脚本。
- 修改以原始位置为准。保存前逐文件选择、校验、备份、替换并核对，批量失败时尝试回滚。若其他软件也修改了文件则中止覆盖，保留备份供检查。

兼容提示覆盖部分历史参数及简单绑定。复杂绑键和 alias 的内部命令不展开，提示不能证明命令在特定游戏版本中的实际效果。当前解析仅针对配置常见语法，不解析 KeyValues 的条件表达式、文件包含或宏。分享码格式验证参考 [csgo-sharecode](https://github.com/akiver/csgo-sharecode) 的公开样例。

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
