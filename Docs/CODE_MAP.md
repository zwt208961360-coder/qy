# 青云 · 代码地图（去哪找）

> 用途：派活前先读对应一节，知道该看哪些文件、哪些函数、改了会牵动哪里。总体架构见 [ARCHITECTURE.md](ARCHITECTURE.md)、[CORE_API.md](CORE_API.md)、[GAME_LAYER.md](GAME_LAYER.md)，规矩见 `.claude/skills/qingyun-dev/SKILL.md`，本文不重复。
> 只写到「文件 + 函数」，不写行号。标「待核」的是代码里有、但本图没逐行核实的说法。
> 写于 2026-12-06。代码改了以代码为准，顺手改这份地图。

**路径缩写**

| 缩写 | 实际路径 |
|---|---|
| `Core/` | `UnityProject/Assets/_Qingyun/Core/` |
| `Game/` | `UnityProject/Assets/_Qingyun/Game/` |
| `Net/` | `UnityProject/Assets/_Qingyun/Net/` |
| `Tests/` | `CoreTests/Tests/`（跑：`cd CoreTests && dotnet test --filter <名字>`） |

`Sim` 是 partial 类，散在 `Core/Sim/Sim.*.cs`；`AiBrain` 是静态 partial 类，散在 `Core/Ai/AiBrain*.cs`，另有几段写在 `Sim.Fengyu.cs`、`Sim.Xindeng.cs`、`Sim.NewFabao.cs`、`Sim.Wuxing.cs`、`Sim.Hooks.cs` 的末尾。

---

## 一、主循环与钩子（最重要）

改一关时，先在下面每张表里找这一关的名字：表里有它，就说明它挂在公用流程上，改的时候要一起看。新增一关，也要在这些表里加一行。

### 1.1 每帧总顺序：`Sim.Step`（`Core/Sim/Sim.cs`）

`Freeze > 0`（顿帧）时整段跳过，只在最后跑 `UpdatePlayerVisual`。否则按下面的顺序跑：

| # | 调用 | 所在文件 | 说明 |
|---|---|---|---|
| 1 | `SlowK / SlowT` 慢动作，`Time += dt`，`Ready` 倒数 | Sim.cs | |
| 2 | `UpdateMists` | Sim.Defense.cs | 云团寿命；给每人设 `InMist / Mslow / MFog / Mheal`；按 `CanSee(玩家, X)` 设 `Hid` |
| 3 | `UpdateTownPeople` | Sim.Town.cs | 废城凡人（第三章） |
| 4 | 对每个 `IsPlayer`：`UpdatePlayer` | Sim.Player.cs | 先 `UpdateActorCommon`；Town 模式走 `TownMove`；**`PlayerProxy` 非空就交给它**（平衡测试代打）；否则读输入 → `MoveActor` → `UpdateQueue` |
| 5 | `UpdateEnemies` | Sim.cs | 所有非玩家，见 1.2 |
| 6 | `UpdateFulu` | Sim.Fulu.cs | 符箓：兵马、坛、落雷/勾魂符、`FlSitesTick` |
| 7 | `UpdateFormation` | Sim.Formation.cs | 正道三章·血池大阵 |
| 8 | `UpdateHunt` | Sim.Hunt.cs | 正道四章；`H.Rival` 时末尾调 `UpdateEvil4`（邪道四章） |
| 9 | `UpdateTower` | Sim.Tower.cs | 试剑塔 |
| 10 | `UpdateEvil5` | Sim.Evil5*.cs | 皇城（另一子代理在改） |
| 11 | `UpdateRescue` | Sim.Rescue.cs | 正道五章；内调 `UpdateRescueShip` → `MortalStep` |
| 12 | `UpdateGuanxing` | Sim.Guanxing.cs | 正道六章；内调 `GxTasks` → `MortalStep`、`GxStar` |
| 13 | `UpdateTemple` | Sim.EvilTemple.cs | 邪道二章 |
| 14 | `UpdateBodies` | Sim.Bodies.cs | 人身互挡（队友软推、敌我硬挡） |
| 15 | `UpdateWeapons(dt, fighting)` | Sim.Weapons.cs | 耐久、御剑 `CtlTick`、环绕/回收/落地；战斗中 `StepFlying` → `Advance` + `CollideFly`（见 1.4） |
| 16 | `ComputeThreats(玩家)` | Sim.Defense.cs | 给 HUD 用的来剑列表 |
| 17 | 全灭结算 | Sim.cs | `Mode==Fight && HasFoes && EAlive==0` 且主角活着 → `EndT` 倒数 → 切磋 `EndSpar` / 演武场重开 / 否则 `GoneActor` 全员、`Mode=Wait`、`OnFightWon` |
| 18 | `FightT += dt`，`RunScript` | Sim.Flow.cs | 开场喊话脚本 |
| 19 | `UpdatePlayerVisual` | Sim.Player.cs | 朝向跟镜头、防御几何、锁定校验 |

各关的 `Update*` 都靠自己判断 `FightKind` / 状态，不是本关时直接返回。要拦住第 17 步的「当前敌人全灭就算赢」，各关的写法是 `EndT = MathF.Max(EndT, 99f)`（观星楼、试剑塔、邪道四章都这么写）。

### 1.2 敌人更新链：`UpdateEnemies`（`Core/Sim/Sim.cs`）

对每个非玩家、非 `Gone` 的角色：先 `UpdateActorCommon`（1.3），然后在 `active`（开打、未死）时，**按下面的 else-if 顺序，第一个返回 true 的接管它，后面的都不跑**：

| 顺序 | 接管函数 | 文件 | 接管谁 |
|---|---|---|---|
| 1 | `JuniorEscorting` → `StepJuniorEscort` | Sim.Town.cs | 沈砚护送凡人出城 |
| 2 | `FuluDrive` | Sim.Fulu.cs | 符箓兵马 |
| 3 | `SiegeDrive` | Sim.Evil5*.cs | 皇城：远处 AI 降频 + 攻守走位 |
| 4 | `HuntBeastPart` | Sim.Hunt.cs | 撼山兕兽身/玄甲（由 `UpdateHunt` 驱动） |
| 5 | `GxDrive` | Sim.Guanxing.cs | 凡人兵（`GxSoldierKind`，各关通用）与观星楼魔道修士跨层 |
| 6 | `RescueStatic` | Sim.Rescue.cs | 锁龙涧阵眼（不走 AI） |
| 7 | 否则：`AiBrain.Think`，再依次跑下面的 Steer，最后 `MoveActor` | | 普通修士 AI |

第 7 步里 `Think` 之后的 **Steer 顺序**（每个 AI 每帧都会挨个调用，各自判断是不是本关；改写走位时排在后面的生效，待核）：

1. `JuniorFollowing` → `JuniorFollow`（Sim.Town.cs，沈砚跟师兄）
2. `FormationSteer`（Sim.Formation.cs，守阵邪修固守血池）
3. `LampGuardSteer`（Sim.Evil.cs）→ 内调 `LampGuardCore`、`TempleHoldSteer`（Sim.EvilTemple.cs）
4. `HuntSteer`（Sim.Hunt.cs，盟友闪前摇 / 插旗 / 打甲）
5. `SiegeSteer`（皇城）
6. `RescueSteer`（Sim.Rescue.cs；破阵后走 `RescueRoutSteer`；登船者走 `ShipBoarderSteer`，在 Sim.RescueShip.cs）
7. `FuluSteer`（Sim.Fulu.cs）→ `FlSiteSteer`（Sim.Fulu.Site.cs）
8. `AiUnstick`（Sim.Unstick.cs，顶墙 1 秒后 A* 绕行）
9. `FightKind=="town_blood_pit"` 时 `AttackNearbyMortal`（Sim.Town.cs）
10. `MoveActor`（Sim.Movement.cs）

死人：只做尸体下落。之后每人都统计 `EAlive`（`Team.Enemy`、未死、非 `Phantom`），并调 `UpdateGuardGeometry`。

### 1.3 每人每帧通用：`UpdateActorCommon`（`Core/Sim/Sim.Movement.cs`）

玩家和 AI 都走。顺序：`WindHurt`（罡风，直接扣血）→ `UpdateBoxes` →（死了就返回）→ 冷却、合剑耗蓝 → `TickBlood`（Sim.Blood.cs）→ **`HookTick`** → 束缚/各冷却 → `QiTick` → 近身斩计时（挥到 40% 调 `MeleeResolve`）→ 举盾耗蓝 → 防御法宝 `DurTick` → 法力回复（乘 `MistLingK`、`XD.LAMP_LING_K`、`TiaoxiLingK`、`WudaoLingK`）→ `TickTiaoxi` → `TickXSkill` → 化雾回血。

`HookTick`（`Core/Sim/Sim.Hooks.cs`）顺序：`MoveLockT` 计时 → `FengyuTick` → `XindengTick` → `NewFabaoTick` → `WuxingTick` → `EvilPalaceTick`（邪道三章夺宝结算）→ `WudaoTick`。

### 1.4 飞剑命中链：`CollideFly`（`Core/Sim/Sim.Weapons.cs`）

每个子步对每把在飞的法宝（`StepFlying` 里先 `Advance` 再 `CollideFly`）：

| 步 | 判断 | 挂在上面的钩子（按顺序） |
|---|---|---|
| 0 | 落地 / **`HitsCollider`** / 出飞行半径 → `EndFly` | 见下表 |
| 1 | `JiangangHit`（护体剑罡，Sim.NewFabao.cs） | |
| 2 | 敌方举着防御：`GuardHit` 命中 → **`HookGuardHit`** 返回 true 就跳过；否则 `ShieldHit` | `E5BatGuardPass`（皇城）→ `BatGuardHit`（血蝠）→ `FengyuGuardHit` → `XindengGuardHit` → `WudaoGuardHit` |
| 3 | 与敌方飞行法宝相撞 → **`HookClash`** 返回 true 就跳过；否则 `ResolveClash` → `PowerClash`（Sim.Clash.cs） | `FengyuClash` |
| 3.5 | 飞剑从正面撞上敌方的盾板 → `FlyPlateHit`（Sim.MortalArms.cs）：按盾的规则扣盾的耐久，漏过去的一点落到持盾者身上，剑像打中人一样收回 | |
| 4 | 打到敌方身体（`w.Hit` 去重、`Invuln` 挡，血蝠 `BatPierce` 例外）→ **`HookBodyHit`** 返回 true 就跳过；否则 `HurtActor` → 控水珠/破雾 `BindActor` → 飞剑 `HitDur` + `EndFly`；剑气/掌风 `WaveSpend` | `E5BatPass`（皇城）→ `WxBodyHit`（五行）→ `FengyuBodyHit` → `XindengBodyHit` → `BatBodyHit` |

`HitsCollider` 沿剑身取 3 个点，每点按顺序：

1. `FormationWeaponHit`（血池大阵，Sim.Formation.cs）
2. `PalaceSealWeaponHit`（洞府禁制，Sim.PalaceSeal.cs）
3. `SiegeWeaponHit`（皇城：护城大阵 / 阵眼 / 器械 / 门扇）
4. `TempleWardWeaponHit`（灵光寺护寺金光，Sim.EvilTemple.cs）
5. 废城平民 `Mortals`（扣血、`KillMortal`）
6. `Env.Colliders` 碰撞柱
7. `StructureAt` 结构盒子 → `FlSiteFriendly`（自家法坛不挡自家剑）→ `DamageStructure(伤害 × StructDmgK × 剑气 2 × StructRealmK × WxStructK)` + `Events.StructureHit`

出手时的钩子在 `Sim.Actions.cs`：`FireSword` 里五行 `WxSkillFire` / `WxOnFire`，没有飞行法宝的武者改打 `FireQuan`（Sim.Wudao.cs）；`FireWave` 里同样接 `WxSkillFire` / `WxOnFire`。飞行中：`Advance`（御剑 `CtlSteer`、穿云丢追踪、破雾掌沿途 `Disperse`）、`Home`（追踪，锁定时 `DetourCached` 绕障；之后 `ShieldDetour` 把敌方凡人的盾当障碍，绕去打侧面 / 背面，Sim.MortalArms.cs）。

### 1.5 伤害入口：`HurtActor`（`Core/Sim/Sim.Combat.cs`）

顺序：`Invuln` / 已死 / 无敌模式 → **`HookIncomingDamage`** → 化雾 ×0.65 → 护体真气先吸收 → 扣气血 → 玩家死：`Mode=Dead` + `Events.PlayerDefeated`；非玩家死：`KillActor`。

`HookIncomingDamage`（`Core/Sim/Sim.Hooks.cs`）顺序。标 ⛔ 的返回 ≤0 时整击作废，直接返回：

| # | 函数 | 文件 | 作用 |
|---|---|---|---|
| 1 ⛔ | `E5SwarmDamage` | Sim.Evil5.Bats.cs | 皇城血蝠群 |
| 2 ⛔ | `DecoyDamage` | Sim.NewFabao.cs | 匿众纱影子一碰就散 |
| 3 ⛔ | `HuntDamage` | Sim.Hunt.cs | 兽身/玄甲自行结算 |
| 4 ⛔ | `RescueDamage` | Sim.Rescue.cs | 阵眼；飞舟灵核转 `ShipCoreDamage`（Sim.RescueShip.cs） |
| 5 | `Evil4Damage` | Sim.Evil4.cs | 偷袭暴露 / 取丹读条被打断 |
| 6 | `MortalShieldDamage` | Sim.MortalArms.cs | 举盾的人正面挡（各关通用，扣盾的耐久；原观星楼的 `GuanxingDamage` 与死代码 `MortalDamage` 并入） |
| 7 | `TempleWardDamage` | Sim.EvilTemple.cs | 金光罩内正道减伤 |
| 8 | `ChandingAbsorb` | Sim.XSkill.cs | 禅定罩先吸收 |
| 9 | `XindengDamage` | Sim.Xindeng.cs | 金刚定减伤 |
| 10 | `FengyuDamage` | Sim.Fengyu.cs | 听雨诀加伤；鸟妖一碰就碎 |
| 11 ⛔ | `FuluDamage` | Sim.Fulu.cs | 护坛兵正面减伤 / 兵马一击散 |
| 12 | `WudaoDamage` | Sim.Wudao.cs | 护体罡气以真气代受 |
| 13 | `ChantuiDamage` | Sim.NewFabao.cs | 蝉蜕衣代受重击 |

轻量版 `HurtActorLight`（同文件）：凡人的刀箭（`MortalStrike`）和血星引（`GxStrike`）打修士走它。钩子、化雾、护体真气都照常，所以禅定罩、护体罡气、蝉蜕衣能挡；但不给受击无敌、不顿帧、不打落防御法宝，击退也轻。

`HurtActor` 里另有**按 Kind 写死的分支**（没进钩子表）：`yanwu`、`lin` 低血喊话，`puppet` 挨打喊话，`zhaoling` 半血进二阶段（改 `Ai.AtkMin/AtkMax/WaveP`）。`KillActor` 里 `yanwu` 死时喊 `win_boss`。

**不经过 `HurtActor`（所以不吃上面的钩子）的扣血：**

| 函数 | 文件 | 说明 |
|---|---|---|
| `WindHurt` | Sim.Movement.cs | 罡风，直接扣气血 |
| `BloodHit` | Sim.Blood.cs | 汲血，设计上不被护体真气和防御挡 |
| `MortalHurt` | Sim.Mortal.cs | 凡人对砍凡人，倒下不走 `KillActor`（凡人打修士已改走 `HurtActorLight`，见上） |
| `CollapseStructure` 压伤 | Sim.Town.cs | 扣 15% 气血上限 |
| `EyeBroken` 反噬 | Sim.Rescue.cs | 碎眼反噬守卫 |
| `WxStatusTick` 灼烧 | Sim.Wuxing.Cast.cs | 先烧真气 |
| 血遁 / 血蝠契 / 燃血 / 骨军收债 | Sim.Actions.cs `BloodEscape`、Sim.NewFabao.cs `StartXuefu`、Sim.Wudao.cs `KeyRanxue`、Sim.Fulu.cs `FuluSettle` | 自付代价 |

近身斩：`MeleeSlash` → `UpdateActorCommon` 计时 → `MeleeResolve`（Sim.Combat.cs）→ `WeaponShapes.On` 时走 `MeleeSweep`（Sim.WeaponShapes.cs，会被凡人盾板挡），否则逐人 `MeleeHitActor` → `HurtActor` → `WudaoMeleeHit`；没砍到人就砍面前器械：`MeleeStructure` → `DamageStructure`。合剑撞人：`MergeContact`（Sim.Movement.cs）。

### 1.6 移动入口：`MoveActor`（`Core/Sim/Sim.Movement.cs`）

玩家、AI、凡人兵（`GxDrive` 零输入调用）都走这一个。

- 速度倍率：遁 ×1.7（每秒 5 法力）、举盾 `FabOf(A).Slow`、硬直 ×.3、`Mslow` ×.85、转真气 `QI_MOVE`、束缚 `Orb.Slow`、蛰伏 `ZhefuSpd`、五行 `WxMoveK`、定身 `RootT` 或调息 `TiaoxiT` 时为 0；梯云纵 `TiyunT` 直接给竖直速度。合剑（`MergeT`）/ 血遁（`BloodDashT`）改走固定方向。
- 地形与碰撞：`Env.Walkable` → `PushOut`（`Env.Colliders` + `PushOutBoxes`，在 Sim.Ground.cs）→ `GroundAt` → `HeadClamp`；云海限高；坠崖回出生点。
- **屏障钩子（末尾按顺序）**：`FormationPush`（血池）→ `PalaceSealPush`（禁制）→ `SiegeDomePush`（皇城）→ `TempleWardPush`（灵光寺）；合剑中再调 `MergeContact` + `MergeStructures`（Sim.Town.cs，撞建筑）。
- 人与人互挡不在这里，在 `UpdateBodies`（Step 第 14 步）。

### 1.7 建筑受伤：`DamageStructure`（`Core/Sim/Sim.Weapons.cs`）

顺序：`FlSiteDamage`（法坛/契坛自己结算，Sim.Fulu.Site.cs）→ `WxWallDamage`（五行土墙，Sim.Wuxing.Cast.cs）→ `E5StructHook`（皇城城墙/承天殿，Sim.Evil5.Walls.cs）→ 通用：联机 `Env.Destructible=false` 或 `Indestructible` 时无效 → 扣血 → 60% 以下半毁（`Hollow` 的开屋顶洞 `TownPlan.OpenRoofHole`），≤0 倒塌：`GxStructureFell`（观星楼人往下掉）→ `CollapseStructure`（Sim.Town.cs）→ `ShipPartFell`（飞舟连带塌）→ `GridUpdate` → `Events.StructureChanged` → `ScareMortals`。

调用方：`HitsCollider`、`MeleeResolve`、`MergeStructures`、各关自己的器械/炮。境界对拆建筑的倍率：`StructRealmK`（Sim.Town.cs）。

### 1.8 视线：`CanSee`（`Core/Sim/Sim.Defense.cs`）

顺序：`Evil4Masked`（邪道四章未暴露前正道看不见，Sim.Evil4.cs）→ `GxWalled`（观星楼不隔楼板瞄人）→ 云雾规则 → `MirrorSees`（明镜台，Sim.Xindeng.cs）。神识：`SenseOK` / `SenseRange`（`MirrorSenseK`）/ `SenseSees`。`AiDefend` 里另有 `BarrierStops`（罩子挡得住的来剑不防，皇城）。

### 1.9 AI 思考：`AiBrain.Think`（`Core/Ai/AiBrain.cs`）

顺序：

1. 战术令计时 `ai.Tactic`（1 冲锋 / 2 撤退 / 3 固守，来源 `Game/NpcCommandBehavior.cs`）
2. `StyleOf`（门派风格，AiBrain.Style.cs）
3. `PickTarget` → `AntiYouming` 可改写目标（AiBrain.AntiYouming.cs）
4. `AiXSkill`（禅定 / 蛰伏，AiBrain.XSkill.cs）
5. **`HookThink`**（Sim.Hooks.cs 末尾），任一返回 true 就直接 `return fr`，下面全部不跑：

| 顺序 | 函数 | 文件 | 返回 true 的情形 |
|---|---|---|---|
| a | `AiFulu` | AiBrain.Fulu.cs | 永远 false（只出符） |
| b | `AiWuxing` | Sim.Wuxing.cs 末尾 | 永远 false（只做五行决定） |
| c | `AiNewFabao` | Sim.NewFabao.cs 末尾 | 影子（`DecoyOf`）由 `DecoyThink` 接管 |
| d | `AiFlee` | AiBrain.Flee.cs | **先调 `AiEvil4` → `Sim.Evil4Think`（邪道四章同伴）**；再调 `Sim.EvilThink`（Sim.Evil.cs：灵光寺 `TempleThink` + `CrowEscort`，洞府 `PalaceThink`，山道逃跑）；最后是山道截杀的逃跑 AI |
| e | `AiXindeng` | Sim.Xindeng.cs 末尾 | 永远 false（`ai.Monk` 的心灯神通） |
| f | `AiFengyu` | Sim.Fengyu.cs 末尾 | 鸟妖（`Phantom`）由 `PhantomThink` 接管 |
| g | `AiWudao` | AiBrain.Wudao.cs | 永远 false |

6. 汲血留蓝、缠斗 `brawl`（含 `Kind=="lin"` / `"yanwu"` 写死的追击）、`StyleWant`
7. 邪修起雾结阵、腾空管理
8. 走位：保持距离 / 多人占方位 / 看不见时搜索；逃出敌雾 `SafeFleeDir`（AiBrain.Avoid.cs）；战术令；`StyleMove`
9. `AiSenseRest`（AiBrain.Rest.cs）→ `AiTiaoxi`（AiBrain.Tiaoxi.cs）→ `AiTether`（AiBrain.Tether.cs，带队修士跟队）
10. `AiTacticalBlink`（AiBrain.Blink.cs）
11. 神识锁定 → `ComputeThreats` + `AiDefend`（`PickDefense` / `DefendBase` / 遁 / 反击）→ 真气转化 → 收盾
12. 掩护玩家（`ai.Cover`）→ 聚云（`ai.MistUse`）→ 破雾掌拆敌雾 → 汲血 → 近身斩 → 御剑 `CtlStart` → 普攻（破雾掌 / 破雾 / 剑气 / 飞剑连发）

### 1.10 开战分派：`StartFight`（`Core/Sim/Sim.Flow.cs`）

顺序：`ResetKits` → `StartTowerFight` → `StartHuntFight` → `StartRescueFight` → `StartGuanxingFight` → `StartEvilFight`（内分 `evil_palace` → `StartEvilPalace`、`evil_hunt` → `StartEvil4`、`Evil5Kind` → `StartEvil5`、`evil_ambush` / `evil_temple`）→ 剩下的 `puppet` / `zhaoling` / `cloudgroup` / `town_blood_pit`。

注意：每个 `Start*Fight` 发现不是自己的 kind 时，会顺手**退出自己的状态**（如 `ExitTower` 换回陆沉、`ExitHunt`），所以加新关时要放进这条链里，不要绕开 `StartFight`。

### 1.11 胜负结算的出口

| 出口 | 在哪 | 谁用 |
|---|---|---|
| `OnFightWon` | Sim.cs（Step 第 17 步） | 所有关的「赢」最终都走这里；各关靠拖住 `EndT` 决定什么时候放行 |
| `Mode = GameMode.Dead` + `Events.PlayerDefeated` | `HurtActor` / `HurtActorLight` / `BloodHit` / `WindHurt` 等 | 主角战死 |
| `OnEvilFailed` | Sim.Evil.cs（`EvilFail`） | 邪道一到四章 |
| `OnHuntFailed` | Sim.Hunt.cs（`HuntFail`） | 正道四章 |
| `OnRescueFailed` | Sim.Rescue.cs（`RescueFail`） | 正道五章 |
| `OnTowerFailed` | Sim.Tower.cs（`TowerFail`） | 试剑塔 |
| `MatchRules.Tick` | Core/Room/RoomConfig.cs | 3v3 房间（不用 `OnFightWon`） |

Game 层在各 `GameApp.*.cs` 里接这些回调（见第三节各关）。

---

## 二、公用系统

### 2.1 人物与属性（境界白板）

| 项 | 位置 |
|---|---|
| 数值表 | `Core/Data/Tuning.cs`：`REALMS`（`RealmDef`：Dk/Pow/Spd/Ling/Hp/Qi/Sense/Fly）、`STAGES`、`GONGFA`、`SLOTS`、`FABAO`、`MISC`、`SKY`；`Tuning.Default()` 里调 `AddExtraGongfa`（心灯庙，Sim.Xindeng.cs）、`AddWudao`（Sim.Wudao.cs）；`ApplyJson` / `Set` / `Get` |
| 白板计算 | `Core/Sim/Sim.Stats.cs`：`CalcStats`（挂了 `XindengStats`、`WudaoStats`、听雨诀 `TingyuHpK`）、`ModsOf`、`ApplyRealm`、`LevelGongfa`、`RealmDmgK`（取双方低境界的 Dk）、`ApplyTuning`、耐久系数 `DmgK/SpdK/CostK` |
| 创建 | `Core/Sim/Sim.cs`：`CreateActor`（按 `SLOTS` 截装备）、`EnsurePools`（→ `XindengPools`）；`Core/Sim/Sim.Flow.cs`：`CreatePlayer`、`SpawnEnemy`、`SpawnUnit`、`ResetActor` |
| 数据模型 | `Core/Sim/Model.cs`、`Model.Ext.cs`（Actor / Loadout / AiState / ActorSpec / WorldEnv）；各系统用 partial 给 Actor/Loadout/AiState 加字段（Sim.Fengyu.cs、Sim.Wudao.cs、Sim.Fulu.cs 等文件开头） |
| 门派配置 | `Core/Data/Sects.cs`：`LoadoutOf`、`GongfaOf`、`Apply`、`Template`（法宝多样化模板）、`PoolOf`、`WithNewFabao`；武道两派在 `Sects.Wudao.cs` |
| 法宝多样化 | `Core/Sim/Sim.Kits.cs`：`KitFor`、`ApplyKit`、`ResetKits` |
| 装备规则 | `Core/Data/Gear.cs`（槽位 / 互斥 / 拥有），`Core/Sim/Sim.Gear.cs`：`ApplyGear`；画面 `Game/Backpack.cs` |
| 剧情难度旋钮 | `Core/Sim/Sim.Flow.cs`：`StoryTune`（正道一到三章、邪道一到三章） |
| 测试 | `CoreTests.cs`（StatsTests）、`LevelWinRateTests.Story_cultivators_use_realm_baseline`（白板一致）、`GearTests`、`FabaoVarietyTests` |
| 常见改法 | 改境界数值 → `Tuning.cs` 的 `REALMS/STAGES`，全游戏同变；改某关难度 → 该关的 `*Tune` 里改境界、人数、技能，**不要**在 `CalcStats` 之外乘系数 |

### 2.2 AI

| 项 | 位置 |
|---|---|
| 主流程 | `Core/Ai/AiBrain.cs`：`Think`、`PickTarget`、`AiDefend`、`PickDefense`、`DefendBase`、`DefReady`；顺序见 1.9 |
| 分文件 | `AiBrain.Style.cs`（门派风格：`StyleOf/StyleWant/StyleMove/MistWorthPalm/PickWard`）、`AiBrain.Blink.cs`（`AiTacticalBlink/AiBlink/Engaged/AtkBlinkMana`）、`AiBrain.Avoid.cs`（`SafeFleeDir/SafeBlinkDir/SafeDodgeDir`，`Sim.FleeReach`）、`AiBrain.Tether.cs`（带队修士跟队）、`AiBrain.Rest.cs`（`AiSenseRest`）、`AiBrain.Tiaoxi.cs`、`AiBrain.XSkill.cs`、`AiBrain.AntiYouming.cs`、`AiBrain.Flee.cs`、`AiBrain.Evil4.cs`、`AiBrain.Fulu.cs`、`AiBrain.Wudao.cs` |
| 关卡里的 AI 改写 | 见 1.2 的 Steer 列表；`ai.Prefer`、`ai.Leader/LeashR`、`ai.OrderMove/OrderT`、`ai.Tactic` |
| 参数 | `AiState`（Model.cs）：`Skill`、`Want`、`AtkMin/AtkMax`、`Aggr`、`WaveP/BeamP/PalmP`、`DefP`、`Sense`、`CanFly`、`MistUse`、`Cover`、`Prefer`；`AiBrain.LowMana` |
| 玩家代打 | `Sim.PlayerProxy`（Sim.Player.cs）；各关 `HuntProxyHero` / `RescueProxyHero` / `TowerProxyHero`；`LevelWinRateTests` 里的 `WinRate.Proxy` |
| 玩家对友军下令 | `Game/NpcCommandBehavior.cs` |
| 测试 | `CoreTests.cs`（AiTests）、`AiBlinkTests`、`AiBlinkUsageTests`、`AiStyleTests`、`AntiYoumingTests`、`FleeAvoidTests`、`SenseRestTests`、`SenseTests`、`TiaoxiTests` |
| 常见改法 | 新门派技能的 AI → 写一个 `AiXxx` 挂进 `HookThink`（返回 false 只做决定，返回 true 完全接管）；关卡走位 → 写 `XxxSteer` 挂进 `UpdateEnemies` |

### 2.3 飞剑与法宝（含防御、聚云、神识）

| 项 | 位置 |
|---|---|
| 出手 | `Core/Sim/Sim.Actions.cs`：`FireSword`、`FireWave`、`RaiseGuard/LowerGuard`、`Blink`、`StartSwordMerge/MergeVolley/EndSwordMerge`、`BloodEscape`、`CloudCast/BreakCloud` |
| 飞行与命中 | `Core/Sim/Sim.Weapons.cs`：`UpdateWeapons`、`StepFlying`、`Advance`、`Home`、`Detour/DetourCached`、`CollideFly`、`HitsCollider`、`GuardHit`、`ShieldHit`、`ParryOK`、`PerfectRider`（精防附加：青云弹刀 / 雾都迟滞）、`Reflect`、`KnockDown`、`EndFly`、`BindActor`、`WaveSpend` |
| 相撞 | `Core/Sim/Sim.Clash.cs`：`PowerClash`、`ClashPower` |
| 防御与耐久 | `Core/Sim/Sim.Defense.cs`：`HitDur`、`DefHit`、`BreakThrough`（破防余伤）、`WinOf/WinOfK`、`DurTick` |
| 聚云 / 视线 / 神识 / 威胁 | `Core/Sim/Sim.Defense.cs`：`CastMist`（按 `XSkill` 分流到调息/禅定/蛰伏）、`UpdateMists`、`CanSee`、`SenseOK`、`SenseRange`、`Disperse`、`ComputeThreats` |
| 御剑 | `Core/Sim/Sim.Ctl.cs`：`CtlStart`、`CtlStop`、`CtlSteer`、`CtlTick`、`CtlWheel`、`CtlMouse` |
| 汲血 | `Core/Sim/Sim.Blood.cs`：`StartBlood`、`TickBlood`、`BloodHit` |
| 新法宝 | `Core/Sim/Sim.NewFabao.cs`：血蝠 `StartXuefu`、判书 `StartPanshu`、梯云纵 `StartTiyun`、护体剑罡 `SetJiangang/JiangangHit`、蝉蜕衣 `ChantuiDamage`、匿众纱 `StartNizhong/DecoyDamage`；AI `AiNewFabao` |
| 门派神通 | 风雨楼 `Sim.Fengyu.cs`（飘摇、幽冥刺、听雨、羽灯）+ `Data/Tuning.Fengyu.cs`；心灯庙 `Sim.Xindeng.cs`（`XindengDef`/`XD`，镇心印、狮子吼、金刚定、拈花指）；X 键 `Sim.XSkill.cs`（禅定、蛰伏）、`Sim.Tiaoxi.cs`（调息） |
| 数值 | `Tuning.FABAO`（`Sword/Guard/Jade/QiShield/Blink/Wave/Orb/Pofog/Palm/Pestle`）、`MISC`（`MELEE_*`、`DUR_*`、`RIDER_*`、`AI_*`）、`Ctrl`、`CloudRide`、`MistF` |
| 画面 | `Game/Views.cs`（`WeaponView`、`MistView`）、`FabaoModels.cs`、`FabaoBank.cs`、`ActorView.Guard.cs`、`SwordSwing.cs`、`FengyuFx.cs`、`XindengFx.cs`、`NewFabaoFx.cs`、`ChandingFx.cs`、`FabaoLampFx.cs`、`FlareFx.cs` |
| 测试 | `CoreTests.cs`（DamageTests / DefenseTests）、`SwordPathTests`（含 CtlLockTests）、`BreakThroughTests`、`WaveSpendTests`、`WaveTests`（含 BloodTests / BloodEscapeTests / FogManaTests）、`HitstopTests`、`QingyunAdvTests`、`WuduAdvTests`、`YoumingAdvTests`、`NewFabaoTests`、`XSkillTests`、`XindengLampTests`、`XindengMoveTests` |
| 文档 | [DESIGN_新法宝方案.md](DESIGN_新法宝方案.md)、[SETTINGS_门派心法与神通.md](SETTINGS_门派心法与神通.md)、[SETTINGS_邪道线·风雨楼·心灯庙.md](<SETTINGS_邪道线·风雨楼·心灯庙.md>)、[DESIGN_进阶心法.md](DESIGN_进阶心法.md) |
| 常见改法 | 新防御类效果 → `HookGuardHit`；新命中效果 → `HookBodyHit`；新减伤 → `HookIncomingDamage`（注意插入位置，见第五节问题 2） |

### 2.4 五行法术

| 项 | 位置 |
|---|---|
| 数据 | `Core/Data/Wuxing.cs`：`Wx`、`WxForm`、`WxAffinity`、`Wuxing`、`WuxingTune`（`T.WX`） |
| 摄取 / 体内五行 | `Core/Sim/Sim.Wuxing.cs`：`WxCanUse`（木傀儡不能用）、`WxSources`、`WxStartDraw/WxFinishDraw`、`WxCycleInner/WxSetInner`、`WuxingTick`（挂在 `HookTick`）、按键 `KeyWxCycle/KeyWxDraw/KeyWxCast/KeyWxImbue`、AI `AiWuxing` |
| 放 / 附 / 命中 | `Core/Sim/Sim.Wuxing.Cast.cs`：`WxCast`、`WxImbue`、`WxOnFire`、`WxSkillFire`、`WxBodyHit`（挂在 `HookBodyHit`）、`WxOnHit`、`WxIgnite`、`WxStatusTick`、`WxGlobal`、土墙 `WxRaiseWall/WxWallDamage`、`WxStructK`、`WxMoveK`、AI `WxAiStep` |
| 挂点 | `HookTick`、`HookBodyHit`、`FireSword/FireWave`、`MoveActor`（`WxMoveK`）、`HitsCollider`（`WxStructK`）、`DamageStructure`（`WxWallDamage`） |
| 事件 | `Core/Sim/Events.Wuxing.cs`（Game 层**没有**覆写，画面由 `Game/WuxingFx.cs` 直接读 Sim 状态）；HUD `Game/Hud.Wuxing.cs` |
| 测试 / 文档 | `WuxingTests`；[DESIGN_五行法术.md](<DESIGN_五行法术.md>) |

### 2.5 武道（玄岳 / 修罗场）

| 项 | 位置 |
|---|---|
| 规则与数值 | `Core/Sim/Sim.Wudao.cs`：`WudaoTune`、`AddWudao`、`FireQuan`、`SetGang/KeyGang`、`KeyDianxue`、`KeyChuangong`、`KeyRanxue`、`KeyCuigong`、`WudaoStats`、`WudaoLingK`、`WudaoWinK`、`WudaoJieli` |
| 挂点 | `HookTick`（`WudaoTick`）、`HookIncomingDamage`（`WudaoDamage`）、`HookGuardHit`（`WudaoGuardHit`）、`MeleeHitActor`（`WudaoMeleeHit`）、`CalcStats`（`WudaoStats`）、法力回复（`WudaoLingK`）、`FireSword` 无飞剑时 `FireQuan`、`ResetActor`（`ResetWudao`） |
| 门派 / AI | `Core/Data/Sects.Wudao.cs`；`Core/Ai/AiBrain.Wudao.cs` |
| 画面 | `Game/Control.cs`（按键）、`Game/Views.cs`（待核具体画法） |
| 测试 / 文档 | `WudaoTests`；[DESIGN_武道.md](<DESIGN_武道.md>)、[SETTINGS_门派谱.md](<SETTINGS_门派谱.md>) 第六节 |

### 2.6 符箓（龙虎坛 / 冥约会，含固定坛）

| 项 | 位置 |
|---|---|
| 规则 | `Core/Sim/Sim.Fulu.cs`：`FuluTune`、`StartSummon`、`PlantAltar`、`StartPact/OpenPact`、`FuluSettle`、`SpawnTroop`、`FlTroopStep`、`CastWulei`、`CastGouhun`、`UpdateFulu`、`FlCasterTick` |
| 三坛兵马 | 中坛：护坛兵 / 雷兵 / 神将（枚举内部名仍是 `FlTroop.Shield/Thunder/General`，外观 `fl_shield/fl_thunder/fl_general`）；下坛：骨卒 / 影卒（`Bone/Shade`）；上坛：天将（不是 `FlTroop`，是真修士） |
| 神将五行 | `FuluTune.SectWx` / `WxOf`（门派→五行表）、`TroopSpec.WxOk/LingK`；`SpawnTroop` 给 `FlWx` 和法力；`FlTroopStep` → `FlTroopWx`（借 `WxCast` 放一招）；`WxCanUse` 对兵马只放行 `FlTroopWxOk` 的（Sim.Wuxing.cs） |
| 上坛天将 | `FuluTune.Heaven*`（数量 / 留多久 / 冷却 / 技巧 / 法宝 `HeavenLoadout`）；`PlantAltar` 里 `ShangtanReady(site)` 为真才 `SpawnHeaven`（修士白板 + 修士 AI + `FlHeavenTether` 拴坛）；`FlCasterTick` 管到时回天；`FlDisperse` 跟兵马一起散；Actor 字段 `FlHeavenOf/FlLifeT` |
| 固定坛 | `Core/Sim/Sim.Fulu.Site.cs`：`FlSite`（`Shangtan` 能请上坛、`ShangReadyT` 冷却）、`PlaceFuluAltar(..., string name = null, bool shangtan = false)`（关卡摆坛入口；调用方在皇城 `Sim.Evil5.Tactics.cs`）、`FuluSiteFor`、`FlSiteDamage`、`FlSiteFriendly`、`FlSitesTick`、`FlSiteSteer` |
| 挂点 | Step（`UpdateFulu`）、`UpdateEnemies`（`FuluDrive` 接管兵马、`FuluSteer`）、`HookIncomingDamage`（`FuluDamage`）、`HookThink`（`AiFulu`）、`HitsCollider`（`FlSiteFriendly`）、`DamageStructure`（`FlSiteDamage`）、`WxCanUse`（`FlTroopWxOk`） |
| 数值 | `FuluTune`（Sim.Fulu.cs 开头）、`Core/Data/Tuning.Fulu.cs`（心法盟威箓 / 冥契） |
| 在哪关出场 | 观星楼 `GxCadre`（禁军龙虎坛什长、黑甲军冥约会什长）；皇城（另一子代理负责） |
| 画面 | `Game/GameEvents.Fulu.cs`、`FuluFx.cs`（天将光环 `OnHeaven/HeavenUpdate`）、`Hud.Fulu.cs`；外观 `Views.cs` / `CharModels.cs` 的 `fl_heaven`；按键 `Control.cs` |
| 测试 / 文档 | `FuluTests`、`FuluSiteTests`、`FuluTierTests`（三坛名字、神将五行、天将白板、只有标了的坛出天将）；[SETTINGS_符箓门派.md](<SETTINGS_符箓门派.md>) |

### 2.7 凡人兵（`Sim.Mortal.cs`）

| 项 | 位置 |
|---|---|
| 通用逻辑 | `Core/Sim/Sim.Mortal.cs`：`MortalTune`、`MortalArmy`（关卡填的地形委托：`Apart/Route/Blocked/Danger/Rear/Anchor/Keep/Mounted/Arc/Morale/OnHit`）、`MortalSpawn`、`MortalOrganize`、`MortalStep` → `MortalLeadTick` + `MortalTick` + `MortalShots`、`MortalStrike`（打修士走 `HurtActorLight`）、`MortalShieldBlock`、`MortalHurt`、`MortalCadreAi` |
| 兵器（独立物件） | `Core/Sim/Sim.MortalArms.cs`：兵器表 `MortalArms`（盾 / 腰刀 / 短刀 / 长枪 / 骑枪 / 弓，同一种各关一份）、`ArmDef`、`MortalArm`（种类 + 耐久 + 持有者）、人身上三个槽 `Actor.MainArm/OffArm/SideArm`、`ArmEquip`（按兵种发）、`ArmWear/ArmBreak`（用坏了换手）、`ArmDropAll`（倒下掉在原地）、`ArmPickUp/ArmNear`（以后武道修士捡兵器的入口，这次没有玩法调用）、盾挡钩子 `MortalShieldDamage`、飞剑撞盾 `FlyPlateHit`、飞剑绕盾 `ShieldDetour/ShieldWay`；事件 `SimEvents.ArmBroken` |
| 兵种数值 | 伤害、盾、耐久都在兵器表 `MortalArms`；`GxTune` 里旧的 `ArrowDmg/SwordDmg/ShieldDmg/SpearDmg/CavDmg/ShieldGuard/ShieldBlockK/ShieldCone/ShieldBreakDmg` 现在转到这张表上。气血、射程、冷却仍在 `GxTune`（Sim.Guanxing.cs 开头）；`MortalHpK(role)` 走 `StoryScaleHp`（凡人不是修士，允许） |
| 武器的体 | `Core/Sim/Sim.WeaponShapes.cs`：`MortalWeaponStrike`（形状随手里的兵器：长枪 / 刀 / 拳脚）、`MortalShotHit`、`MeleeSweep`、`ShieldPlateOf`（手上有没碎的盾才有盾板）；体表 `Core/Data/WeaponShapes.cs`（新增 `Fist`） |
| 谁驱动 | 观星楼 `UpdateGuanxing`、飞舟 `UpdateRescueShip`、皇城；每帧零输入 `MoveActor` 由 `GxDrive` 做 |
| 修士选目标 | `AiBrain.PickTarget` 里 `MortalTune.CultFirstR`（修士先打修士） |
| 画面 | `Game/MortalCrowd.cs`（实例化画法；`Look` = 盾的裂纹 / 刃的缺口 / 空手 / 换刀，`noBow` = 弓断了）、`GuanxingCrowd.cs`（按身上的兵器挑网格，尸体留着倒下时的样子）、`CityCrowd.cs`（皇城）；碎片 `MortalArmFx.cs` ← `GameEvents.MortalArms.cs` |
| 测试 | `GuanxingTests`、`BodyCollisionTests`、`RescueShipTests`、`MortalArmsTests` |
| 文档 | [DESIGN_凡人兵器.md](<DESIGN_凡人兵器.md>) |
| 常见改法 | 改兵器数值 → `MortalArms`；改兵种气血 / 射程 → `GxTune`；改某关兵的行为 → 该关给 `MortalArmy` 的委托和岗位，不要改 `MortalTick` |

### 2.8 建筑与场景

| 项 | 位置 |
|---|---|
| 结构数据 | `Core/World/Structures.cs`（`Structure`、`BoxCol`、`StructState`、废城平民 `Mortal`） |
| 各关布局 | `Core/World/`：`TownPlan.cs`（废城）、`TemplePlan.cs`、`PalacePlan.cs`、`MountainPath.cs`、`BeastValley.cs`（`ValleyEnv`）、`SuolongGorge.cs`（`GorgeEnv`）、`RescueShipPlan.cs`、`GuanxingPlan.cs`（`GuanxingEnv`）、`CityPlan.cs`（皇城 `CityEnv`）、`BuildingShell.cs`、`BuildExport.cs` |
| 空间网格 / 地面 | `Core/Sim/Sim.Ground.cs`：`BoxGrid`、`GroundAt`、`FloorAt`、`CeilingAt`、`PushOutBoxes`、`CameraPushOut`、`StructureAt`、`GridUpdate`、`HeadClamp` |
| 受伤与倒塌 | `DamageStructure`（见 1.7）、`CollapseStructure`、`MergeStructures`、`StructRealmK`、`StructDmgK`（Sim.Town.cs） |
| Env 工厂 | `Game/GameApp.cs`：`MakeEnv`、`BuildScene`；**山道 / 灵光寺 / 洞府的 Env 在 Game 层** `Game/EvilEnv.cs`（`MountainEnv/TempleEnv/PalaceEnv`），测试里另有一份同源的 `LevelWinRateTests.MakeEnv`，改一边要同步另一边 |
| 画面 | `Game/Town.cs`（`TownBuilder`，`RefreshStructure` 接 `StructureChanged`）、`TownKit*.cs`、`BuildKit.cs`、`ArtTown.cs`、`ArenaEnv.cs`、`Scenery.cs`、`LevelDress.cs`、`EnvPolish.cs`、各关 `*Scene.cs`、`Hud.Structures.cs` |
| 测试 / 文档 | `BuildExportTests`、`MeleeStructureTests`、`TownPlanTests`、`TemplePathTests`；[BUILD_KIT.md](<BUILD_KIT.md>) |
### 2.9 寻路与防卡

| 项 | 位置 |
|---|---|
| 顶墙脱困 | `Core/Sim/Sim.Unstick.cs`：`AiUnstick`（挂在 `UpdateEnemies` 的 Steer 之后、`MoveActor` 之前）、`PlanPath`（1 米格 A*）、`NavLine` |
| 逃跑 / 闪避避障 | `Core/Ai/AiBrain.Avoid.cs`：`SafeFleeDir`、`SafeBlinkDir`、`SafeDodgeDir`；`Sim.FleeReach` |
| 飞剑绕障 | `Sim.Weapons.cs`：`Detour`、`DetourCached`、`ObsHit` |
| 人身互挡 | `Core/Sim/Sim.Bodies.cs`：`UpdateBodies`、`BodySettle`、`BodiesNear`、`MortalSidestep`；数值 `Core/Data/Tuning.Bodies.cs`（`BodyDef`） |
| 关卡专用 | 观星楼 `GxRoute/GxSquadNav/GxFlyRoute/GxKeepIn/GxClimb`；飞舟 `ShipRoute/ShipKeep`；凡人军队 `MortalArmy.Route/Keep/Apart` |
| 测试 / 文档 | `FleeAvoidTests`、`TemplePathTests`、`SwordPathTests`、`BodyCollisionTests`；[DESIGN_碰撞体积.md](<DESIGN_碰撞体积.md>) |

### 2.10 事件（`Events*.cs`）到画面层

Core 只调 `SimEvents` 的虚函数，Game 层 `GameEvents`（partial）覆写。

| Core 文件 | 事件 | Game 覆写 |
|---|---|---|
| `Core/Sim/Events.cs` | `FloatText/Sfx/Burst/Hitstop/Shake/Bark/Banner/Hint/QiShell/ActorKilled/PlayerDefeated/StructureChanged/StructureHit/Flare`；血池 `FormationHit/FormationBroken/FormationWarn/YuanyingArrive/EvilBreakthrough`；禁制 `SealHit/SealBroken` | `Game/GameEvents.cs`（全部覆写；`Burst` 不在本表核对范围，待核） |
| `Events.Fengyu.cs` | `PiaoyaoStart/Youming*/FabaoShatter/PhantomSpawn/PhantomFade` | `GameEvents.Fengyu.cs` |
| `Events.Xindeng.cs` | `XdSealCast/XdSealFire/XdSealEnd/XdRoar/XdVajra/XdLampReflect/XdBurn/XdLampOut` | `GameEvents.Xindeng.cs` |
| `Events.Fulu.cs` | `FuluCast/FuluAltar/FuluSite/FuluWarn/FuluStrike/FuluHeaven` | `GameEvents.Fulu.cs` |
| `Events.Wuxing.cs` | `WxDrawStart/WxCast/WxHit/WxIgnite/WxWallRaised…` | **没有覆写**（`WuxingFx.cs` 直接读 Sim） |
| `Events.Bodies.cs` | `WeaponBlocked/WeaponSlipped` | **没有覆写** |
| `Sim.MortalArms.cs`（`SimEvents` partial） | `ArmBroken`（盾碎 / 刀断 / 枪折 / 弓断） | `GameEvents.MortalArms.cs` → `MortalArmFx` |

测试用 `RecordingEvents`（Events.cs 末尾，`HasText/HasSfx`）。Game 侧还有 `Ev.OnStructureChanged`、`Ev.OnKilled`、`Ev.OnPlayerDefeated` 回调（`GameApp.NewSim` 里接）。皇城另有画面直接读 Sim（`Evil5View/Evil5Sky/Evil5Ship/CityCrowd/CityRiders`）。

### 2.11 HUD

| 项 | 位置 |
|---|---|
| 主体 | `Game/Hud.cs`：`Hud.Draw`、`Hud.Tick`（IMGUI） |
| 分块 | `Hud.Fengyu.cs`、`Hud.Xindeng.cs`、`Hud.Wuxing.cs`、`Hud.Fulu.cs`、`Hud.NewFabao.cs`、`Hud.Formation.cs`（血池）、`Hud.Temple.cs`（灵光寺）、`Hud.Evil.cs`（邪道线目标栏）、`Hud.Structures.cs`（建筑耐久）、`Hud.Polish.cs`（章节标题卡） |
| 各关目标栏 | `GameApp.DrawGui`（Game/GameApp.cs）按顺序调：`DrawEvilHud` → `DrawHuntHud` → `DrawRescueHud` → `DrawGuanxingHud` → `DrawTowerHud` → `DrawEvil4Hud` → `DrawEvil5Hud` → `DrawBag`；这些函数在各 `GameApp.*.cs` |
| 神识显示 | `Game/SenseView.cs` |
| 常见改法 | 新关目标栏 → 写 `DrawXxxHud` 并加进 `GameApp.DrawGui`；`Hud.cs` 里 `hintY` 对邪道线面板高度有写死的行数（`Hud.cs` 与 `Hud.Evil.cs` 要一起改） |

### 2.12 存档与流程

| 项 | 位置 |
|---|---|
| 开战 / 切磋 / 复位 | `Core/Sim/Sim.Flow.cs`：`StartFight`（分派见 1.10）、`StartSpar/EndSpar`、`ResetActor`、`LoadScene`、`DefaultEnv`、`Bark/BarkKey/RunScript/SpeakerPresent`、`CloudRoster`、`TownBloodRoster`、`StoryTune` |
| 剧情脚本 | `Core/Story/StoryRunner.cs`（`Chapter1`、`NextStep`、`DialogueFinished`，`OnEnd/OnEnd2/OnEnd3`） |
| 存档 | `Core/Story/Journey.cs`（`JourneyState`：`Save/ReadSave/Continue/NewGame/PickTalk/Flag`）；`Core/Story/TowerProgress.cs`；邪道解锁键 `Sim.EvilUnlockKey`、`EvilUnlock4Key` |
| Game 流程 | `Game/GameApp.cs`（`NewSim`、`FixedUpdate` 60Hz 调 `Sim.Step`、`StartArena`、`Retry`、`ToTitle`）；`Game/GameApp.Journey.cs`（标题、`StartChapter1Entry/2/3`、地图 `GoMap/DrawMap`、地点 `EnterSite/TownUpdate/OnInteract`、`SaveJourney/ContinueJourney`、修炼菜单）；各章入口在 `GameApp.Hunt/Rescue/Guanxing/Evil/Evil4/Evil5/Tower.cs` |
| 台词数据 | `_Qingyun/Data/*.json`（`story1/2/3_lines.json`、`npcs.json`，邪道四章 `evil4_lines.json`），解析 `Core/Data/StoryData.cs` |
| 测试 | `CoreTests.cs`（JourneyTests / FlowTests / DataTests）、`LevelAccessTests`（全新存档能进每关）、`BarkSpeakerTests` |
| 文档 | [DESIGN_journey.md](<DESIGN_journey.md>)、[DESIGN_主线·自由与抉择.md](<DESIGN_主线·自由与抉择.md>)、[SETTINGS_主线与世界扩展.md](<SETTINGS_主线与世界扩展.md>) |

### 2.13 输入与键位（补充）

`Core/Sim/Sim.Player.cs`（`Key*` / `Lmb*` / `GuardDown` 等全部按键入口、`UpdatePlayer`、`TownMove`）；`Game/Control.cs`（`PlayerControl`、`CameraRig`）；`Core/Data/KeyBindTable.cs` + `Game/KeyBinds.cs`（PlayerPrefs `qy.keys.v1`）；联机动作编码 `Game/NetBridge.cs`。测试 `GearTests`。文档 [DESIGN_背包与按键.md](<DESIGN_背包与按键.md>)。

---

## 三、各关

FightKind 以 `StartFight` 分派链（1.10）为准。平衡测试的统一入口是 `Tests/LevelWinRateTests.cs`（正道一到三章、邪道一到三章，`QY_WINRATE=1` 才真跑，平时只跑冒烟 `Proxy_runs_every_story_level`）。

### 3.1 正道第一章 · 木傀儡 / 赵凌

| 项 | 内容 |
|---|---|
| FightKind | `puppet`、`zhaoling`（场景 `plaza`；演武场用 `Sandbox`） |
| Core | `Sim.Flow.cs`：`StartFight` 末段、`SpawnEnemy`（木傀儡只有一把飞剑）、`StoryTune.Puppet*/Zhaoling*`；`Sim.Combat.cs` `HurtActor` 里 `puppet` 喊话、`zhaoling` 二阶段 |
| Game | `GameApp.cs`（`StartArena`）、`GameApp.Journey.cs`（`StartChapter1Entry`）、`ArenaEnv.cs`、`ShanmenDay.cs`、`ShanmenModel.cs` |
| 公用钩子 | 只用通用流程；`HurtActor` 的写死分支 |
| 数值表 | `StoryTune.PuppetSkill/PuppetStage/ZhaolingSkill/ZhaolingStage` |
| 胜负 | 全灭 → `OnFightWon`；主角死 |
| 站桩测试 | `CoreTests.cs` `AiTests.Idle_hero_loses_to_the_puppet`（只有木傀儡）；**赵凌没有** |
| 平衡测试 | `LevelWinRateTests`（`puppet`、`zhaoling`） |
| 文档 | [SETTINGS_世界观与设定.md](<SETTINGS_世界观与设定.md>) 第 2 节；[BALANCE_REPORT.md](<BALANCE_REPORT.md>) 第 7 节 |

### 3.2 正道第二章 · 云海群战

| 项 | 内容 |
|---|---|
| FightKind | `cloudgroup`（场景 `cloud`，`AirOnly`） |
| Core | `Sim.Flow.cs`：`CloudRoster`、`Ch2Player`、`StoryTune.Cloud*`；`AiBrain.Think` 里 `Kind=="lin"/"yanwu"` 写死的缠斗与追击；`HurtActor` / `KillActor` 里 `yanwu`、`lin` 喊话 |
| Game | `GameApp.Journey.cs`（`StartChapter2Entry`、`StartCh2`）、`Scenery.cs`（`BuildBattle("cloud")`）、`ArenaEnv.cs` |
| 公用钩子 | 通用流程；`MoveActor` 的云海限高、低空喊话 |
| 数值表 | `StoryTune.CloudLinSkill/…/CloudGuishou/CloudMinionOrbs/CloudXueyingPofog/CloudGuishouPalm` |
| 胜负 | 全灭 → `OnFightWon`；主角死 |
| 站桩测试 | **没有** |
| 平衡测试 | `LevelWinRateTests`（`cloudgroup`） |
| 文档 | [SETTINGS_世界观与设定.md](<SETTINGS_世界观与设定.md>) 第 2、7 节 |

### 3.3 正道第三章 · 废城血池（城镇战）

| 项 | 内容 |
|---|---|
| FightKind | `town_blood_pit`（场景 `mortal_town`，`Env.Destructible`） |
| Core | `Sim.Flow.cs`：`TownBloodRoster`、`StoryTune.Town*`；`Sim.Town.cs`：`SetupTownFight`、`UpdateTownPeople`、`StartJuniorEscort/StepJuniorEscort/JuniorFollow`、`RevealJunior`、`StartFlee/StepFlee`、`KillMortal`、`AttackNearbyMortal`、`BloodMortal`、`CollapseStructure`；`Sim.Formation.cs`：`BloodFormation`、`SetupFormation`、`UpdateFormation`、`EvilBreakthrough`、`SpawnYuanying`、`FormationSteer`、`FormationPush`、`FormationWeaponHit`、`DamageFormation`、`BreakFormation`；`Core/World/TownPlan.cs` |
| Game | `Town.cs`（`BuildMortalTown`）、`TownKit*.cs`、`ArenaEnv.cs`（`mortal_town`）、`FormationFx.cs`、`Hud.Formation.cs`、`Hud.cs`（凡人计数）、`GameApp.Journey.cs`（`StartChapter3Entry`） |
| 公用钩子 | Step（`UpdateTownPeople`、`UpdateFormation`）；`UpdateEnemies`（`JuniorEscorting` 接管、`JuniorFollow`、`FormationSteer`、`AttackNearbyMortal`）；`MoveActor`（`FormationPush`、`MergeStructures`）；`HitsCollider`（`FormationWeaponHit`、平民）；`DamageStructure`（`CollapseStructure`）；`EdgeThought`（Sim.Player.cs） |
| 数值表 | `StoryTune.TownRaiderSkill/TownHealK/TownRaiderBeamP/TownRaiderStageMax/TownRaiderGongfa`；`Sim.FormationR` 等常量在 Sim.Formation.cs |
| 胜负 | 全灭 → `OnFightWon`；主角死；两分钟不破阵邪修突破结丹、约六分钟邪道元婴驾临（加压，不是直接判负，待核） |
| 站桩测试 | **没有** |
| 平衡测试 | `LevelWinRateTests`（`town_blood_pit`，只能串行）；`BloodFormationTests`、`TownPlanTests` |
| 文档 | [SETTINGS_世界观与设定.md](<SETTINGS_世界观与设定.md>) 第 2 节；[BALANCE_REPORT.md](<BALANCE_REPORT.md>) 第 7 节 |

### 3.4 正道第四章 · 围猎撼山兕

| 项 | 内容 |
|---|---|
| FightKind | `hunt_beast`（`Sim.HuntKind`，场景 `beast_valley`） |
| Core | `Sim.Hunt.cs`：`StartHuntFight`、`SetupHuntBeast`、`SpawnHuntParty`、`UpdateHunt`、`HuntBrain`、`BeastChoose`、各招（`BeastRelease/ChargeTick/LeapTick/BreathTick/HuntRocks`）、`HuntFlagsTick`、`HuntDamage`、`HuntBeastPart`、`HuntSteer`（`HuntDodge/HuntPlantSteer/HuntEngage`）、`HuntEscape/HuntFail`、`HuntProxyHero`、`ExitHunt`；`Core/World/BeastValley.cs` |
| Game | `GameApp.Hunt.cs`（`StartChapter4Entry/StartChapter4/DrawHuntHud`）、`HuntScene.cs`、`HuntView.cs` |
| 公用钩子 | Step（`UpdateHunt`）；`UpdateEnemies`（`HuntBeastPart` 接管、`HuntSteer`）；`HookIncomingDamage`（`HuntDamage` ⛔）；`RealmDmgK` 对兽身返回 1；`StartFight`（`StartHuntFight`） |
| 数值表 | `Core/Sim/Hunt.Tune.cs`（`HB`） |
| 胜负 | 兽身倒下 → `OnFightWon`；兽逃进兽穴 → `OnHuntFailed`；主角死 |
| 站桩测试 | **没有**（`HuntTests.Enraged_beast_reaching_the_lair_fails_the_chapter` 只测失败条件本身） |
| 平衡测试 | `HuntBalanceTests.Proxy_hero_win_rate_is_about_even`；规则 `HuntTests` |
| 文档 | [SETTINGS_正道第四章·围猎妖兽.md](<SETTINGS_正道第四章·围猎妖兽.md>) |

### 3.5 正道第五章 · 驰援 · 锁龙涧

| 项 | 内容 |
|---|---|
| FightKind | `rescue_gorge`（`Sim.RescueKind`，场景 `suolong_gorge`） |
| Core | `Sim.Rescue.cs`：`StartRescueFight`、航行段 `RescueBoard/RescueAmbush/RescueVoyageTick`、`SetupRescueEyes`、`SpawnRescueParty`、`UpdateRescue`、`RescuePulse`、`RescueSpawnTick`、`DispatchRescueHunters`、`RescueRebalance`、`EyeBroken`、`RescueCollapse`、`RescueRoutOrders/RescueRoutSteer`、`RescueDamage`、`RescueStatic`、`RescueSteer`、`RescueWin/RescueFail`、`RescueProxyHero`；飞舟 `Sim.RescueShip.cs`：`SetupRescueShip`、`UpdateRescueShip`、`ShipCrewTick`、`DispatchBoarders`、`ShipBoarderSteer`、`ShipCoreDamage`、`ShipPartFell`；`Core/World/SuolongGorge.cs`、`RescueShipPlan.cs` |
| Game | `GameApp.Rescue.cs`、`RescueScene.cs`、`RescueView.cs`、`RescueShipView.cs`、`RescueShipModel.cs` |
| 公用钩子 | Step（`UpdateRescue`）；`UpdateEnemies`（`RescueStatic` 接管阵眼、`RescueSteer`）；`HookIncomingDamage`（`RescueDamage` ⛔ → `ShipCoreDamage`）；`DamageStructure`（`ShipPartFell`）；凡人兵 `MortalStep`；`ResetKits` |
| 数值表 | `Core/Sim/Rescue.Tune.cs`（`RT`） |
| 胜负 | 破阵后血羽会全灭 → `RescueWin` → `OnFightWon`；超时 → `RescueFail` → `OnRescueFailed`；主角死 |
| 站桩测试 | `RescueBalanceTests.Idle_hero_loses_every_seed` |
| 平衡测试 | `RescueBalanceTests.Proxy_hero_win_rate_is_about_even`；规则 `RescueTests`、`RescueShipTests` |
| 文档 | [SETTINGS_正道第五章·驰援.md](<SETTINGS_正道第五章·驰援.md>) |

### 3.6 正道第六章 · 酣战 · 观星楼

| 项 | 内容 |
|---|---|
| FightKind | `guanxing`（`Sim.GxKind`，场景 `GuanxingPlan.Scene`） |
| Core | `Sim.Guanxing.cs`：`GxTune`、`GuanxingState`、`StartGuanxingFight`、`GxSetupHero`、`GxSpawnSoldier/GxCadre/GxSpawnLeader/GxSpawnSquad`、`UpdateGuanxing`、`GxRaiseAlarm`、`GxTasks/GxTask/GxAllyTask/GxFoeTask`、`GxArmyHooks`（给 `MortalArmy` 填委托）、`GxDrive`、`GxStrike`（经 `HurtActorLight`）、`GxWalled`、`GxStructureFell`、`GxStar`、`GxIndoorRule`、`ExitGuanxing`；`Sim.Mortal.cs`；`Core/World/GuanxingPlan.cs` |
| Core · 随军高功 | `Sim.Guanxing.Escort.cs`：`GxEscTune`（坛位、香火、拴绳、骑兵岗位、魔道出击条件）、`GxEscortState`、`GxEscortStart`（`PlaceFuluAltar` 摆一楼固定坛 + 生成龙虎坛高功 / 玄岳护法）、`GxEscortOwns/GxEscortNav`（两人跨层走位，`GxDrive` 里先问它）、`GxEscortTick`（`Leader/LeashR` 与拴绳、开坛喊话）、`GxCavTask/GxCavPost`（骑兵楼门破后进一层围着高功）、`GxChanneling`、`GxSummitRatio`、`GxRaidTick/GxRaidStart/GxRaidEnd`（魔道守顶、守不住派两人下楼扑高功） |
| Core · 远天斗法 | `Sim.Guanxing.Sky.cs`：`GxSkyTune`、`GxSkyState`、`GxSkyStart/GxSkyTick`（霍蚀转仪推 `Edge`，法坛镇着减半，霍蚀死后回落）、`GxSkyPos`（五位元婴位置，掠空连续不瞬移）、`GxSkyFly/GxSkyBoom`（音爆只记录、震屏、放声，不伤人）、`GxSkyResult/GxSkyVerdict`（留给世界账本）。皇城 `Sim.Evil5.Sky.cs` 的简化版，不共用代码 |
| Game | `GameApp.Guanxing.cs`（含 `DrawGxSkyBar` 交锋条、高功 / 护法血条）、`GuanxingScene.cs`、`GuanxingModel.cs`、`GuanxingParts.cs`、`GuanxingView.cs`、`GuanxingView.Fx.cs`、`GuanxingCrowd.cs`、`MortalCrowd.cs`、`GxSky.cs`（远天光团、交锋光带、掠空、音爆与烈风环） |
| 公用钩子 | Step（`UpdateGuanxing`，内调 `GxEscortTick`、`GxSkyTick`）；`UpdateEnemies`（`GxDrive` 接管：先 `GxEscortNav`，再小队 / 首领）；`HookIncomingDamage`（各关通用的 `MortalShieldDamage`）；`CanSee`（`GxWalled`）；`DamageStructure`（`GxStructureFell`；法坛走 `FlSiteDamage`）；`StartFight` |
| 数值表 | `GxTune`（Sim.Guanxing.cs 开头，全游戏凡人兵种的气血 / 射程 / 冷却；兵器伤害与耐久在 `MortalArms`，Sim.MortalArms.cs）；`GxEscTune`（Sim.Guanxing.Escort.cs）；`GxSkyTune`（Sim.Guanxing.Sky.cs） |
| 胜负 | 楼顶小队出场后全灭 → `G.Won` → `OnFightWon`；主角死；楼下久无进展时楼顶出击（`SummitHoldT`）。远天斗法的 `GxSkyResult` 不改本关胜负 |
| 站桩测试 | `GuanxingTests.Standing_still_loses_because_the_summit_squad_comes_down` |
| 平衡测试 | `GuanxingBalanceTests.Proxy_hero_win_rate_is_about_even` |
| 随军高功 / 远天测试 | `GuanxingEscortTests`（一楼坛、开坛召兵、护法迎敌、骑兵不上楼、魔道拆坛、默认守顶、守不住派人下楼、干扰越长越偏邪道、掠空不瞬移且余波不伤人） |
| 文档 | [SETTINGS_正道第六章·酣战.md](<SETTINGS_正道第六章·酣战.md>) |

### 3.7 邪道第一章 · 山道截杀

| 项 | 内容 |
|---|---|
| FightKind | `evil_ambush`（场景 `mountain_path`） |
| Core | `Sim.Evil.cs`：`StartEvilFight`（ambush 分支）、`EnsureMohan/SetupMohan`、`SpawnDisciple`、`EvilThink`、`RaiseAlarm`、`EvilEscape`、`EvilFail`、`SwapEvilStories/RestoreStories`；`AiBrain.Flee.cs`：`AiFlee`、`PathDir`；`Core/World/MountainPath.cs` |
| Game | `GameApp.Evil.cs`（`StartEvilChapter`、`OnEvilWon/OnEvilFailed`、`DrawEvilHud`）、`Hud.Evil.cs`、`EvilEnv.cs`（`MountainEnv`）、`EvilScenes.cs`（`BuildMountainPath`） |
| 公用钩子 | `HookThink`（`AiFlee` → `EvilThink`）；`StartFight`（`StartEvilFight`） |
| 数值表 | `StoryTune.Ambush*`（`AmbushHanSkill/AmbushSuSkill/AmbushEscapeR/AmbushHeroStage/AmbushStartZ/AmbushCrow`） |
| 胜负 | 两人都死 → 全灭 → `OnFightWon`；任一人跑掉 → `EvilFail` → `OnEvilFailed`；主角死 |
| 站桩测试 | **没有** |
| 平衡测试 | `LevelWinRateTests`（`evil_ambush`）；`FleeAvoidTests` 测逃跑 |
| 文档 | [SETTINGS_邪道线·风雨楼·心灯庙.md](<SETTINGS_邪道线·风雨楼·心灯庙.md>) 第 4 节 |

### 3.8 邪道第二章 · 夜袭灵光寺

| 项 | 内容 |
|---|---|
| FightKind | `evil_temple`（场景 `lingguang_temple`） |
| Core | `Sim.Evil.cs`：`StartEvilFight`（temple 分支）、`TempleThink`、`CrowEscort`、`LampGuardSteer/LampGuardCore`；`Sim.EvilTemple.cs`：`TempleTune`、`TempleWard`、`SetupTemple`、`UpdateTemple`、`TemplePulse`、`TempleWardPush`、`TempleWardWeaponHit`、`TempleWardDamage`、`TempleHoldSteer`、`TempleAssignGuards`、`SpawnTempleElder`、`TempleEscape`；明灯禅师用 `Sim.Xindeng.cs`；`Core/World/TemplePlan.cs` |
| Game | `GameApp.Evil.cs`、`GameApp.Temple.cs`、`Hud.Temple.cs`、`TempleWardFx.cs`、`EvilEnv.cs`（`TempleEnv`）、`EvilScenes.cs`（`BuildTemple`） |
| 公用钩子 | Step（`UpdateTemple`）；`UpdateEnemies`（`LampGuardSteer` → `TempleHoldSteer`）；`MoveActor`（`TempleWardPush`）；`HitsCollider`（`TempleWardWeaponHit`）；`HookIncomingDamage`（`TempleWardDamage`）；`HookThink`（`AiFlee` → `EvilThink`） |
| 数值表 | `TempleTune`（Sim.EvilTemple.cs）、`StoryTune.Temple*` |
| 胜负 | 时限内诛尽守敌 → `OnFightWon`；元婴驰援后逃不掉 / 逃走 → 失败；主角死 |
| 站桩测试 | **没有**（`TempleRaidBalanceTests.Escape_timer_runs_out_means_caught` 只测时限） |
| 平衡测试 | `TempleRaidBalanceTests.Temple_raid_win_rate`、`LevelWinRateTests`（`evil_temple`）；寻路 `TemplePathTests`；心灯 `XindengLampTests` |
| 文档 | [SETTINGS_邪道线·风雨楼·心灯庙.md](<SETTINGS_邪道线·风雨楼·心灯庙.md>) 第二章 |

### 3.9 邪道第三章 · 古修洞府

| 项 | 内容 |
|---|---|
| FightKind | `evil_palace`（场景 `gu_palace`） |
| Core | `Sim.Evil3.cs`：`StartEvilPalace`、`EvilPalaceTick`、`PalaceThink`、`PalaceBreakSeal`、`PalaceSteer`、`PalaceCallPursuers`、`SpawnPalacePursuer`、`PalaceEscape`；`Sim.PalaceSeal.cs`：`PalaceSeal`、`SetupPalaceSeal`、`PalaceSealPush`、`PalaceSealWeaponHit`、`DamagePalaceSeal`、`BreakPalaceSeal`；`Core/World/PalacePlan.cs` |
| Game | `GameApp.Evil.cs`、`Hud.Evil.cs`、`PalaceScene.cs`、`PalaceSealFx.cs`、`EvilEnv.cs`（`PalaceEnv`） |
| 公用钩子 | `HookTick`（`EvilPalaceTick`）；`MoveActor`（`PalaceSealPush`）；`HitsCollider`（`PalaceSealWeaponHit`）；`HookThink`（`AiFlee` → `EvilThink` → `PalaceThink`，且 `AiFlee` 对 `PalaceBoss` 额外跑 `AiDefend`）；`StartEvilFight` |
| 数值表 | `StoryTune.Palace*`；判定半径 / 时间常量在 Sim.Evil3.cs 开头（`PalaceGrabR`、`PalaceEngageR`、`PalaceEscapeT` 等） |
| 胜负 | 携宝到洞口 → `OnFightWon`；顾长风携宝遁出 → `OnEvilFailed`；主角死 |
| 站桩测试 | 无专门站桩测试；最接近的是 `EvilPalaceTests.Boss_breaks_seal_grabs_treasure_and_escapes_if_unopposed` |
| 平衡测试 | `LevelWinRateTests`（`evil_palace`）；规则 `EvilPalaceTests` |
| 文档 | [SETTINGS_邪道线·风雨楼·心灯庙.md](<SETTINGS_邪道线·风雨楼·心灯庙.md>) |

### 3.10 邪道第四章 · 断云谷夺丹

| 项 | 内容 |
|---|---|
| FightKind | `evil_hunt`（`Sim.Evil4Kind`，场景 `beast_valley`，复用正道四章的兽和围猎队） |
| Core | `Sim.Evil4.cs`：`E4`、`Evil4State`、`StartEvil4`、`Evil4EndGame`、`UpdateEvil4`、`SuspicionTick`、`TaintTick`、`DanTick`、`ExitTick`、`Evil4Masked`、`Evil4Damage`、`Evil4Think`、`Evil4Escape`；`AiBrain.Evil4.cs`；`Sim.Hunt.cs` 全套 |
| Game | `GameApp.Evil4.cs`（`StartEvil4Chapter/DrawEvil4Hud`）、`Evil4View.cs`、`HuntScene.cs`、`HuntView.cs` |
| 公用钩子 | Step 经 `UpdateHunt` 末尾（`H.Rival`）调 `UpdateEvil4`；`CanSee`（`Evil4Masked`）；`HookIncomingDamage`（`Evil4Damage`，以及 `HuntDamage`）；**`HookThink` 里藏在 `AiFlee` 开头的 `AiEvil4`**；`StartEvilFight` |
| 数值表 | `E4`（Sim.Evil4.cs 开头）+ `HB` |
| 胜负 | 携丹在垭口撑满 → `Evil4Escape` 放行 `EndT` → `OnFightWon`；正道封丹 → 失败；主角死 |
| 站桩测试 | **没有** |
| 平衡测试 | `Evil4BalanceTests.Proxy_player_win_rate_is_about_even`；规则 `Evil4Tests` |
| 文档 | [SETTINGS_邪道第四章.md](<SETTINGS_邪道第四章.md>) |

### 3.11 邪道第五章 · 皇城

另一子代理正在改，合并后补。

（已知它挂在公用流程上的入口名，均来自公用文件：Step `UpdateEvil5`；`UpdateEnemies` `SiegeDrive` / `SiegeSteer`；`MoveActor` `SiegeDomePush`；`HitsCollider` `SiegeWeaponHit`；`DamageStructure` `E5StructHook`；`HookIncomingDamage` `E5SwarmDamage`；`HookGuardHit` `E5BatGuardPass`；`HookBodyHit` `E5BatPass`；`AiDefend` `BarrierStops`；`StartEvilFight` `StartEvil5`。设定 [SETTINGS_邪道第五章·皇城.md](<SETTINGS_邪道第五章·皇城.md>)。）

### 3.12 试剑塔

| 项 | 内容 |
|---|---|
| FightKind | `tower_1` … `tower_12`（`Sim.TowerPrefix`；`TowerFloorOf` 解析） |
| Core | `Sim.Tower.cs`：`TowerFloors`（每层场景 / 目标 / 主角境界）、`TowerTune`、`StartTowerFight`、`TowerSetupHero`、`TowerApplySect`、`TowerBuild`（布阵）、`TowerFoe`、`UpdateTower`、`TowerBossTick/TowerBossShift`、`TowerWin/TowerFail`、`TowerProxyHero`、`ExitTower`；`Core/Story/TowerProgress.cs` |
| Game | `GameApp.Tower.cs`（`DrawTowerMenu/StartTowerFloor/DrawTowerHud`）；场景借用其他关（`duel/dock/cloud/herb/mountain_path/lingguang_temple/plaza/mortal_town/gu_palace`） |
| 公用钩子 | Step（`UpdateTower`）；`StartFight` 第一个分派；`ExitTower` 也被 `RestoreHero`（Sim.Evil.cs）调用；`KitFor` |
| 数值表 | `TowerTune`（`Skill`、`SectSkill`、`SurviveK`、`TimeK`、`FoeStage/FoeGf/FoeN`、`Boss*`、`Ward*`） |
| 胜负 | 按 `TowerGoal`：击败 / 存活 / 护法 / 限时 / 塔主；`TowerCleared` 或 `TowerFailed` → `OnTowerFailed` |
| 站桩测试 | `TowerTests.Idle_hero_loses` |
| 平衡测试 | `TowerBalanceTests.Measure_win_rates`、`Tune_sect_skill`；规则 `TowerTests` |
| 文档 | [SETTINGS_试剑塔.md](<SETTINGS_试剑塔.md>) |

### 3.13 3v3 房间（联机）

| 项 | 内容 |
|---|---|
| FightKind | 不用 FightKind；`NetBridge` 直接设 `Mode=Fight`、`HasFoes=false`，胜负交给 `MatchRules` |
| Core | `Core/Room/RoomConfig.cs`：`SeatConfig`、`RoomOptions`、`RoomConfig.Validate/ToSpec/EffectiveRealm`、`MatchRules.Tick/Decide/Respawn` |
| Game / Net | `Game/NetBridge.cs`（`GameNetBridge`）、`Game/GameApp.Net.cs`；`Net/`（`NetBootstrap`、`NetSession`、`NetGameDirector`、`RoomView`、`LobbyView`、`LoadoutStore`） |
| 公用钩子 | 不挂关卡钩子；走全部通用流程。合作模式会调 `CloudRoster` |
| 胜负 | `MatchRules.Tick`：全灭即败，超时按平均气血比 |
| 测试 | `RoomTests`、`SectRoomBalanceTests`（门派平衡）；`NetTests/`（`RoomTests.cs`、`WireTests.cs`） |
| 文档 | [ROOM_3V3.md](<ROOM_3V3.md>)、[NET_UNITY.md](<NET_UNITY.md>)、[DESIGN_net.md](<DESIGN_net.md>)、[BALANCE_门派房间.md](<BALANCE_门派房间.md>) |

### 3.14 城镇 / 地点（自由模式）与切磋

| 项 | 内容 |
|---|---|
| 模式 | `GameMode.Town`（不是 FightKind）；切磋 `StartSpar(kind)` 用 `puppet` / `zhaoling`，结束 `EndSpar` |
| Core | `Sim.Player.cs`（`TownMove`：气血法力恒满）、`Sim.Flow.cs`（`StartSpar/EndSpar`）、`Core/Data/StoryData.cs`（`NpcDatabase`、`LocationDef`） |
| Game | `GameApp.Journey.cs`（`EnterSite`、`TownUpdate`、`OnInteract`、`TrySpar`、`SpawnNpc/UpdateNpc`）、`Town.cs`（六个地点）、`ArtTown.cs`、`ArenaEnv.MakeTown` |
| 测试 | `CoreTests.cs`（JourneyTests / FlowTests） |
| 文档 | [DESIGN_journey.md](<DESIGN_journey.md>) |

---

## 四、标「待核」的地方汇总

- 1.2：Steer 都改写 `A.Mv`、排在后面的生效（顺序本身已核，覆盖关系没逐个核）。
- 2.5：武道在 `Game/Views.cs` 里的具体画法。
- 2.6：`PlaceFuluAltar` 在皇城以外没找到调用方。
- 2.10：`GameEvents.cs` 是否覆写了 `Burst`（grep 结果里有 `Burst`，表里按「全部覆写」写的）。
- 3.3：血池两分钟突破、六分钟元婴是不是只加压、不直接判负。

## 五、顺手发现的问题（只列出，未改）

1. ~~**`MortalDamage` 是死代码**~~ 已改（2026-12-06 凡人兵器）：`MortalDamage` 和观星楼的 `GuanxingDamage` 并成各关通用的 `MortalShieldDamage`（Sim.MortalArms.cs），飞舟、皇城的盾兵也挡修士的飞剑 / 剑气了。
2. **伤害钩子顺序可疑**：放大类的 `FengyuDamage`（听雨诀加伤）排在吸收类的 `ChandingAbsorb`（禅定罩）和减伤类的 `XindengDamage`（金刚定）之后。所以禅定罩吸收的是没加成的伤害，听雨加成只乘到打穿以后的余伤上；罩子全部吸收时 `dmg<=0`，`FengyuDamage` 直接返回，听雨蓄势不消耗。
3. ~~**凡人兵打修士绕过 `HurtActor`**~~ 已改（2026-12-06，策划「凡人的刀剑打修士也正常算，这样不会穿过禅定罩了」）：`GxHurt` 删了，凡人打修士走 `HurtActorLight`，钩子照常。凡人对砍凡人仍走 `MortalHurt`。
4. **钩子藏得深**：邪道四章的 `AiEvil4` 不在 `HookThink` 表里，而是写在 `AiFlee` 开头；邪道一到三章的 `EvilThink` 也从 `AiFlee` 进。只看 `Sim.Hooks.cs` 会漏掉。
5. **`HurtActor` / `KillActor` / `AiBrain.Think` 里有按 `Kind` 写死的关卡逻辑**（`yanwu`、`lin`、`puppet`、`zhaoling`），没走钩子。
6. **注释过时**：`AiBrain.XSkill.cs` 说心灯庙 / 风雨楼 AI 会在 `HookThink` 里提前返回，但现在 `AiXindeng` 永远返回 false，`AiFengyu` 只在鸟妖时返回 true。
7. **`Events.Wuxing.cs`、`Events.Bodies.cs` 的事件 Game 层没有覆写**，发出去没人接（五行画面靠 `WuxingFx` 读状态）。
8. **站桩必输测试缺口**：赵凌、云海群战、废城血池、山道截杀、灵光寺、古修洞府（只有接近的）、围猎撼山兕、断云谷夺丹都没有「多种子量站桩胜率 < 10%」的测试。现有的只有木傀儡、锁龙涧、观星楼、试剑塔。
9. **场景 Env 两份**：山道 / 灵光寺 / 洞府的 `WorldEnv` 在 Game 层 `EvilEnv.cs`，测试用 `LevelWinRateTests` 里的同源副本，改一边容易忘另一边。
