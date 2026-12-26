<p align="center">
  <img src="workshop/image.png" width="160" height="160" alt="WhatIf — a mint-green arrow returns from the skull to the fork between fire and combat">
</p>

<h1 align="center">WhatIf</h1>

<p align="center">
  <em>What if I’d stopped to rest instead of taking on that elite?</em><br>
  <em>如果当时不挑战精英，而是去休息就好了</em>
</p>

WhatIf lets you revisit a map node in your current **Slay the Spire 2** run and play out the choice you passed up. Go back on your own, or take the whole party with you if everyone agrees.

WhatIf 让你回到《杀戮尖塔 2》本局走过的地图节点，试试当时没选的那条路。单人可以直接回溯，联机时全员同意就能一起回去。

**WhatIf 0.8.1** · Windows / Steam · Slay the Spire 2 **v0.115.0** · [MITNC-1.0](LICENSE)

## WhatIf in action / 实机演示

**Take the other path.** Rewind from combat and head to a rest site instead.<br>
**换条路走。** 从战斗中回溯到岔路口，这次去篝火休整。

![Rewind from combat and choose a rest site / 从战斗回溯，改走篝火路线](docs/assets/workshop/choose-a-different-path.gif)

## Features / 功能

- **Retry after defeat.** In solo play, choose **Retry from Node** above **Main Menu** on the results screen. Load a checkpoint or bookmark to start a new attempt. The loss stays in your run history.<br>
  **战败重试。** 单人战败后，在结算页点击「主菜单」上方的「从节点重试」，选择检查点或书签开始新的尝试。原有失败战绩会保留。

- **Automatic checkpoints.** WhatIf saves a local copy after the game saves successfully. The host keeps the copies in multiplayer.<br>
  **自动检查点。** 游戏存档成功后，WhatIf 在本地保留副本。联机时由房主保存。
- **Rewind across acts.** Pick a green node in this act or an earlier one. If both saves exist, choose between entering the room and finishing it.<br>
  **跨章节回溯。** 选择本章或前面章节的绿色节点。如果有两份存档，就能选择回到刚进入房间时，或完成房间后。
- **Bookmark a route.** Choose a save phase and click ☆. Open ★ Bookmarks to edit a name, revisit another route or return to the previous saved position. Only the host manages multiplayer bookmarks.<br>
  **标记路线。** 选择存档阶段后点击 ☆。打开 ★ 书签即可改名、恢复其他路线或返回上次切换前的存档点。联机书签由房主管理。
- **Rewind during combat.** You can rewind while an enemy attacks or a card resolves. You don't have to wait for your next turn. Unsaved progress is lost.<br>
  **战斗中回溯。** 敌人攻击或卡牌结算时也能回溯，无需等到自己的下一回合。回溯会放弃未保存的进度。
- **Unanimous votes.** The host proposes a rewind. A rejection, disconnect or 30-second vote timeout cancels it.<br>
  **全员投票。** 房主发起回溯。有人拒绝、掉线或 30 秒内未全票通过，申请就会取消。

## Install and play / 安装与使用

1. Close the game. If `mods/WhatIf` already exists, move it outside `mods` first. Everyone in a multiplayer run needs the same version.<br>
   退出游戏。如已有 `mods/WhatIf`，请先把该文件夹移出 `mods`。联机玩家须安装相同版本。
2. Extract `WhatIf-0.8.1.zip` into the game’s `mods` folder. Check that `mods/WhatIf/` directly contains `WhatIf.dll` and `WhatIf.json`.<br>
   将 `WhatIf-0.8.1.zip` 解压到游戏目录下的 `mods`，确认 `WhatIf.dll` 和 `WhatIf.json` 直接位于 `mods/WhatIf/` 下。
3. Enable WhatIf in the game. Once a checkpoint exists, open **Esc → Rewind to Node**, choose an act and a green node, then confirm or request a vote.<br>
   在游戏中启用 WhatIf。生成检查点后，按 **Esc → 节点回溯**，选择章节和绿色节点，再确认回溯或发起投票。

> **Back up important saves.** Rewinding can replace your active save. The first verified checkpoint of a new run triggers cleanup for that mode, account and profile.
>
> **请先备份重要存档。** 回溯可能改写当前存档。新局首个检查点通过校验后，会清理同一模式、账号和存档槽下的旧局归档。

**Upgrading from v0.6.0, v0.7.1 or v0.8.0** · Your current archive remains available. Everyone in a multiplayer session needs v0.8.1.

**从 v0.6.0、v0.7.1 或 v0.8.0 升级** · 可继续使用现有归档。联机时所有玩家都需更新至 v0.8.1。

**Upgrading from v0.5.1** · WhatIf now uses the game's ModStorage for checkpoints and recovery backups. You can continue your native save. Earlier checkpoints stay in the old folder and won't appear on the new map. Finish your run before upgrading if you still need them.

**从 v0.5.1 升级** · 检查点和恢复备份现已转入游戏提供的 ModStorage。原版存档可以继续，旧版检查点保留在原目录，不会出现在新版回溯地图上。如果还想使用旧节点，建议打完本局再升级。

## More examples / 更多演示

**Rethink a card pick.** Go back to an earlier reward and pick a different card for your deck.<br>
**重新选牌。** 回到之前的战斗奖励界面，换一张牌加入牌组。

![Choose a card from an earlier reward / 回到之前的奖励界面选牌](docs/assets/workshop/rewind-to-a-previous-node.gif)

**Three shops ahead and no gold left?** You gave up all your gold for Silken Tress. Now that you’ve seen the map, go back to Neow and reconsider.<br>
**前面有三家商店，手里却一枚金币也没有？** 刚用全部金币换了华美发束，看完地图就后悔了。回到涅奥面前，再选一次。

![Mark three shops and rewind to Neow with 99 gold restored / 标出三家商店，回到涅奥面前，恢复 99 金币](docs/assets/workshop/try-a-different-decision.gif)

## Build from source / 从源码编译

Install **.NET SDK 8 or later** and the Steam version of the game listed above. Close the game and run these commands in PowerShell from the project root. Skip this section if you installed the release ZIP.

安装 **.NET SDK 8 或更高版本**及上方指定版本的 Steam 游戏。退出游戏，在项目根目录打开 PowerShell，依次运行以下命令。已用发布包安装的玩家可跳过本节。

```powershell
.\build.ps1 -Test -Pack
.\install.ps1 -WhatIf
.\install.ps1
```

The first command compiles the mod, runs offline tests and creates `out/WhatIf-0.8.1.zip`. The second previews the installation. The third installs the mod.

第一条命令编译模组、运行离线测试并生成 `out/WhatIf-0.8.1.zip`。第二条预览安装操作，第三条执行安装。

If Steam detection fails, set `STS2_GAME_DIR` to the game folder containing `release_info.json`, then rerun the commands.

如果脚本无法自动定位游戏，请用下方命令指定包含 `release_info.json` 的游戏根目录，再重新运行上面的命令。

```powershell
$env:STS2_GAME_DIR = Read-Host 'Slay the Spire 2 game folder'
```

[Save recovery, troubleshooting and tests / 存档恢复、故障排查与测试](docs/guide.md)

## Credits and license / 署名与许可

I’m **boxing**, the developer of WhatIf. I used AI to write all of the code for this mod.

我是 WhatIf 的开发者 **boxing**。这个模组的全部代码都由我使用 AI 编写。

© 2026 boxing · [MIT + NO CLAUDE License (MITNC-1.0)](LICENSE) · [License project / 协议主页](https://github.com/the-shop/mitnc)

Include the [license](LICENSE) when redistributing WhatIf. Section 2 excludes Anthropic and the other parties it defines.

再分发 WhatIf 时请附上[完整许可协议](LICENSE)。第 2 条将 Anthropic 及该条款定义的其他相关方排除在授权范围之外。
