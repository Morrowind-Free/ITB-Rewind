# 架构

[English](architecture.md) · 中文

Rewind 由两个项目和一小段 Lua 组成。

```text
┌──────────────────────────── rewind (one executable) ───────────────────────────┐
│  Rewind.Desktop                                                                │
│    Program.cs      arguments: window or command line                           │
│    MainWindow.cs   Avalonia window, note text box, hover picture, sync loop     │
│    RewindSurface   the drawn UI: layout, painting, hit testing, pages           │
│    Cli.cs          --install/--list/--restore/--watch/--paths/...               │
│  ──────────────────────────────────────────────────────────────────────────    │
│  Rewind.Core                                                                   │
│    AppSession      one place for the list, the settings and the background work │
│    SnapshotStore   capture, dedupe, retention, screen, listing                  │
│    SaveNode        save file -> island/region/turn/team/hp/...                  │
│    SnapshotMarks   why two rows for the same battle differ                      │
│    RestoreService  backup, atomic write back, stale file cleanup                │
│    InstallService  mods/rewind + modloader.lua entry                            │
│    GameService     find/start/stop the game                                     │
│    Paths, Log, Strings, UiState, PawnNames                                      │
└────────────────────────────────────────────────────────────────────────────────┘
             │ writes                       │ reads
             ▼                              ▼
   data folder (records, log)        save folder (saveData.lua, ...)
```

## 为什么引擎单独一层

`Rewind.Core` 不依赖任何界面库。它可以对着假的存档目录跑测试，以后做命令行前端或网页前端也能直接复用。窗口自己从不解析存档。

## 收下一步

1. 玩家「保存并退出」（或一场战斗结束）时，游戏写出 `saveData.lua`。
2. `TransientSaveWatcher` 里的 `FileSystemWatcher` 会注意到 `saveData.lua.old`——游戏轮换存档时会写它，这样文件落定之前的空档也能覆盖到。
3. `AppSession.Sync` 按定时器比较文件签名（大小 + 最后写入时间），等文件大小不再变化后调用 `SnapshotStore.Capture`。
4. `SaveInspection` 在不执行 Lua 的情况下检查括号、字符串和顶层表。结构损坏时拒绝收录。`Capture` 校验规范哈希和三个文件的原始摘要，复制后再次核对。记录相同时，手动操作会更新来源标记。
5. 主存档写入或恢复后更新档案的 `.head`。新记录只关联同一档案和对局的父节点。`Timeline` 从同一父节点的多个子节点开始编号，按记录时间和 ID 排序，忽略没有父节点的旧记录之间的推测关系。
6. 定时维护默认不限制保留时间。可选择在 30 或 90 天后将未保护的正常自动记录移入回收站。保留当前、最近、手动、带备注和锁定的记录。仅用户明确选择彻底删除时清除回收站内指定记录。

## 回到某一步

`RestoreService.Restore`：

1. 验证快照目录、档案名、必需文件和清单中的校验值。窗口会在关闭游戏之前预检，实际写回时要求游戏已退出。
2. 在目标文件旁暂存新内容和原件。将当前档案及将清除的旧撤销文件备份到 `restore-backups/<profile>/<stamp>/`，每个档案保留最近五份。
3. 逐文件替换，清理旧撤销缓冲。中途出错会按反序尝试回滚。进程突然终止时可能仍需用备份恢复。
4. 窗口另行更新 `settings.lua` 和已有的 `settings.lua.backup` 中的 `last_profile`。命令行只写回档案。

窗口先预检写入权限。Windows 请求正常关闭游戏，手动退出或单独确认强制退出后才继续。确认绑定同一进程及启动时间。写回前等待整套文件稳定。恢复备份使用同一暂存与回滚流程，先核对所属档案和 `rewind.sha256`，再为现状创建新备份。结果页独立显示写回、档案选择和启动请求。

2.2.1 在确认时记录主存档和目标的文件摘要及验证状态，在预检和写回时重新读取并比对。游戏退出时若写入了新进度，旧确认随即失效。轮换出的 `saveData.lua.old` 仅保存主存档，禁止借用当下的 `profile.lua` 和 `undoSave.lua`。备份目录也参与档案列表构建。

## 窗口

`MainWindow` 是一个无边框、透明的 Avalonia 窗口。里面的一切都由 `RewindSurface` 绘制，它维护一块 464×664 的设计画布并整体缩放。布局产出热点列表（带 id 的矩形）；绘制把它们画出来；指针和键盘事件对着同一份列表做命中判断。备注与搜索共用叠在画布上的 Avalonia `TextBox`。

配色来自 `Skin`，它持有浅色和深色两套 `Palette` 以及当前在用的那套。切换配色会重画画布并重新给备注框上色；窗口里别的部分不关心主题，默认浅色。

后台循环大约每秒调一次 `AppSession.Sync`，并把得到的 `WorldState` 应用到 UI 线程上，所以存档目录慢也不会卡住窗口。窗口本身以约 8 Hz 的节奏处理动画、透明度和备注框位置。

## 日志

数据目录里的一份 `log.txt` 收下窗口（`window`）、引擎（`save`、`install`、`session`）以及装了 Lua 入口时的游戏（`lua`）写来的行。格式是 `yyyy-MM-dd HH:mm:ss LEVEL source message`；连续相同的行会合并；文件超过 512 KB 时只留后半段 256 KB。中文没有转码问题：窗口和脚本都按 UTF-8 写入，Lua 侧的日志行里英文和中文写在同一句。

## 线程约定

- `AppSession` 用一把锁把 `Sync`、`Restore`、`SetNote` 等串起来。
- 文件操作都在 UI 线程之外。
- 窗口只在自己的 UI 线程上动状态；`Apply(WorldState)` 是交接点。

## 有意不做的

- 不联网、不检查更新、不上报。
- 不读写游戏进程内存。
- 除了 `mods/rewind` 和可选的 `scripts/modloader.lua` 入口，不改游戏文件。
