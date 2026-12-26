# WhatIf · Player and developer guide / 玩家与开发者指南

[Back to README / 返回项目首页](../README.md)

## Getting started / 开始使用

Experimental mod for **Slay the Spire 2 v0.115.0** on Windows Steam. Supports single-player and multiplayer. In multiplayer, everyone needs the same version. No QuickSL, BaseLib or separate server is required.

适用于 Windows Steam 版《杀戮尖塔 2》**v0.115.0** 的实验版，支持单人和多人游戏。联机时全员须安装相同版本。无需 QuickSL、BaseLib 或额外服务器。

**Test with a disposable profile first.** Confirming a rewind can replace the active save for that mode. Back up important saves separately. Offline checks cover Harmony hooks, native saves in memory, mode isolation, archive integrity, voting and packet serialization. Scene transitions, rewards, live multiplayer, cloud behavior and recovery still need in-game validation.

**请先用独立测试存档。** 确认回溯后，游戏可能改写当前模式的活动存档，请另行备份重要存档。离线检查覆盖 Harmony 补丁、内存中的原版存档读写、模式隔离、归档完整性、投票和网络序列化。场景切换、奖励恢复、实际联机、云同步和故障恢复仍需实机验证。

## In-game controls / 游戏内操作

1. Start or continue a standard run with saving enabled. Once a checkpoint exists, you can request a rewind from an unfinished room, including during combat. Finish any active targeting first. The solo player or host opens **Esc → Rewind to Node**. Green nodes have checkpoints. Brackets mark the current node. Select a node and a save phase. The mod can only offer checkpoints it recorded.

   开始或继续允许存档的标准游戏。已有检查点后，即使当前房间尚未完成或战斗仍在进行，也可以申请回溯。若正在选择目标，请先退出选择。单人玩家或房主按 **Esc → 节点回溯**。绿色节点有检查点，方括号标明当前节点。选择目标和存档阶段。只能回到 Mod 实际记录过的检查点。

2. **Solo** — Choose Rewind here. You can cancel in the picker or while waiting for a save. The mod verifies the target and backs up the latest native save before interrupting combat. If loading fails after the switch begins, it attempts to return to the menu and restore the previous save for Continue.

   **单人** — 点击「确认回溯」，无需投票。选择节点或等待存档时可取消。中断战斗前会验证目标并备份最近的原版存档。如果开始切换后加载失败，Mod 会尝试返回主菜单并恢复之前的存档，以便续局。

3. **Multiplayer** — The host requests a rewind. Every other player must agree within 30 seconds. Combat can continue during the vote. The party interrupts combat only after all players agree and every machine validates the checkpoint. A veto, timeout, disconnect or failed preparation cancels the request. A failure after the switch starts may disconnect the party. The host attempts to restore the last save for manual continuation.

   **多人** — 房主发起申请，其他玩家须在 30 秒内全员同意。投票期间战斗仍可能继续。全票通过且各端验证检查点后才会中断战斗。拒绝、超时、掉线或准备失败会取消申请。开始切换后若发生故障，可能断开连接。房主会尝试恢复切换前的存档，以便手动续局。

### Retry after defeat / 战败重试

After a solo defeat, wait for the results screen and choose **Retry from Node** above **Main Menu**. Select a saved node or bookmark, then choose **Load and retry**. The original defeat stays in your run history. WhatIf must have recorded a checkpoint during the run.

单人战败后，等待结算页面显示，点击「主菜单」上方的「从节点重试」。选择已保存的节点或书签，点击「加载并重试」。原有失败战绩会保留。WhatIf 需要在本局中已记录至少一个检查点。

Retry is unavailable in multiplayer and daily challenges, after a victory or abandonment, or while a resumable solo save exists.

联机、每日挑战、胜利结算和主动放弃时不提供重试。已有可继续的单人存档时，重试入口也会隐藏。

### Earlier acts / 历史章节

The tabs above the map open on the current act. To return from Act 3 to Act 1, choose Act 1, select a green node and check the act, floor and phase before confirming. In multiplayer, these details also appear on the ballot. After a successful load, old Act 2 and Act 3 checkpoints stay on disk but disappear from the picker. Reaching Act 2 again starts a new route from your chosen checkpoint.

地图上方的标签默认选中当前章节。从第三章回到第一章时，先选第一章，再选绿色节点。确认前核对章节、楼层和存档阶段。联机投票也会显示这些信息。读档成功后，原第二、三章的检查点保留在磁盘上，但从选择器中隐藏。再次进入第二章时，新路线接在所选检查点之后。

Each past act uses its newest compatible snapshot to reconstruct a read-only map. Future acts and acts without a compatible map are disabled. Install v0.8.1 on every machine before playing together.

历史章节使用该章最近一份兼容快照还原只读地图。尚未到达或缺少可用地图的章节不可选。联机前请全员更新至 v0.8.1。

### Bookmarks and return / 书签与返回

Choose a green node and its save phase, then click **☆ Bookmark**. The star on a map node means at least one phase is marked. Check the phase list for the exact save. A bookmark points to an existing snapshot. Creating one during a fight does not save the current turn.

选择绿色节点及存档阶段，点击 **☆ 添加书签**。地图星标表示该节点至少有一个阶段已标记，具体存档请查看阶段列表。书签引用已有快照，战斗中添加书签不会保存当前回合。

Open **★ Bookmarks → Edit** to rename or remove a mark. Removing it leaves the snapshot on disk but can make an abandoned route inaccessible. **Restore** shows the destination before switching. The map still shows only the active route. In multiplayer the host manages marks locally and all players must approve each restore.

打开 **★ 书签 → 编辑** 可改名或移除。移除后快照仍保留，但可能无法再访问已放弃的路线。点击 **恢复** 可在切换前确认目标。地图仍只显示当前路线。联机时由房主管理书签，每次恢复都需全员同意。

**Return to previous checkpoint** remembers one position. Rewind from E to C, play to G, then return to E. Using Return again takes you to G. Cancelling a vote preserves the previous shortcut. When reloading the same checkpoint, the existing shortcut stays in place. New runs clear both marks and the shortcut for that slot.

**返回上次切换前** 只保留一个位置。从 E 回到 C，打到 G 后可以返回 E，再使用一次就回到 G。取消投票或重新加载同一检查点会保留原来的快捷返回点。同一存档槽开启新局后会清理书签和返回点。

### Unfinished rooms / 未完成的房间

Rewinding discards unsaved room progress. The mod copies the last compatible native save for recovery without forcing another save of the room you leave. Native autosaves continue normally. Loading can replace the active slot with the chosen checkpoint. If recovery is needed, the last saved room boundary is the fallback. Unsaved turns cannot be recovered.

回溯会放弃房间内未保存的进度。Mod 只复制已有的兼容原版存档用于故障恢复，不强制保存即将放弃的房间。原版自动存档照常进行，读档可能将活动存档改为所选检查点。故障恢复最多回到此前的原版存档时机，无法恢复未保存的战斗回合。

In combat you can rewind during an enemy turn or card effect. Preparation waits up to 30 seconds for save writes, combat setup, network synchronization or pending actions outside combat. Finish targeting first. Scene changes, pending defeat and combat settlement can block or cancel a rewind.

敌方回合或卡牌效果结算时也可以回溯。准备阶段最多等待 30 秒，等待存档写入、战斗初始化、联机同步或非战斗房间中未完成的操作。若正在选择目标，请先结束选择。切换场景、即将战败及战斗结束结算可能阻止或取消回溯。

If recovery is needed, check the save before starting a new run. To uninstall, close the game and move only the WhatIf folder outside mods.

需要恢复存档时，先检查恢复结果再开新局。卸载时退出游戏，仅将 WhatIf 文件夹移出 mods。

## Checkpoints / 检查点

The solo player or host archives complete native saves locally. You can select recorded room boundaries across all acts on the active route. You cannot rewind to an arbitrary turn or animation. Rewinding changes the active branch. Old branches stay on disk until cleanup. Profile progress, unlocks and achievements do not rewind.

单人玩家或房主在本机归档完整原版存档。可选择本局活动路线中各章节的房间存档点，无法定位到任意回合或动画帧。回撤后更新当前分支，旧分支保留到清理时。账号进度、解锁和成就不随之回退。

WhatIf v0.8.1 uses `ModStorage.For("WhatIf")` for all archive operations. The game chooses the account-specific location. To find a backup on Windows, look under the game's user data for `mod_data/whatif-114151004a2004e1/data/` on game v0.115.0. The recovery log shows the path relative to this folder.

WhatIf v0.8.1 通过 `ModStorage.For("WhatIf")` 完成归档读写和清理。游戏按账号管理位置。在 Windows 游戏 v0.115.0 上查找备份时，可在游戏用户数据中查找 `mod_data/whatif-114151004a2004e1/data/`。恢复日志记录的是相对该目录的路径。

```text
<slot>/
  current.json
  <run>-bookmarks.json
  <run>-owner
  <run>-<checkpoint>.json
  <run>-<checkpoint>.snapshot
  <run>-recovery.snapshot
  <run>-recovery.sha256
```

A slot starts with `s` for solo or `m` for a hosted game, followed by the account and profile IDs in hexadecimal. Filenames use short keys to fit the game's 72-character limit. Metadata retains full GUIDs. If a write fails, WhatIf logs the error and never falls back to a global directory.

存档槽名称以 `s`（单人）或 `m`（房主）开头，后接十六进制的账号和档案 ID。文件名使用短标识以满足游戏的 72 字符限制，元数据保留完整 GUID。写入失败时会记录错误，不会回退到全局目录。

v0.6.0 archives open with an empty bookmark list. The return point is written together with the active head in `current.json`. A damaged bookmark list disables bookmark editing while ordinary rewinds remain available.

v0.6.0 归档初始书签为空。返回点与当前检查点一起写入 `current.json`。书签列表损坏时会禁用书签编辑，仍可正常回溯。

Upgrading from v0.5.1 leaves `%LOCALAPPDATA%\WhatIf` untouched. Those checkpoints are not automatically imported or cleaned. To keep using them, finish the run on v0.5.1. On a continued native run, the first checkpoint available in v0.8.1 comes from the next successful room save.

升级后，v0.5.1 在 `%LOCALAPPDATA%\WhatIf` 中的检查点保持原样，不会自动导入或清理。仍需旧节点时，请先用 v0.5.1 完成本局。用新版继续原版存档时，下次房间存档成功后才会出现第一个新检查点。

After the solo player or host enters a new run and its first checkpoint has been written, verified and indexed, WhatIf scans the same mode, account and profile for **all** older marked runs. This includes archives left behind by a crash or a missing or corrupt previous index. Solo and hosted histories are separate. Creating a lobby, continuing, reloading, rewinding or visiting another node never starts a new sweep.

单人玩家或房主成功进入新局，且首个检查点写入、校验和索引更新均成功后，WhatIf 会扫描同一模式、账号和存档槽下的**所有**旧局归档。即使上次崩溃或旧索引丢失、损坏，也能识别带有有效归属标记的旧局。单人和多人历史相互独立。创建大厅、续局、读档、回溯或进入下一节点都不会发起新的全量清理。

WhatIf deletes individual recognized files with verified ownership. ModStorage handles interrupted writes. Locked files are logged and retried on later successful saves in the same session. The next confirmed new run scans again after a restart. Unrecognized files and nested folders are preserved.

WhatIf 只逐个删除已验证归属的已知文件，写入中断留下的临时文件由 ModStorage 处理。文件被占用时会记录日志，在本次游戏会话后续存档成功后重试。即使重启，下一次确认新局也会再次扫描。未知文件和嵌套目录会保留。

If recovery fails, close the game and copy the entire archive elsewhere before attempting repair. recovery.snapshot contains the latest recovery JSON serialized by the game. Its companion is a binary SHA-256 digest. The mod uses the native backend for active saves. Never blindly overwrite another profile or a newer cloud save.

恢复失败时请退出游戏，先将整个归档复制到其他位置，再尝试修复。recovery.snapshot 是游戏原生序列化的恢复 JSON，旁边的文件为二进制 SHA-256 摘要。活动存档仍由原版后端处理。请勿盲目替换其他存档槽或更新的云存档。

## Build paths and diagnostics / 编译路径与故障排查

The release ZIP only needs extraction. To build from source, use PowerShell with .NET SDK 8 or later and the Windows Steam game installed. Both scripts use the same lookup order — the explicit `-GameDir` argument, the `STS2_GAME_DIR` environment variable, then Steam's registered libraries. Relative paths use the caller's working directory. Project files and output are located relative to the scripts.

发布包只需解压。源码构建需要 PowerShell、.NET SDK 8 或更高版本，以及已安装的 Windows Steam 游戏。两个脚本依次使用显式传入的 `-GameDir`、环境变量 `STS2_GAME_DIR` 和 Steam 登记的游戏库。相对路径以调用脚本时所在的目录为准，项目文件和输出目录根据脚本位置确定。

If automatic discovery finds no game or more than one installation, select the folder containing `release_info.json`. The example below configures the current PowerShell session. To override it for just one command, pass `-GameDir` to that script. An invalid override stops the operation.

若无法自动定位或存在多份安装，请指定含有 `release_info.json` 的游戏根目录。下例只配置当前 PowerShell 会话。单次调用也可用 `-GameDir` 指定目录。显式路径无效时，脚本会停止。

```powershell
$env:STS2_GAME_DIR = Read-Host 'Slay the Spire 2 game folder'
.\build.ps1 -Test -Pack
.\install.ps1 -WhatIf
```

The IDE project requires SDK 9 or later. Start your IDE with `STS2_GAME_DIR` set, or use `dotnet build -p:GameDir="$env:STS2_GAME_DIR"`. Steam discovery runs in the PowerShell scripts only.

直接使用 IDE 项目需要 SDK 9 或更高版本。启动 IDE 前请设置 `STS2_GAME_DIR`，或运行 `dotnet build -p:GameDir="$env:STS2_GAME_DIR"`。只有 PowerShell 脚本会自动查找 Steam 游戏库。

`-WhatIf` previews the installation. Run `.\install.ps1` without it to install the mod.

`-WhatIf` 是 PowerShell 的安装预演参数。要实际安装模组，请运行 `.\install.ps1`。

The installer stops if `mods/WhatIf` already exists. The ZIP includes the manifest, DLL and license. Check %APPDATA%\SlayTheSpire2\logs\godot.log for [WhatIf].

如果 `mods/WhatIf` 已存在，安装脚本会停止。安装包包含清单、DLL 和许可协议。在 %APPDATA%\SlayTheSpire2\logs\godot.log 中搜索 [WhatIf] 查看日志。

## Implementation / 实现说明

| File | Responsibility / 职责 |
|---|---|
| src/Entry.cs | Version guard and Harmony startup / 版本检查与补丁加载 |
| src/Saves.cs | Run identity, async save observation / 游戏局识别及异步存档监听 |
| src/Core/Archive.Bookmarks.cs | Bookmark storage, target authorization and return point / 书签存储、目标校验与返回点 |
| src/UI.Bookmarks.cs | Bookmark editor and restore confirmation / 书签编辑和恢复确认 |
| src/Core/Archive.cs | Immutable payloads, branch pointer, ownership checks / 快照、分支、归属检查 |
| src/Core/Archive.Cleanup.cs | Old run discovery and cleanup retries / 旧局扫描与清理重试 |
| src/Core/ActHistory.cs | Saved maps, route validation and layout comparison / 历史地图、路线校验与布局比对 |
| src/Core/RewindGate.cs | Action and combat readiness, cancellation and timeout / 动作和战斗状态检查、取消与超时 |
| src/CombatInterrupt.cs | Cancel pending combat waits and ignore old hand callbacks / 取消旧战斗的计时等待并忽略旧手牌回调 |
| src/Core/Consensus.cs | Per-request acknowledgement ledger / 分阶段确认 |
| src/Session.cs | Authority, votes, native save packets and barriers / 权限、投票、存档传输、同步屏障 |
| src/Reload.cs | Solo load, multiplayer session preservation, shared verification and recovery / 单人读档、多人连接保持、共用校验和恢复 |
| src/UI.cs | Pause menu, isolated map and voting UI / 暂停菜单、独立地图与投票 |

Both modes share the archive, route validation, recovery snapshot, map and post-load checks. Solo uses RunState.FromSerializable → RunManager.SetUpSavedSingleplayer → NGame.LoadRun. It skips the mod’s voting, network proxy and lobby reconstruction.

两种模式共用归档、路线校验、恢复快照、地图和读档后校验。单人调用 RunState.FromSerializable → RunManager.SetUpSavedSingleplayer → NGame.LoadRun，跳过 Mod 的投票、网络代理和大厅重建。

In multiplayer, the transfer sends a native SerializableRun inside a custom message. Before committing, clients decode and check the run, route, schema and party. Peers synchronize again after cleanup, after setup and after loading. The post-load digest compares selected shared state. It cannot prove that every remote object, private reward or mod-specific field is identical.

通过自定义消息封装原生 SerializableRun。提交前各端解码并核对游戏局、路线、存档版本及玩家名单。清理后、初始化后、加载后分别同步。最终摘要只比较部分共享状态，无法证明每个远端对象、专属奖励和第三方扩展字段完全一致。

## Live acceptance checklist / 游戏内验收

- [ ] Bookmark two phases of one room, rename and restart. Remove one and check the other. 标记同房间两个阶段，改名并续局，删除其中一个并核对另一个。
- [ ] Bookmark E in Act 2. Rewind to Act 1, play to G, restore E and return to G twice. Check route, rewards, next room and both maps. 第二章标记 E，回第一章走到 G，恢复 E 并往返两次，核对路线、奖励、下个房间与地图。
- [ ] In multiplayer, veto a bookmark restore and check the shortcut. Then approve it and return together. 联机否决一次书签恢复并检查返回点，再全员同意并一起返回。
- [ ] On a test profile, save twice, restart the game and continue. Check that both nodes remain selectable and that the legacy folder is unchanged. 使用测试档保存两次，重启游戏并续局。确认两个节点仍可选，旧版目录未变动。

- [ ] Solo and multiplayer, go from Act 3 to Act 1 during combat. Check the target, map, music, rewards and next fight. 单人及多人从第三章战斗回到第一章，核对落点、地图、音乐、奖励和下一场战斗。
- [ ] Decline a cross-act request. Then accept, continue from the menu and enter the next act again. Verify all peers see the new route and the old branch stays hidden. 否决一次跨章申请，再同意回溯、退出续局、重新进入下一章。确认各端路线一致，旧分支不可选。
- [ ] During a fight, play one card. Rewind to an earlier room or the current entry. Check HP, cards, enemy actions and the next turn. Verify that the discarded turn generated no extra checkpoint. 战斗中出一张牌，回到上一节点或本房间入口。核对血量、卡牌、敌人动作及下一回合，确认被放弃的回合没有新增检查点。
- [ ] Rewind during a multi-hit attack, a potion and a card effect, both with and without QuickSL. Check HP after the old animation would have finished and play the first card. 分别在启用和禁用 QuickSL 时，在多段攻击、药水和出牌过程中回溯。等原动画时长过去后核对血量，并打出第一张牌。
- [ ] Request in a shop, an event and a reward. Cancel during preparation and check that input returns. 在商店、事件、奖励阶段申请回溯，准备期间取消并检查操作恢复。
- [ ] With two players, decline during combat and resume. Then accept while one player is resolving an effect. Verify both players reach the target and no old damage carries over. 双人战斗中先否决并继续游戏，再在一人结算效果时全票同意。核对双方落点，确认旧伤害没有继续结算。
- [ ] Solo A → B → C. Cancel once, rewind C → A, play another room, exit and continue. Check the branch, HP, rewards and inputs. 单人经过三个节点，先取消一次，再从 C 回到 A。打完下一间后退出续局，核对分支、血量、奖励和输入。
- [ ] Switch modes and start new runs in both directions. Verify that only the matching archive gets cleaned. 分别切换到另一模式并开新局，核对只清理同模式旧档。
- [ ] Two clients load the same mod, no initialization errors, host alone sees the button. 两端加载无报错，只有房主看到按钮。
- [ ] Visit A → B → C. Check entry and post-room labels, cancellation, controller focus and no route vote from history. 经过三个节点，核对存档阶段、取消、手柄焦点及地图输入隔离。
- [ ] Verify one veto, a 30-second timeout, host cancellation and a disconnect before commitment. 验证拒绝、超时、房主取消和提交前断线。
- [ ] Rewind C → A. Verify HP, decks, relics, per-player rewards, RNG, first action and next room. 从 C 回到 A，核对血量、卡组、遗物、各玩家奖励、随机数、首个操作和下一房间。
- [ ] Repeat ten times and include a shop, event and reward. Check for duplicate callbacks, hangs and divergence. 重复十次，覆盖商店、事件和奖励，检查重复回调、卡死与不同步。
- [ ] Exit and continue, verify branch persistence, then start a separate new hosted run and check cleanup. 退出续局验证分支，最后成功进入下一局验证清理。
- [ ] On disposable data only, test cloud reconciliation and forced interruption. 仅用临时数据验证云同步及强制中断。
