# 平台

[English](platforms.md) · 中文

Rewind 是同一份代码跑游戏发售的三个桌面系统。窗口只需要存档文件，所以除了依赖操作系统的功能，各平台能力一致。

| | Windows | macOS | Linux |
|---|---|---|---|
| 窗口、列表、回到某一步 | 有 | 有 | 有 |
| 存档目录 | `%USERPROFILE%\Documents\My Games\Into the Breach` | `~/Library/Application Support/IntoTheBreach` | `$XDG_DATA_HOME/IntoTheBreach` 或 `~/.local/share/IntoTheBreach` |
| 记录目录 | `%LOCALAPPDATA%\ITB-Rewind` | `~/Library/Application Support/ITB-Rewind` | `$XDG_DATA_HOME/ITB-Rewind` 或 `~/.local/share/ITB-Rewind` |
| Mod 入口（`mods/rewind`） | 有 | 仅在游戏带 `scripts` 时 | 仅在游戏带 `scripts` 时 |
| ITB Mod Loader | 有 | 没有（加载器只支持 Windows） | 没有 |
| 悬停缩略图 | 手动开启，仅采集前台游戏客户区 | 只显示已有画面 | 只显示已有画面 |
| 窗口大小跟游戏窗口 | 有 | 跟屏幕 | 跟屏幕 |

## 为什么 Mod 入口是可选的

游戏把 `saveData.lua`、`profile.lua`、`undoSave.lua` 放在存档目录里。Rewind 读这些文件，复制到自己的数据目录，需要时再写回去。这些都不经过游戏进程。

`mods/rewind` 下的 Lua 入口只做两件小事：把游戏自己的日志行追加到 `log.txt`，以及报告游戏加载到的版本号。装不进去时（没有 `scripts` 目录，或者 `modloader.lua` 已有别的内容），窗口会说一次原因，其余功能照常。

## 安装器找游戏的位置

安装器按顺序找一份游戏：

1. 命令行上的 `--game`；
2. 环境变量 `ITB_GAME_DIR`；
3. 记下来的游戏目录（以前安装或启动时写的）；
4. 正在运行的游戏进程；
5. Steam 库目录和卸载注册表项（Windows）、`/Applications`（macOS）；
6. 已知的 GOG 与 Steam 路径。

macOS 上可以直接给一个 .app 包，`scripts` 目录会在 `Contents/Resources` 和 `Contents/Resources/Data/StreamingAssets` 下找。

## 覆盖目录

- `REWIND_DATA_DIR` —— 记录、日志、备份。
- `REWIND_SAVE_DIR` —— 游戏的存档目录。
- `ITB_GAME_DIR` —— 游戏目录，`--install` 和「打开游戏」也用它。

窗口和命令行读的是同一套变量，方便做便携版和测试。

## 中文显示

界面文案跟游戏设置里的语言走，简体和繁体都在文案表里。字体按语言挑：简中优先 `Microsoft YaHei UI` / `PingFang SC` / `Noto Sans CJK SC`，繁中优先 `Microsoft JhengHei UI` / `PingFang TC` / `Noto Sans CJK TC`，挑不到时依次退到系统里存在的中文字体。备注输入框用的是同一个字族，中文输入和回显不会变成方块。
