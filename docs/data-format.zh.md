# 数据格式

[English](data-format.md) · 中文

Rewind 写出的东西只有纯文本和 PNG，放在自己的目录里。格式刻意和 v1 共用：旧版本能打开新版本的数据目录，反过来也一样。

## 数据目录

```text
ITB-Rewind/
  log.txt
  window-ui.txt
  game-root.txt
  save-root.txt
  profile_AI.head
  snapshots/
    profile_AI/
      20261206-214512/
        saveData.lua
        profile.lua
        undoSave.lua        (游戏有这一步时才有)
        manifest.lua
        screen.png          (拿到画面时才有)
  restore-backups/
    profile_AI/
      20261206-215003/
        saveData.lua
        profile.lua
        undoSave.lua
        rewind.sha256
  screen-cache/
    profile_AI.png
  incoming/                 (暂存轮换文件，截断内容保留为 .incomplete)
```

快照目录名是收下时的本地时间（`yyyyMMdd-HHmmss`，撞名时加 `-1`、`-2`），放在档案目录下。列表里显示的行 id 形如 `profile_AI/20261206-214512`。

## manifest.lua

一张字段顺序固定的 Lua 表。读取方只把这顺序当作约定，取值一律按名字来。值是 Lua 字符串、整数或布尔。

| 字段 | 含义 |
|---|---|
| `game_version` | 收下这一行时的游戏版本（写这份文档时是 `1.2.93`） |
| `profile` | `profile_...` 目录名 |
| `kind` | `turn_start`、`after_action`、`end_turn`、`deploy`、`mission_done`、`battle`、`shop`、`island_map`、`region_select`、`island_select`、`manual` |
| `run` | 这一局的种子，按文本存 |
| `island` | 岛屿序号，选岛之前是 `-1` |
| `region` | 区域序号 |
| `mission` | 任务 id，例如 `Mission7` |
| `turn` | 回合数 |
| `team` | 轮到谁 |
| `actions` | 本回合已经用掉的行动 |
| `network` / `network_max` | 电网电量 |
| `damage` | 这一场吃到的伤害 |
| `mech_hp` / `enemy_hp` | 机甲和敌方血量之和 |
| `slot` | 存档槽位，知道时才有 |
| `content_hash` | 规范存档的 SHA-256，大写十六进制 |
| `group` | `keep` 或 `recycle` |
| `files_hash` | 三个文件的完整性摘要，缺失时标为未验证 |
| `origin` | `manual`、`auto` 或 `rotation`（轮换主存档），旧清单缺失时保留 |
| `parent_id` | 同局父记录 ID，可为空 |
| `recycle_reason` | 自动到期为 `age`，兼容旧版 `worse` |
| `recycle_after` | 旧字段，不再触发删除 |
| `protect` | 手动保留过就是 `true` |
| `label` | 收下时写的一行摘要，沿用 v1 的中文写法，由 `rewind --list` 打印；窗口里的文字是另按当前语言拼的 |
| `note` | 最多 200 字 |
| `captured_at` | 本地时间，`yyyy-MM-ddTHH:mm:ss` |

示例：

```lua
manifest = {
  ["game_version"] = "1.2.93",
  ["profile"] = "profile_AI",
  ["kind"] = "turn_start",
  ["run"] = "100",
  ["island"] = 0,
  ["region"] = 3,
  ["mission"] = "Mission7",
  ["turn"] = 3,
  ["team"] = 1,
  ["actions"] = 0,
  ["network"] = 5,
  ["network_max"] = 7,
  ["damage"] = 0,
  ["mech_hp"] = 3,
  ["enemy_hp"] = 4,
  ["slot"] = "",
  ["content_hash"] = "8B1F...",
  ["group"] = "keep",
  ["recycle_reason"] = "",
  ["recycle_after"] = "",
  ["protect"] = false,
  ["label"] = "第 1 岛 · Accord Repository · 第 3 回合开始 · 电网 5/7",
  ["note"] = "",
  ["captured_at"] = "2026-12-06T21:45:12",
}
```

`note` 和 `protect` 是就地改写的：只重写这两行，其余行和格式手工改过也能留住。

## 规范存档与 content_hash

哈希取的是 `saveData.lua` 的规范形式，不是原始字节：

- 表按 key 排序写出；
- `time` 字段一律置零；
- 丢掉 `LiveEnvironment` 和 `Spawner` 表；
- 丢掉 `last_location`；
- 数字保留源文件的写法。

规范哈希用于兼容旧清单。2.2.0 只有在整套文件的摘要也一致时才会合并记录。

规范解析失败时按原文计算哈希。2.1.0 另在清单末尾写入可选的 `files_hash`。按 `saveData.lua`、`profile.lua`、`undoSave.lua` 顺序，存在的文件写入字节 1 和文件原始字节的 SHA-256，缺失的文件写入字节 0。对拼接结果再取 SHA-256，存为大写十六进制。旧清单只校验已有字段。

手动删除写入 `.rewind-trash` 标记，损坏的清单也可回收。自动移入回收站时写入 `group = "recycle"`。`profile_AI.head` 保存当前时间线节点 ID。每份新备份的 `rewind.sha256` 还覆盖五个轮换或撤销缓冲文件。`auto` 默认开启，`retention` 支持 0（长期）、30、90 天。

## window-ui.txt

```text
x=1366
y=134
rx=1.0
ry=1.0
alpha=92
font=100
auto=on
retention=0
screenshots=off
theme=light
```

`x` 和 `y` 是窗口坐标。`alpha` 和 `font` 分别是透明度和字号百分比。`screenshots` 控制 Windows 游戏画面采集，默认 `off`。`theme` 可选 `light` 或 `dark`，默认浅色。

## 写回游戏的设置

窗口选择上次使用的档案时会修改 `settings.lua` 和已有的 `settings.lua.backup` 中的 `last_profile`。命令行回溯只写入所选档案。

写回前先备份所选档案中已有的 `saveData.lua`、`profile.lua`、`undoSave.lua` 和五个缓冲文件（`undoSave.lua.backup`、`undoLastSave.lua`、`saveData.lua.backup`、`saveData.lua.old`、`profile.lua.backup`）。回溯普通记录时会清除这五个文件，避免读到上一局的数据。若记录不含 `profile.lua`，会保留现有档案统计。缺少 `undoSave.lua` 时会清除旧撤销数据。恢复备份时按备份内容还原缓冲文件。

## 日志

`log.txt` 的行：

```text
2026-12-06 21:45:12 INFO  save     Kept: ...\snapshots\profile_AI\20261206-214512
2026-12-06 21:45:30 INFO  lua      loaded, version 2.0.0 (已加载，版本 2.0.0)
```

来源有 `window`、`save`、`install`、`session`、`lua`（游戏里的 Lua 入口）、`cli`。连续相同的行只记一次。超过 512 KB 时截到靠后的 256 KB。整份文件是 UTF-8，不带 BOM，中文直接写，不需要系统代码页配合。

## 兼容规则

- 已有的 manifest 字段不改名、不换顺序；新字段加在末尾，读取方要能容忍它不存在。
- 哈希算法和规范形式保持稳定，否则以前去重过的行会重新变成两条。
- `screen.png` 处处可选；没有画面从来不算错误。
