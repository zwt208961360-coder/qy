# 并行开发分工（2026-12-03，多个子智能体同时改同一个工程）

工程：`E:\wentao\青云电脑\qy-main\UnityProject`（电脑版，Unity 6000.6，URP）。下文路径都相对 `Assets/_Qingyun/`。
**设定以 `Docs/SETTINGS_邪道线·风雨楼·心灯庙.md` 为准**；废城部分另见 `E:\wentao\ai-team\tasks\005-feicheng-design.md`。架构见 `Docs/ARCHITECTURE.md`：`Core` 是纯 C#（禁止 UnityEngine），`Game` 是表现层。坐标约定：Core 的 z 向南为正，Unity 里 z 取反（`U.V()` / `P(x,y,z)=new Vector3(x,y,-z)`）。

## 铁律
1. **只改自己名下的文件**（见下表）。别人的文件如果非改不可，只允许**最小的、局部的** Edit（加一行调用或一个 case），并在报告里列出。绝不整文件重写别人的文件。
2. 用 Read/Edit/Write 工具改文件（UTF-8）。**不要用 PowerShell 的 Get-Content/Set-Content/Out-File 改文件**（会把中文变乱码）。
3. **不要运行 Unity**、不要 git commit/reset/checkout/stash，不删别人的文件。
4. 编译检查，每个人用自己的输出目录（避免互相覆盖）：
   ```bash
   QY_OUT="E:/wentao/ai-team/results/cc_<你的代号>" QY_PROJ="/e/wentao/青云电脑/qy-main/UnityProject" bash E:/wentao/ai-team/tools/unity-compile-check.sh editor
   ```
   最后一行 `ALL OK` 才算过。如果报错在**别人的文件**里（别人正在改），等一两分钟再跑，**不要去修别人的文件**。你交付时，你自己文件里的错误必须为 0。
5. 改完写报告：`E:\wentao\ai-team\results\006\<代号>.md`（中文），写明：做了什么、文件清单、改了谁的文件（哪几行）、怎么验证的、没做完或不确定的地方。

## 已经搭好的骨架（Claude 写的，直接用，不要改结构）
- `Core/Sim/Model.Ext.cs`：所有新字段都已声明（Loadout.Piaoyao/Youming/Yudeng/Seal/Roar/Vajra；Actor.Sect/MoveLockT/Piao*/Youming*/Yudeng*/Phantoms/Summoner/Phantom/Vajra*/Roar*/Seal*/LampBroken/Escaped；AiState.Flee*/Monk/YudengP）。需要新字段就在**你自己的文件**里另写 `partial class Actor/Loadout/AiState`。
- `Core/Sim/Sim.Hooks.cs`：挂钩分发。HurtActor 开头 → `XindengDamage/FengyuDamage`；每帧 `UpdateActorCommon` → `FengyuTick/XindengTick`（`MoveLockT` 已在这里递减）；武器撞防御 → `FengyuGuardHit/XindengGuardHit`；武器相撞 → `FengyuClash`；武器命中身体 → `FengyuBodyHit/XindengBodyHit`；AI 思考开头 → `AiFlee/AiXindeng/AiFengyu`（返回 true 表示本帧已接管）。注意：玩家不走 UpdateEnemies，但 `UpdateActorCommon` 对玩家也调用，HookTick 对所有人生效。
- 身法禁用：遁（Shift）、人剑合一/乾坤梭、血遁已检查 `MoveLockT`；飘摇要自己检查。
- 按键（`Game/Control.cs`，已绑定）：E = 飘摇（`Loadout.Piaoyao` 时）否则乾坤梭；R = 幽冥刺（`Loadout.Youming` 时：按下 `Sim.YoumingPress`、松开 `Sim.YoumingRelease`）否则剑气；5 `Sim.KeyYudeng`；6 `Sim.KeySeal`；7 `Sim.KeyRoar`；8 `Sim.KeyVajra`。联机客人发的动作字符串：`piao / you+ / you- / yudeng / seal / roar / vajra`。
- `Core/Data/Sects.cs`：四门派的 Loadout/功法/配色与 `Sects.Apply(actor, id)`。
- `Core/World/BuildingShell.cs`：可进入建筑外壳（墙 + 门洞 + 屋顶 + 楼板 + 楼梯 + 宝塔）。`Structure` 有 `Hollow/Floors/DoorW/BackDoor/RoofH`，外观层按它画。
- `Core/World/TemplePlan.cs`：灵光寺布局（含佛像 `StructureKind.Statue`、心灯 `StructureKind.Lamp`）。`Core/World/MountainPath.cs`：山道地形与路线。`Game/EvilScenes.cs`：山道外观（已完成）+ 灵光寺外观空壳 `BuildTemple`。
- 场景 kind：`mountain_path`（山道截杀）、`lingguang_temple`（灵光寺）、`mortal_town`（废城）。

## 分工
| 代号 | 内容 | 名下文件 |
|---|---|---|
| **town** | 废城：按总设计重写城市规划，建筑改为可进入的空壳（BuildingShell）；"地面"系统（站上楼板/楼梯/瓦砾/矮墙，从楼上掉下来）；打中建筑时显示建筑名与耐久条；审查并修正 Codex 写的废城逻辑（凡人、师弟、破坏） | `Core/World/TownPlan.cs`、新 `Core/Sim/Sim.Ground.cs`、`Core/Sim/Sim.Movement.cs`（地面部分）、新 `Game/Hud.Structures.cs`、`CoreTests/Tests/TownPlanTests.cs`；Codex 写过的废城逻辑所在段落（`Sim.Weapons.cs` 里结构/凡人部分、`Sim.Flow.cs` 里师弟/凡人部分） |
| **art** | 建筑外观：每种 StructureKind 的低模（完好/半毁/倒塌三态，墙/门洞/楼层与碰撞外壳一致，能进屋看到屋内），倒塌与受击特效；废城整体外观（街道、河、桥、农田、城墙）；灵光寺整体外观（台地、石阶、悬崖、松林、所有殿宇、**佛像**、心灯） | 新 `Game/TownKit.cs`、`Game/Town.cs` 的 `BuildMortalTown`/`RefreshStructure`、`Game/EvilScenes.cs` 的 `BuildTemple` 及灵光寺部分 |
| **fengyu** | 风雨楼：飘摇、幽冥刺；羽灯与幻化鸟妖（含 AI 邪修使用、鸟妖缠斗 AI、虚幻外观）；对应特效与 HUD（蓄力/悬浮提示、羽灯状态） | `Core/Sim/Sim.Fengyu.cs`、新 `Game/FengyuFx.cs`、新 `Game/Hud.Fengyu.cs`、新 `Core/Sim/Events.Fengyu.cs` / `Game/GameEvents.Fengyu.cs`（如需事件） |
| **xindeng** | 心灯庙：六门功法数值（Tuning）、传灯手、明镜台、镇心印、狮子吼、金刚定、灯焰反照、心灯诀与"心灯被毁"；灯师 AI；特效 | `Core/Sim/Sim.Xindeng.cs`（含 Tuning.AddExtraGongfa、AiXindeng）、新 `Game/XindengFx.cs`、新 `Game/Hud.Xindeng.cs`、新 Events 分部文件 |
| **campaign** | 入口整合（标题页 → 青云线 / 邪道·雾都线 子菜单）；邪道两章流程（阵容、开场对白、逃跑 AI、跑掉判定、胜负、解锁）；山道与灵光寺的 Env（地形/可走/碰撞/结构）；新角色外观（墨寒、韩松、苏芷、明灯禅师、林川、秦岳、白露、血羽鸦）；关卡 HUD 目标提示 | 新 `Game/GameApp.Evil.cs`、`Game/GameApp.Journey.cs` 的 `DrawTitle`、`Game/GameApp.cs` 的 `MakeEnv/BuildScene`（只加 kind 分支）、新 `Core/Sim/Sim.Evil.cs`、`Core/Ai/AiBrain.Flee.cs`、新 `Game/EvilEnv.cs`、`Game/Views.cs` 的 `LookOf`、新 `Game/Hud.Evil.cs` |
| **net** | 联机房间选敌我门派（房间配置、编解码、房主 UI、开局按门派套装备与配色、AI 补位同门派）；联机动作字符串映射新按键 | `Net/**`、`Game/NetBridge.cs`、`Game/GameApp.Net.cs`、`NetTests/**` |
