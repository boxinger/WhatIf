# NodeRewind · 节点回溯 0.4.1

Experimental mod for **Slay the Spire 2 v0.115.0** on Windows Steam. Supports single-player and multiplayer. In multiplayer, everyone needs the same version. No QuickSL, BaseLib or separate server is required.

适用于 Windows Steam 版《杀戮尖塔 2》**v0.115.0** 的实验版，支持单人和多人游戏。联机时全员须安装相同版本。无需 QuickSL、BaseLib 或额外服务器。

**Test with a disposable profile first.** Confirming a rewind can replace the active save for that mode. Back up important saves separately. Offline checks cover Harmony hooks, native saves in memory, mode isolation, archive integrity, voting and packet serialization. Scene transitions, rewards, live multiplayer, cloud behavior and recovery still need in-game validation.

**请先用独立测试存档。** 确认回溯后，游戏可能改写当前模式的活动存档，请另行备份重要存档。离线检查覆盖 Harmony 补丁、内存中的原版存档读写、模式隔离、归档完整性、投票和网络序列化。场景切换、奖励恢复、实际联机、云同步和故障恢复仍需实机验证。

## Install and use / 安装与使用

1. Close the game. When upgrading, move the old NodeRewind folder outside mods. Extract NodeRewind-0.4.1.zip into mods. Confirm that mods/NodeRewind contains NodeRewind.dll and NodeRewind.json directly. Disable other reload mods during testing.

   退出游戏。升级时先把原有 NodeRewind 文件夹移出 mods，再把 NodeRewind-0.4.1.zip 解压到 mods。确认 mods/NodeRewind 下直接放着 NodeRewind.dll 和 NodeRewind.json。测试时请停用其他读档类 Mod。

2. Start or continue a standard run with saving enabled. Once a checkpoint exists, you can request a rewind from an unfinished room, including during combat. Finish any active targeting first. The solo player or host opens **Esc → Rewind to Node**. Green nodes have checkpoints. Brackets mark the current node. Select a node and a save phase. The mod can only offer checkpoints it recorded.

   开始或继续允许存档的标准游戏。已有检查点后，即使当前房间尚未完成或战斗仍在进行，也可以申请回溯。若正在选择目标，请先退出选择。单人玩家或房主按 **Esc → 节点回溯**。绿色节点有检查点，方括号标明当前节点。选择目标和存档阶段。只能回到 Mod 实际记录过的检查点。

3. **Solo** — Choose Rewind here. You can cancel in the picker or while waiting for an action to finish. The mod verifies the target and backs up the latest native save before switching scenes. If loading fails after the switch begins, it attempts to return to the menu and restore the previous save for Continue.

   **单人** — 点击「确认回溯」，无需投票。选择节点时或等待动作结束时可取消。切换场景前会验证目标并备份最近的原版存档。如果开始切换后加载失败，Mod 会尝试返回主菜单并恢复之前的存档，以便续局。

4. **Multiplayer** — The host requests a rewind. Every other player must agree within 30 seconds. After unanimous agreement, each machine must finish pending actions and acknowledge readiness. A veto, timeout, disconnect or failed preparation cancels the request. A failure after the switch starts may disconnect the party. The host attempts to restore the last save for manual continuation.

   **多人** — 房主发起申请，其他玩家须在 30 秒内全员同意。全票通过后，每台机器需完成动作结算并确认就绪。拒绝、超时、掉线或准备失败会取消申请。开始切换后若发生故障，可能断开连接。房主会尝试恢复切换前的存档，以便手动续局。

### Earlier acts / 历史章节

The tabs above the map open on the current act. To return from Act 3 to Act 1, choose Act 1, select a green node and check the act, floor and phase before confirming. In multiplayer, these details also appear on the ballot. After a successful load, old Act 2 and Act 3 checkpoints stay on disk but disappear from the picker. Reaching Act 2 again starts a new route from your chosen checkpoint.

地图上方的标签默认选中当前章节。从第三章回到第一章时，先选第一章，再选绿色节点。确认前核对章节、楼层和存档阶段。联机投票也会显示这些信息。读档成功后，原第二、三章的检查点保留在磁盘上，但从选择器中隐藏。再次进入第二章时，新路线接在所选检查点之后。

The archive format is unchanged from v0.3.0. Each past act uses its newest compatible snapshot to reconstruct a read-only map. Future acts and acts without a compatible map are disabled. Install v0.4.1 on every machine before playing together.

沿用 v0.3.0 归档格式。历史章节使用该章最近一份兼容快照还原只读地图。尚未到达或缺少可用地图的章节不可选。联机前请全员更新至 v0.4.1。

### Unfinished rooms / 未完成的房间

Rewinding discards unsaved room progress. The mod copies the last compatible native save for recovery without forcing another save of the room you leave. Native autosaves continue normally. Loading can replace the active slot with the chosen checkpoint. If recovery is needed, the last saved room boundary is the fallback. Unsaved turns cannot be recovered.

回溯会放弃房间内未保存的进度。Mod 只复制已有的兼容原版存档用于故障恢复，不强制保存即将放弃的房间。原版自动存档照常进行，读档可能将活动存档改为所选检查点。故障恢复最多回到此前的原版存档时机，无法恢复未保存的战斗回合。

Preparation waits up to 30 seconds for two consecutive idle frames. In combat, wait for the player turn. Scene transitions, targeting, pending defeat and end screens block requests. If a card or effect needs input, cancel the wait, finish the choice and retry. A multiplayer vote has its own 30-second timer. The vote overlay blocks gameplay shortcuts but ongoing effects can still resolve.

准备阶段最多等待 30 秒，需要连续两帧没有待处理动作。战斗中还要等到玩家回合。切换场景、选择目标、即将进入死亡结算和终局画面期间无法申请。如果某个效果需要手动选择，请取消等待、完成选择再重试。多人投票有独立的 30 秒计时。投票界面会拦截游戏快捷键，已开始的效果仍可继续结算。

If recovery is needed, check the save before starting a new run. To uninstall, close the game and move only the NodeRewind folder outside mods.

需要恢复存档时，先检查恢复结果再开新局。卸载时退出游戏，仅将 NodeRewind 文件夹移出 mods。

## Checkpoints / 检查点

The solo player or host archives complete native saves locally. You can select recorded room boundaries across all acts on the active route. You cannot rewind to an arbitrary turn or animation. Rewinding changes the active branch. Old branches stay on disk until cleanup. Profile progress, unlocks and achievements do not rewind.

单人玩家或房主在本机归档完整原版存档。可选择本局活动路线中各章节的房间存档点，无法定位到任意回合或动画帧。回撤后更新当前分支，旧分支保留到清理时。账号进度、解锁和成就不随之回退。

```text
%LOCALAPPDATA%\NodeRewind\singleplayer\<account-id>\<profile-id>\
%LOCALAPPDATA%\NodeRewind\<host-id>\<profile-id>\

Both layouts / 两种模式的目录结构
  current.json
  <run-id>\
    .noderewind
    <checkpoint-id>.json
    <checkpoint-id>.nr
    recovery.nr
    recovery.sha256
```

Cleanup is scoped to the same mode, account and profile. It requires successful entry into a new run and a verified native checkpoint. Solo and hosted histories never prune each other. Continuing, reloading, leaving a lobby or joining another host does not delete history. If identity or ownership is unclear, an older archive may be retained.

清理范围限定为同一模式、账号和存档槽。只有成功进入新局且首个检查点验证通过才会清理。单人新局和多人新局不会互相清理历史。续局、读档、退出大厅、加入其他房主都不会触发删除。身份或归属不明确时可能保留旧目录。

If recovery fails, close the game and copy the entire archive elsewhere before attempting repair. recovery.nr contains the latest recovery JSON serialized by the game. Its companion is a binary SHA-256 digest. The mod uses the native backend for active saves. Never blindly overwrite another profile or a newer cloud save.

恢复失败时请退出游戏，先将整个归档复制到其他位置，再尝试修复。recovery.nr 是游戏原生序列化的恢复 JSON，旁边的文件为二进制 SHA-256 摘要。活动存档仍由原版后端处理。请勿盲目替换其他存档槽或更新的云存档。

## Build and test / 构建和测试

The release ZIP only needs extraction. To build from source, use PowerShell with .NET SDK 8 or later and the Windows Steam game installed. Both scripts use the same lookup order — the explicit `-GameDir` argument, the `STS2_GAME_DIR` environment variable, then Steam's registered libraries. Relative paths use the caller's working directory. Project files and output are located relative to the scripts.

发布包只需解压。源码构建需要 PowerShell、.NET SDK 8 或更高版本，以及已安装的 Windows Steam 游戏。两个脚本依次使用显式传入的 `-GameDir`、环境变量 `STS2_GAME_DIR` 和 Steam 登记的游戏库。相对路径以调用脚本时所在的目录为准，项目文件和输出目录根据脚本位置确定。

```powershell
.\build.ps1 -Test -Pack
.\install.ps1 -WhatIf
.\install.ps1
```

If automatic discovery finds no game or more than one installation, select the folder containing `release_info.json`. The example below configures the current PowerShell session. To override it for just one command, pass `-GameDir` to that script. An invalid override stops the operation.

若无法自动定位或存在多份安装，请指定含有 `release_info.json` 的游戏根目录。下例只配置当前 PowerShell 会话。单次调用也可用 `-GameDir` 指定目录。显式路径无效时，脚本会停止。

```powershell
$env:STS2_GAME_DIR = Read-Host 'Slay the Spire 2 game folder'
.\build.ps1 -Test -Pack
.\install.ps1 -WhatIf
```

The IDE project requires SDK 9 or later. Start your IDE with `STS2_GAME_DIR` set, or use `dotnet build -p:GameDir="$env:STS2_GAME_DIR"`. Steam discovery runs in the PowerShell scripts only.

直接使用 IDE 项目需要 SDK 9 或更高版本。启动 IDE 前请设置 `STS2_GAME_DIR`，或运行 `dotnet build -p:GameDir="$env:STS2_GAME_DIR"`。只有 PowerShell 脚本会自动查找 Steam 游戏库。

The installer refuses to overwrite an existing NodeRewind folder. The ZIP includes only the manifest and DLL. Check %APPDATA%\SlayTheSpire2\logs\godot.log for [NodeRewind].

安装程序遇到已存在的 NodeRewind 文件夹会停止。安装包只包含清单和 DLL。在 %APPDATA%\SlayTheSpire2\logs\godot.log 中搜索 [NodeRewind] 查看日志。

## Implementation / 实现说明

| File | Responsibility / 职责 |
|---|---|
| src/Entry.cs | Version guard and Harmony startup / 版本检查与补丁加载 |
| src/Saves.cs | Run identity, async save observation / 游戏局识别及异步存档监听 |
| src/Core/Archive.cs | Immutable payloads, branch pointer, ownership checks / 快照、分支、清理 |
| src/Core/ActHistory.cs | Saved maps, route validation and layout comparison / 历史地图、路线校验与布局比对 |
| src/Core/RewindGate.cs | Action and combat readiness, cancellation and timeout / 动作和战斗状态检查、取消与超时 |
| src/Core/Consensus.cs | Per-request acknowledgement ledger / 分阶段确认 |
| src/Session.cs | Authority, votes, native save packets and barriers / 权限、投票、存档传输、同步屏障 |
| src/Reload.cs | Solo load, multiplayer session preservation, shared verification and recovery / 单人读档、多人连接保持、共用校验和恢复 |
| src/UI.cs | Pause menu, isolated map and voting UI / 暂停菜单、独立地图与投票 |

Both modes share the archive, route validation, recovery snapshot, map and post-load checks. Solo uses RunState.FromSerializable → RunManager.SetUpSavedSingleplayer → NGame.LoadRun. It skips the mod’s voting, network proxy and lobby reconstruction.

两种模式共用归档、路线校验、恢复快照、地图和读档后校验。单人调用 RunState.FromSerializable → RunManager.SetUpSavedSingleplayer → NGame.LoadRun，跳过 Mod 的投票、网络代理和大厅重建。

In multiplayer, the transfer sends a native SerializableRun inside a custom message. Before committing, clients decode and check the run, route, schema and party. Peers synchronize again after cleanup, after setup and after loading. The post-load digest compares selected shared state. It cannot prove that every remote object, private reward or mod-specific field is identical.

通过自定义消息封装原生 SerializableRun。提交前各端解码并核对游戏局、路线、存档版本及玩家名单。清理后、初始化后、加载后分别同步。最终摘要只比较部分共享状态，无法证明每个远端对象、专属奖励和第三方扩展字段完全一致。

## Live acceptance checklist / 游戏内验收

- [ ] Solo and multiplayer, go from Act 3 to Act 1 during combat. Check the target, map, music, rewards and next fight. 单人及多人从第三章战斗回到第一章，核对落点、地图、音乐、奖励和下一场战斗。
- [ ] Decline a cross-act request. Then accept, continue from the menu and enter the next act again. Verify all peers see the new route and the old branch stays hidden. 否决一次跨章申请，再同意回溯、退出续局、重新进入下一章。确认各端路线一致，旧分支不可选。
- [ ] During a fight, play one card. Rewind to an earlier room or the current entry. Check HP, cards, enemy actions and the next turn. Verify that the discarded turn generated no extra checkpoint. 战斗中出一张牌，回到上一节点或本房间入口。核对血量、卡牌、敌人动作及下一回合，确认被放弃的回合没有新增检查点。
- [ ] Request during enemy actions, a shop, an event and a reward. Cancel during preparation and check that input returns. 在敌人行动、商店、事件、奖励阶段发起回溯，准备期间取消并检查操作恢复。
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

