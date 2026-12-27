# Rewind · Into the Breach

[下载 2.2.1](https://github.com/Morrowind-Free/ITB-Rewind/releases/tag/v2.2.1) · [English](README.en.md) · [更新日志](CHANGELOG.md) · [平台说明](docs/platforms.zh.md)

Rewind 是《Into the Breach》的离线存档回溯工具。它会记录游戏写入磁盘的进度。按战斗浏览时间线，比较岛屿、回合、电网和机甲耐久，再选择要回到的那一步。

回到某一步时不调用游戏的 Reset Turn，因此不消耗重置次数，也不触发 Temporal Reset 和相关驾驶员语音。

![窗口](docs/rewind-2.2-light.png)

界面语言跟随游戏设置。图中为浅色主题的模拟存档，另有[深色预览](docs/rewind-2.2-dark.png) 和[回溯前对照](docs/rewind-2.2-compare.png)。

- 跨平台：Windows、macOS、Linux 各一个免安装单文件，不需要装 .NET，也不需要装其他运行时。
- 兼容旧记录。旧版本不识别新的回收站标记，请避免交替使用不同版本管理同一目录。
- 不联网，不改游戏程序，只在需要时写回存档。

当前版本 **2.2.1**，沿用针对游戏 1.2.93 验证的存档格式。作者：Morrowind_科学家@B站。

## 下载即用

下载对应平台的 ZIP，解压后运行 `rewind`（Windows 下为 `rewind.exe`）。首次回溯前请先在游戏里保存并退出。

| 系统 | 包名 |
|---|---|
| Windows x64 | [rewind-2.2.1-win-x64.zip](https://github.com/Morrowind-Free/ITB-Rewind/releases/download/v2.2.1/rewind-2.2.1-win-x64.zip) |
| Windows ARM64 | [rewind-2.2.1-win-arm64.zip](https://github.com/Morrowind-Free/ITB-Rewind/releases/download/v2.2.1/rewind-2.2.1-win-arm64.zip) |
| macOS Apple Silicon | [rewind-2.2.1-osx-arm64.zip](https://github.com/Morrowind-Free/ITB-Rewind/releases/download/v2.2.1/rewind-2.2.1-osx-arm64.zip) |
| macOS Intel | [rewind-2.2.1-osx-x64.zip](https://github.com/Morrowind-Free/ITB-Rewind/releases/download/v2.2.1/rewind-2.2.1-osx-x64.zip) |
| Linux x64 | [rewind-2.2.1-linux-x64.zip](https://github.com/Morrowind-Free/ITB-Rewind/releases/download/v2.2.1/rewind-2.2.1-linux-x64.zip) |
| Linux ARM64 | [rewind-2.2.1-linux-arm64.zip](https://github.com/Morrowind-Free/ITB-Rewind/releases/download/v2.2.1/rewind-2.2.1-linux-arm64.zip) |

便携包未签名。请核对下载来源，使用[SHA256SUMS.txt](https://github.com/Morrowind-Free/ITB-Rewind/releases/download/v2.2.1/SHA256SUMS.txt) 校验文件。

## 从源码编译

需要 [.NET SDK 10](https://dotnet.microsoft.com/download)。只编译、跑测试：

```bash
dotnet build Rewind.slnx
dotnet test tests/Rewind.Core.Tests/Rewind.Core.Tests.csproj
```

生成自己平台的可执行文件：

```bash
dotnet publish src/Rewind.Desktop/Rewind.Desktop.csproj -c Release -r win-x64 --self-contained true -o out
```

把 `win-x64` 换成 `osx-arm64`、`linux-x64` 等即可。一次打出全部六个平台：

```bash
bash scripts/package.sh          # macOS / Linux
pwsh scripts/package.ps1         # Windows
```

产物在 `artifacts/`，含 `SHA256SUMS.txt`。

## 使用

1. 启动 Rewind，选择游戏档案。若路径未识别，在设置中选择游戏目录和包含 `profile_*` 的存档目录。选择目录后立即生效。
2. 在游戏里保存并退出。Rewind 默认自动记录启动后的存档变化。要留下已在磁盘上的进度，点「记录当前存档」。主存档、档案和撤销文件都一致时，手动记录会保留已有条目。
3. 在「这一局」或「更早的一局」里按战斗展开记录。当前对局以磁盘存档为准。回到旧节点后再记录不同的进度，时间线会标出分支。点「更多」查看原记录、完整备注、检查结果和所在目录。
4. 选「回到这里」，比较岛屿、回合、电网、机甲耐久和已有截图。先自行保存退出最稳妥。Windows 会先尝试正常关闭游戏。强制退出需要再次确认，未保存的行动可能丢失。写回后查看结果提示，按需手动选择档案或启动游戏。
5. 要撤销刚才的写回，点结果页的「撤销回溯」。也可随时在「设置 → 回溯前备份」中选择最近五份备份之一。恢复备份前会再次备份当前文件。

### 写回前请核对

确认页显示实际写入的档案目录。若游戏又保存了一次、目标文件改变，或校验状态发生变化，需要重新核对。目录缺失时请先在设置中选择已有的游戏存档目录。不能把快照库或备份目录当成游戏存档目录。

游戏轮换时留下的 `saveData.lua.old` 只能确认当时的主存档。2.2.1 会将这类记录标为「未验证」。恢复时保留当前档案统计，清除撤销缓冲。若只剩备份，可在「设置 → 回溯前备份」使用左右箭头选择档案。

### 查找和保留

- 用 `Ctrl+F` 或放大镜搜索备注、关卡名、任务编号和本地日期（`YYYY-MM-DD`），可叠加岛屿和「已保留」筛选。点击战斗标题可折叠。
- 自动记录默认长期保留。可关闭自动记录，或设为 30 天、90 天后移入回收站。手动记录、有备注或锁定的记录长期保留。电网或血量变化不会触发清理。
- 「更多 → 删除」将记录与预览一起移入回收站。在回收站中可恢复或彻底删除。旧版已经标记为「旧尝试」的记录也可从这里找回。
- 检查未通过的记录可查看，禁止写回。旧记录缺少整套文件校验值或格式未知时显示「未验证」，请先核对来源。
- Windows 可在设置中开启游戏画面预览，默认关闭。仅在游戏位于前台时采集，图片留在本机。各平台均可悬停查看已有预览。
- `↑↓` 选择，`Home` 和 `End` 跳到首尾，`N` 写备注，`Space` 切换锁定，`Enter` 打开回溯确认，`Delete` 打开删除确认。`←→` 或 `1`、`2`、`3` 切换标签，`Esc` 返回。

## 命令行

同一个可执行文件，带参数就是命令行：

```text
rewind                      打开窗口
rewind --install            把 Mod 入口装进游戏目录
rewind --uninstall          把 Mod 入口从游戏里拿掉
rewind --capture            记录磁盘上的存档
rewind --verify             检查缺失、损坏或档案不匹配的记录
rewind --list [--all]       列出留下的步骤（--json 便于脚本处理）
rewind --restore <id>       回到某一步（游戏必须先退出）
rewind --watch              跟着存档目录看新步骤
rewind --paths              打印用到的目录
rewind --self-test          检查内置文案
rewind --version
```

常用参数：`--game <目录>`、`--save-dir <目录>`、`--data-dir <目录>`、`--profile <名字>`、`--force`、`--seconds <秒>`。

用 `--list --all` 查看含回收站的列表。命令行写回未验证记录需额外指定 `--force`，损坏或仍在回收站中的记录不能写回。

多档案时，用 `rewind --capture --profile profile_AI` 指定目录名。`--verify --json` 会报告检查数量和问题列表，发现问题返回 `1`，不会修复或删除记录。`--watch --json` 每行输出一个 JSON 对象。窗口、监听、手动记录和写回不能同时占用同一个数据目录，请先关掉正在写入的实例。

退出码：`0` 完成，`1` 出错，`2` 游戏还开着，`3` 没找到游戏或那一步。

## Mod 入口与平台限制

窗口本身只读写存档文件，**不装 Mod 也能用**。装 Mod 入口只是为了把游戏内的日志行和版本号写进同一份日志：

- Windows 上装了 [ITB Mod Loader](https://github.com/itb-community/ITB-ModLoader) 时，Rewind 会出现在 Mod Content 里；没装加载器时，安装器只在 `scripts/modloader.lua` 为空时写入口，里面已有别的内容就停下来。
- ITB Mod Loader 官方只支持 Windows。macOS 和 Linux 上找不到 `scripts` 目录，安装器会说明原因并跳过，回溯功能不受影响。

如已安装的 Rewind 脚本有本地改动，重新安装会停止并保留原文件。`--install --force` 只允许备份和替换加载器入口，不覆盖自定义脚本。更换游戏路径可直接在设置中完成。

## 文件在哪

| 用途 | Windows | macOS | Linux |
|---|---|---|---|
| 存档 | `%USERPROFILE%\Documents\My Games\Into the Breach` | `~/Library/Application Support/IntoTheBreach` | `$XDG_DATA_HOME/IntoTheBreach` 或 `~/.local/share/IntoTheBreach` |
| 记录和日志 | `%LOCALAPPDATA%\ITB-Rewind` | `~/Library/Application Support/ITB-Rewind` | `$XDG_DATA_HOME/ITB-Rewind` 或 `~/.local/share/ITB-Rewind` |
| Mod 入口 | `<游戏目录>\mods\rewind\` | 同左（若游戏带 `scripts`） | 同左（若游戏带 `scripts`） |

可以用环境变量覆盖：`REWIND_DATA_DIR`、`REWIND_SAVE_DIR`、`ITB_GAME_DIR`。

数据目录里：`log.txt`（游戏、窗口、脚本写在同一份，超过 512 KB 只留后半段）、`snapshots\`、`restore-backups\`（每个档案最多 5 份）、`screen-cache\`、`window-ui.txt`。

## 限制

战斗进行中，游戏不把这一盘留在磁盘上，所以每一次行动不会自动落下。正在打、还没保存并退出的这一盘，回去时不会留下。想在电网归零之前留下这一步，要先保存并退出。

回溯会恢复当时的棋盘和回合。只有包含档案文件的记录才能还原档案统计。之后的随机结果可能不同。

回溯前先校验文件，并把当前档案备份到 `restore-backups/<档案>/<时间>/`。优先使用窗口中的备份恢复功能。已损坏的备份不能直接写回，请先保留原文件再排查。

## 项目结构

```text
src/Rewind.Core/       快照引擎、存档解析、安装与写回（无 UI，可单测）
src/Rewind.Desktop/    Avalonia 窗口 + 命令行入口，产物是单个 rewind
mod/scripts/init.lua   游戏侧 Lua 入口（编译进二进制）
mod/game/log.lua       游戏侧日志
tests/Rewind.Core.Tests/
tests/Rewind.Desktop.Smoke/
docs/                  架构、数据格式、平台、开发、常见问题
scripts/               打包、成品测试与发布包校验
```

更细的说明见 [docs/architecture.zh.md](docs/architecture.zh.md) 与 [docs/data-format.zh.md](docs/data-format.zh.md)；开发、平台和常见问题在 [docs/](docs/) 下，每篇都有中文（`.zh.md`）和英文两份。

## 出问题时

- **窗口打不开**：先跑 `rewind --self-test` 和 `rewind --paths`；日志在数据目录的 `log.txt`。
- **找不到游戏**可在「设置 → 游戏与存档」中选择游戏目录，或设置 `ITB_GAME_DIR`。
- **游戏里看不到本 Mod**：确认目录是 `<游戏目录>\mods\rewind\`；装了 ITB Mod Loader 时，在主菜单的 Mod Content 里启用。
- **列表是空的**：在游戏里按 Esc，选「保存并退出」。只在战斗中暂停不会留下记录。
- **想查原因**：设置页点「打开日志」。

## 许可

MIT，见 [LICENSE](LICENSE)。《Into the Breach》及其素材归 Subset Games 所有；本项目不分发游戏文件。

