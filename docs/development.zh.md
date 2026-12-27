# 开发

[English](development.md) · 中文

## 需要什么

- .NET SDK 10（`dotnet --version` 应打出 `10.x`）。
- 一个看得懂 C# 和不带 XAML 的 Avalonia 项目的编辑器或 IDE（Rider、Visual Studio、装了 C# Dev Kit 的 VS Code）。
- 编译和测试都不需要游戏本体。

仓库在 `global.json` 里钉住 SDK 版本带（`10.0.100`，最新特性带），在 `Directory.Packages.props` 里钉住包版本。

## 编译与测试

```bash
dotnet build Rewind.slnx
dotnet test tests/Rewind.Core.Tests/Rewind.Core.Tests.csproj
```

测试用临时目录和假存档，不会碰真实存档，也不会启动游戏。覆盖范围：

- 各种步骤类型的存档解析，以及拼出来的标题；
- 规范哈希（顺序、`time`、`last_location`、环境表）；
- 收下、去重、分支、回收站恢复、保留策略与撤销回溯；
- 写回、备份、过期撤销缓冲、不完整的快照；
- 设置（`last_profile`）、档案显示名；
- 画面挂接，新画面与过期画面；
- 16 种语言的文案表，以及简繁中文的取值和回退。

在 Windows 桌面环境运行 `dotnet run --project tests/Rewind.Desktop.Smoke -c Release`，验证确认页过期、写回、撤销、回收站、搜索与设置。该测试只访问临时目录，游戏进程操作使用模拟实现。命令行成品测试仍会检测真实游戏是否运行。

## 运行

```bash
dotnet run --project src/Rewind.Desktop
```

窗口会读写真实的存档目录和数据目录。要安全试，把两者都指到别处：

```bash
REWIND_DATA_DIR=/tmp/rewind-data REWIND_SAVE_DIR=/tmp/rewind-saves dotnet run --project src/Rewind.Desktop
```

Windows 上环境变量写法一样（`$env:REWIND_DATA_DIR = 'D:\tmp\rewind-data'`）。

命令行也能同样跑：

```bash
dotnet run --project src/Rewind.Desktop -- --paths
dotnet run --project src/Rewind.Desktop -- --list --json
```

## 目录

| 路径 | 内容 |
|---|---|
| `src/Rewind.Core` | 引擎：存档解析、快照、写回、安装、日志、文案。不含界面类型。 |
| `src/Rewind.Desktop` | `Program`、`App`、`MainWindow`、`RewindSurface`（布局／绘制／输入）、`Cli`。 |
| `mod/scripts/init.lua` | Lua 入口，以 `mod/scripts/init.lua` 嵌进二进制。 |
| `mod/game/log.lua` | 游戏侧日志器，以 `mod/game/log.lua` 嵌进二进制。 |
| `tests/Rewind.Core.Tests` | xUnit 测试与假存档夹具。 |
| `tests/Rewind.Desktop.Smoke` | Windows 离屏界面回归测试。 |
| `scripts` | 打包、成品测试和发布包校验。 |
| `docs` | 架构、数据格式、平台、常见问题（每篇中英各一份）。 |

## 改窗口

`RewindSurface` 是一个控件，在一张 464×664 的设计画布上画完所有东西再整体缩放：

- `Build()` 为当前页面生成热点（带 id 的矩形）；
- `Render()` / `PaintAll()` 用 `Skin` 里的颜色把它们画出来；
- `OnPointerPressed/Released`、`OnPointerMoved`、`OnKeyDown` 对着同一份列表做命中判断；
- 各个 `Layout*` 方法自上而下堆出内容，并设置 `contentHeight` 供滚动。

加一个按钮就是：给它一个 id，在 `Build` 里加上，在 `Click` 里处理这个 id。图标是 `Icons.cs` 里的矢量路径，不需要图标字体。

## 加语言或加文案

1. 在 `Strings.Languages` 里加语言代码（顺序与游戏设置里的语言编号有关）。
2. 在 `Strings.Text` 的每个键上按语言顺序补一段 `|` 分隔的值。
3. 跑 `rewind --self-test` 或 `StringsTests` 测试；少一种语言、某个值空着、占位符写错都会失败。

每条文案至少要带英文、简体中文、繁体中文；2.0.0 之后新增的键可以只带这三种，其余语言回退到英文。繁体中文缺自己的条目时用简体的，不会掉回英文。

## 加 manifest 字段

在 `ManifestDraft`/`ManifestFields` 末尾追加，并加到 `ManifestFile.Write`，读取时给默认值，让旧的行还能读。已有字段不改名不换顺序；v1 和 v2 共用这个文件。

## 抓画面

在 Windows 设置里开启游戏画面预览后，`Platform/WindowsGameWindow.cs` 只读取前台游戏客户区，缩放到最多 960×640 并写入 `screen-cache/<profile>.png`。新鲜帧也能附到刚创建的记录上。

## 打包

```bash
bash scripts/package.sh            # macOS / Linux
pwsh scripts/package.ps1           # Windows
```

两个脚本都发布六个 RID（`win-x64`、`win-arm64`、`osx-x64`、`osx-arm64`、`linux-x64`、`linux-arm64`）的自包含单文件，压成 zip，并写出 `artifacts/SHA256SUMS.txt`。

可用 `python scripts/smoke.py <可执行文件路径>` 检查解压后的程序。请先退出游戏。脚本使用 Python 3 和临时目录，验证命令行记录、去重、校验、回溯、备份和监听。

本地打包后运行 `python scripts/verify_packages.py artifacts`。如指定输出目录，请替换最后一个参数。该命令核对六个包的 SHA-256、文件清单、CRC、可执行权限和处理器架构。各平台仍需独立运行验证。

## 发布

发布标签必须与 `VERSION` 一致，如 `v2.2.1`。`.github/workflows/release.yml` 先构建、测试，再生成六个压缩包并汇总校验和。手动触发会打包和校验，不会对外发布。macOS 和 Linux 本地打包需安装 `zip`。

## 风格

- 四个空格，文件级命名空间，类型明显时用 `var`。
- 公开类型写一行摘要；注释解释为什么，不解释是什么。
- 引擎代码不引用 Avalonia；窗口不解析存档。
- manifest 的字段顺序和规范哈希保持稳定。
- 文本文件一律 UTF-8 无 BOM，换行按 `.gitattributes`。
