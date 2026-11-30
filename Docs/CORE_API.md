# Qingyun.Core API 概览

纯 C#(C# 9, 无 UnityEngine), 源码 `UnityProject/Assets/_Qingyun/Core`, asmdef `Qingyun.Core` (noEngineReferences, 引用 Newtonsoft.Json)。测试: `CoreTests`(`dotnet test`, 56 项全绿)。命名空间 `Qingyun.Core`。

## 目录
| 文件 | 内容 |
|---|---|
| `Math/Vec3.cs` | `Vec3`(three.js 语义)、`MathUtil`、`IRng`/`Rng`/`ScriptedRng` |
| `Data/Tuning.cs` | `Tuning`: REALMS/STAGES/GONGFA/SLOTS/FABAO/MISC/SKY 默认值 + JSON 覆盖 |
| `Data/StoryData.cs` | `StoryLines`、`NpcDatabase`、`Voice.Hash` |
| `Sim/Model.cs` | `Actor`、`Weapon`、`Mist`、`Loadout`、`DefObj`、`WorldEnv` 等数据 |
| `Sim/Interfaces.cs` | `IActorActions`、`IWorldView`、`PlayerInput`、`InputFrame` |
| `Sim/Events.cs` | `SimEvents`(特效/音效/喊话钩子)、`RecordingEvents`(测试) |
| `Sim/Sim*.cs` | `Sim`: 整套战斗规则(partial) |
| `Ai/AiBrain.cs` | AI 决策 |
| `Story/*.cs` | `JourneyState`(存档 qy_journey_v3)、`StoryRunner` |
| `Room/RoomConfig.cs` | `RoomConfig`/`SeatConfig`/`RoomOptions`、`MatchRules`(3v3) |

## 基本用法
```csharp
var sim = new Sim(Tuning.Default(), env: myEnv, events: myEvents, rng: new Rng(seed));
sim.Story1 = StoryLines.Parse(json1); sim.Story2 = StoryLines.Parse(json2);
var p = sim.CreatePlayer();            // 陆沉, Actors 里 IsPlayer=true
sim.StartFight("puppet");              // puppet / zhaoling / cloudgroup
// 每帧: 填输入 → Step
p.Input.Forward = ...; p.Input.CamYaw = ...; p.Input.CamPos = ...;
sim.KeyJump(p); sim.LmbPress(p); sim.LmbRelease(p); sim.GuardDown(p, DefKind.Sword) ...
sim.Step(Math.Min(realDt, .05f));
```
- **环境**: 继承 `WorldEnv` 覆写 `TerrainH`/`Walkable`/`WeaponSlot`, 填 `Colliders`, `SpawnX/Z`, `AirOnly`; `sim.EnvFactory = kind => env` 供场景切换(plaza/cloud)。
- **事件**: 继承 `SimEvents` 覆写 `FloatText/Sfx/Burst/Hitstop/Shake/Bark/Banner/ActorKilled/PlayerDefeated`; `Sim.Freeze`/`Shake`/`SlowK` 是需要 Unity 层读取的全局状态。
- **配音**: `Voice.Hash(who, text)` → 8 位小写十六进制, 文件 `StreamingAssets/Audio/<hash>.mp3`; 与 `tools/gen_voice.py fnv` 一致(测试逐句校验 208 个文件)。
- **多真人**: 任何 `IsPlayer` 角色都有自己的 `Input`, `Step` 逐个更新; `Sim.Player` 取第一个。
- **输入/键位方法**(均带 `Actor P`): `KeyJump`(空格) `KeyFly`(F) `KeyBlink`(E) `KeyCastSpell(P, palm)`(1/2) `KeyMist`(X) `KeyWave`(R) `GuardDown/GuardUp(kind)`(K·右键/Q/Z) `LmbPress/LmbRelease`(按住 ≥0.3s 御剑) `RmbPress/RmbRelease` `LockPress`(中键) `ToggleSense`(G) `CtlWheel`(滚轮) `CtlMouse`(御剑转向) `ReleaseAll`。按住 3 → `Input.QiChannel`。
- **动作接口 `IActorActions`**: `Sim` 实现; 玩家与 AI 同一套(`FireSword/FireWave/RaiseGuard/LowerGuard/Blink/CastMist/MeleeSlash/CtlStart/CtlStop/QiChannel/CloudCast/BreakCloud`)。
- **AI**: `AiBrain.Think(actor, dt, IWorldView, IActorActions)` 由 `Sim.Step` 自动调用; 返回 `InputFrame`(移动/动作记录)。服务器权威联机直接用 `Sim`。
- **数值覆盖**: `tuning.ApplyJson("{\"MISC.DUR_PARRY\":12}")` 或嵌套对象; `Set(path, v)` / `Get(path)`; 之后 `sim.ApplyTuning()` 重算全员属性。
- **剧情/流程**: `StoryRunner.StartChapter1/2`、`ShowDialogue` 回调、`DialogueFinished()`; `JourneyState.PickTalk/Save/ReadSave/Continue`。
- **3v3 房间**: `RoomConfig.Validate(tuning)` → `ValidationResult{Errors,Warnings}`; `RoomConfig.Build(sim)` 返回 座位→`Actor`(真人 `IsPlayer`, AI 带 `AiState`, 同属性公式; 统一修为开启时忽略座位境界); `MatchRules(sim, options, actors).Tick(dt)` → `MatchResult{Over,Winner(0/1/-1平),Reason}`: 全灭(在场=存活或有复活次数)即败, 超时按平均气血比例, 可选复活(次数/延迟, `OnRespawn`)。

## 与 ROOM_3V3.md 的对应/假设
- 座位 id = 队伍*3+序号; 功法层数 1-3、≤4 项不重复; 攻击≤3、防御≤2、神通≤4(`SLOTS`); AI 技能 0.1–1.0。
- Core 目前**没有境界门槛表**(网页规则里装备不受境界限制, 仅凡人不能腾空/御剑/聚云诀才能聚云), 门槛由 Net `Catalog` 自管; Core 只给出警告。
- `FriendlyFire` 选项已在 `RoomOptions` 中, **Sim 尚未实现友伤**(伤害判定始终按队伍区分); `SenseAllowed=false` 只关闭 AI 神识, 真人禁用 G 键由调用方处理。
- 对局统计(击杀/伤害/精防)未内置: 精防次数可读 `Actor.NPerfect`, 击杀走 `SimEvents.ActorKilled`。

## 未移植(原因)
渲染/粒子/音频合成/DOM HUD/相机/鼠标键盘事件绑定/画质自适应(表现层); journey 的 2D 水墨地图绘制与碰撞位图(Game/UI 层); fabao_models/rig/style 等模型(美术); 镜头对锁定的软跟随(相机)。防御法宝只保留参与判定的几何(`UpdateGuardGeometry`)。
