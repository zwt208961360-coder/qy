# 邪道 · 雾都线 第四章 · 断云谷夺丹（趁火打劫）

## 剧情

风雨楼的屠九在断云谷里给撼山兕喂了三年血食（活人），想等兽丹成熟后摘走。丹快熟的时候，青云的林霜正好带四名执旗弟子和心灯庙两名僧人进谷围猎（正道第四章）。陆沉这次没来。

墨寒奉楼主之命，带着屠九和血羽鸦藏在西坡的岚气里。他们要等正道把撼山兕的玄甲剥光、打到重伤破围的那一刻，再伸手夺丹，然后从西岭垭口交给雾都的接应。这颗丹是给雾都一位老祖冲击元婴用的。

这一章和正道第四章的尾声是同一件事：兽穴里留下的血羽牌子，就是屠九来不及取走的那块。

## 玩法

三方混战：

| 阵营 | 成员 |
|---|---|
| Team.Player | 墨寒（结丹圆满，风雨楼三层功法）、屠九（雾都筑基）、血羽鸦 |
| Team.Enemy | 林霜（结丹中期）、青云四名执旗弟子、心灯庙了尘与了因。直接复用正道第四章的名单和围猎 AI |
| Team.Wild（新增阵营） | 撼山兕（兽身加四块玄甲）。它与两方都敌对，不计入 EAlive |

关卡分四个阶段：

1. **潜伏。** 正道的 AI 看不见墨寒一行（CanSee 被屏蔽），墨寒的同伴也不会去招惹正道。察觉度的规则：
   - 每名正道每秒按距离累积察觉度。神识范围按境界计（结丹 90 米、筑基 45 米），肉眼范围 16 米。
   - 身在岚气里，神识范围乘 0.42、肉眼减半；身在自家聚云里，神识范围乘 0.35（明镜台例外）。
   - 蛰伏状态下，神识完全察觉不到你，但贴到肉眼范围内仍会被看见。
   - 正道忙着围兽时乘 0.6；林霜乘 1.15；有旗被污过（警觉）后乘 1.35。
   - 墨寒一行打兽时，附近的正道会听到动静。
   - 察觉度满 1 即暴露。暴露后林霜与了尘转来对付你们，其余人继续围兽。如果兽正在破围奔逃，林霜也只能先去拦兽。
2. **（可选）污旗。** 落地站到旗座旁读条 2.5 秒，旗座被血煞印污掉后再也插不上旗。如果困兽阵已经成形，会当场破阵。污旗会发出较大的动静，也会让正道进入警觉状态。
3. **截杀与夺丹。**
   - 兽血量降到破围线后会逃回兽穴。逃进兽穴算失败。
   - 屠九的血哨能让兽僵住 6 秒，只能用一次，而且屠九必须活着。
   - 兽死后妖丹出体。墨寒要落地站在丹旁读条 3.5 秒；林霜会同时奔过去封丹，读条 8 秒。
   - 两边读条时挨打，进度都会减半。
   - 抢到丹后强制暴露，正道全员追杀墨寒。
4. **脱身。** 携丹飞到西岭垭口 22 米范围内即胜利，余下的追兵就此退场。垭口在谷西南的岭肩 (-100, 170)，地面高约 87 米，离兽死处约 300 米。
   - 妖丹很沉：携丹时墨寒的身法乘 0.42。
   - 夺丹的一刹那，屠九（如果还活着）撒出血雾，正道 3 秒内看不见墨寒一行。
   - 之后只有林霜与了尘追出谷（两人都倒下时由了因补上）。筑基弟子守着兽尸和伤者，墨寒不贴到 18 米内、不打他们，他们就顾不上。兽死之后、夺丹之前，也按这条规则。
   - 蛰伏可以甩脱飞剑锁定。追逐一般持续 30～45 秒。

失败条件：墨寒战死、林霜先把丹封走、或者撼山兕逃回兽穴。

## 结局拼接

尾声按以下顺序拼接（GameApp.Evil4.cs 的 Evil4Outro）：

1. end_base
2. （屠九阵亡时）end_tujiu_dead
3. end_seen 或 end_unseen：取决于夺丹之前是否已经暴露
4. end_lin_dead 或 end_lin_alive
5. （正道殒命 3 人及以上时）end_heavy
6. （污过旗时）end_taint
7. （有人死在墨寒一行手里时，林霜除外）end_killed，{0} 替换为名单
8. （血羽鸦阵亡时）end_crow_dead
9. epilogue

屠九阵亡后，他在其余段落里的台词改由“雾都接应”来说。

## 数值

数值都在 Core/Sim/Sim.Evil4.cs 的 static class E4 里：

| 类别 | 数值 |
|---|---|
| 兽 | 气血 ×0.62，伤害 ×1.0，奔逃速度 ×0.8 |
| 节奏 | 正道打兽伤害 ×1.45（PARTY_DMG_K），破围线 0.25（ENRAGE_K）。只作用于邪道第四章，通过 HuntState.PartyDmgK / EnrageK 传入；正道第四章仍是 1 和 HB.ENRAGE_K |
| 携丹 | 身法 ×0.42（LADEN_SPD），血雾 3 秒（VEIL_T），追兵为林霜与了尘（Evil4Chaser） |
| 察觉 | 累积 0.55，衰减 0.07/秒 |
| 视线 | 肉眼 16 米，岚气 ×0.42，自家云 ×0.35，围兽中 ×0.6，警觉 ×1.35 |
| 动静 | 每点伤害 1/160，单次 0.01～0.1，70 米内全额 |
| 污旗 | 读条 2.5 秒，范围 4.6 米，动静 +0.25（55 米内有正道时） |
| 夺丹 | 范围 4.5 米，墨寒读条 3.5 秒，正道读条 8 秒，挨打进度 ×0.5 |
| 同伴出手 | 墨寒对兽的仇恨超过 25，或已暴露、兽已破围、兽已死 |
| 专注 | 兽破围后，还在追兽的正道只在 18 米内、或 5 秒内被墨寒一行打过时，才会去理会墨寒一行 |
| 血哨 | 60 米，6 秒 |
| 垭口 | (-100, 170)，半径 22 米 |
| 潜伏点 | (-98, -62) |

岚气共 9 处，高度上限 12 米，坐标见 E4.Fog。另外，HB.HIT_CAP_RIVAL = 600：在这一章里，单次打兽的伤害上限是 600。

## 文件

新建：

- `UnityProject/Assets/_Qingyun/Core/Sim/Sim.Evil4.cs`：玩法主体
- `UnityProject/Assets/_Qingyun/Core/Ai/AiBrain.Evil4.cs`
- `UnityProject/Assets/_Qingyun/Game/GameApp.Evil4.cs`：入口、对白、HUD、结局、AutoShot
- `UnityProject/Assets/_Qingyun/Game/Evil4View.cs`：岚气、妖丹与取丹圈、污旗血光、垭口光柱
- `UnityProject/Assets/_Qingyun/Data/evil4_lines.json`（StreamingAssets 下有同名副本）
- `CoreTests/Tests/Evil4Tests.cs`（10 项）

通用化改动：

- **Sim.Hunt.cs**：
  - HuntState 增加 BeastTeam、PartyTeam、Rival、DmgK、RunK、OnPartHit。
  - 新增 SetupHuntBeast，供两个第四章共用。
  - 旗座增加 Tainted 与 TaintProgress。
  - Rival 模式下不出正道提示，失败走 EvilFail。
- **Model.cs**：Team 枚举增加 Wild。
- **Hunt.Tune.cs**：增加 HIT_CAP_RIVAL。

一行钩子：

| 文件 | 钩子 |
|---|---|
| Sim.Evil.cs StartEvilFight | `StartEvil4()` |
| AiBrain.Flee.cs | `AiEvil4` |
| Sim.Defense.cs CanSee | `Evil4Masked` |
| Sim.Hooks.cs | `Evil4Damage` |
| GameApp.cs OnGUI | `DrawEvil4Hud` |
| GameApp.Hunt.cs DrawHuntHud | 在第四章（Evil4On）时让出 HUD |
| GameApp.Evil.cs | 第四章入口；第三章胜利时解锁第四章（PlayerPrefs 键 `QY_EVIL_UNLOCK4`）并在结算面板加“下一章”按钮 |
| GameApp.Journey.cs | 标题页邪道子菜单增加第四章按钮和说明 |
| AutoShot.cs | 分发 `evil4` / `ev4*` 指令 |
| Sim.Movement.cs | 携丹减速 `Evil4Laden` |
| Sim.Hunt.cs HuntBrain / HuntDamage | `H.EnrageAt` / `H.PartyDmgK` |
| GameAudio.cs FightFirst | 两个第四章的首曲 |

## AutoShot 指令

| 指令 | 作用 |
|---|---|
| `evil4 [intro]` | 开第四章；默认跳过开场对白 |
| `ev4unlock [0]` | 解锁第四章；带 0 则撤销解锁 |
| `ev4info` | 输出当前状态 |
| `ev4expose` | 立即暴露 |
| `ev4beast hp k` / `ev4beast enrage` / `ev4beast kill` | 设置兽身血量比例 / 直接进入破围 / 兽身剩 1 点血，下一击即死 |
| `ev4tp x z [h]` | 墨寒瞬移 |
| `ev4taint i [进度]` | 墨寒站到第 i 面旗旁并设置污旗进度 |
| `ev4danstand` | 墨寒站到妖丹旁 |
| `ev4grab` | 夺丹读条直接到 0.99 |
| `ev4win` | 墨寒传到垭口 |
| `ev4fail` | 林霜封丹进度直接到 0.99 |

镜头可以沿用正道第四章的 `huntcam` 指令。

## 离线模拟

工具在 scratchpad 的 evil4sim 目录。墨寒由脚本机器人代打：潜伏，兽破围后截杀，夺丹，再飞往垭口。各 20 个种子：

| 打法 | 结果 | 平均时长 |
|---|---|---|
| 不污旗 | 胜 19、战死 1 | 159 秒 |
| 污一面旗 | 胜 14、战死 5、兽逃回兽穴 1 | 188 秒 |

兽平均在第 102 秒破围（不污旗时 84～140 秒）。兽死后约 10 秒夺丹到手，携丹脱身平均 33 秒（19～47 秒）。正道平均折损约 2.4 人。

节奏调整之前的数据：胜 19/20 与 12/20，破围在 150～285 秒，脱身只要 8～10 秒。

机器人在脱身阶段交给 AI 大脑防守，遇追兵会蛰伏，模拟真人玩家。

## 配乐

GameAudio.FightFirst 里：

- 正道第四章 hunt_beast：塞外战场
- 邪道第四章 evil_hunt：赤黑诀别
