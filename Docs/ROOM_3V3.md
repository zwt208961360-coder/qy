# 云海正邪 3v3 · 自定义房间 (Net 层设计 + Game 层接入说明)

模式 `NetGameMode.Arena3v3`: 云海全程空战, 正道(青云门, web team 'p') vs 邪道(雾都, 'e'), 每队 3 席, 最多 6 名真人, 空位可由 AI 补位。
房主权威: 所有设置经 `RoomCmd` 发给房主, 房主校验后用 `RoomState` 全量广播(可靠通道)。

## 1. 文件
- `Net/Pure/` (无 UnityEngine, 已用 dotnet 风格测试: NetTests/RoomTests.cs)
  - `RoomTypes.cs` 数据: `Loadout`(与 Core.Loadout 字段同名: Swords/Orbs/Guard/Jade/Qi/Blink/Wave/Mist/Pofog/Palm + Realm/Stage + Gongfa[])、`SeatConfig`、`SeatInfo`、`RoomOptions`、`RoomState`、`RoomCmd`、`ChatMsg`、`MatchResultMsg`、`PlannedActor`、`TeamStatus`。
  - `RoomRules.cs` `Catalog`(境界/小境界/法宝/功法表, 镜像 web game.js 与 Core Tuning)、`LoadoutRules`(槽位与境界门槛校验)、`LoadoutTable`(正: 剑修/守御/游走, 邪: 控水/雾遁/破雾 三套预设)、`StatPreview`(属性预览, 镜像 calcStats)、`AiTier`(新手.2/普通.5/熟练.7/精英.85/宗师.95)、`AiNames`、`RoomRules.Decide`(胜负)、`ChatText`/`ChatLimiter`。
  - `RoomModel.cs` 房主侧权威逻辑(入座/换队/锁定/踢人/添加移除 AI/改配置/改房间设置/倒计时/出战名单/再来一局)。
  - `RoomCodec.cs` 二进制编解码; `LoadoutDto.cs` 本地保存格式。
- Unity 层: `NetSession`(房间生命周期、聊天、结果、倒计时)、`NetGameDirector`(开局生成、胜负轮询、旁观)、`INetTeamGameBridge`、`RoomView`(IMGUI 房间界面)、`LoadoutStore`(persistentDataPath/qy_loadouts.json)。

## 2. 规则
- 座位 id = 队伍*3 + 序号 (0..2 正道, 3..5 邪道)。房主默认坐正道 0 号, 第一位客人进邪道, 之后自动补人少的一队。
- 人数平衡: 真人数之差 ≤ 1, 但开启「AI 补位」时放宽(可选项 `AiFill`, 默认开)。关闭 AI 补位前必须先平衡。
- 修为: 房间选项 `UniformRealm`(统一修为, 默认开, 由房主设置 `UniRealm/UniStage`, 默认 筑基后期) 开启时全员(含 AI)按该境界, 座位里保存的境界被忽略(见 `RoomModel.EffectiveFor`); 关闭时每席自选 凡人/筑基/结丹/元婴/阳神 + 初/中/后/圆满。
- 法宝/功法槽位 = game SLOTS: 攻击(飞剑+控水珠 ≤3)、防御(随身剑/玉盾/黑煞真气 ≤2)、功能(乾坤梭 1)、神通(剑气/聚云/破雾/破雾掌 ≤4)、功法 ≤4 项(层数 1-3, 不可重复)。
- 境界门槛(`Catalog.Items[].MinRealm` / `GongfaMinRealm`, 可调): 控水珠/黑煞真气/乾坤梭/剑气/聚云/破雾 需筑基+, 破雾掌 需结丹+, 观微诀/聚云诀/九幽雾诀/血煞诀/雾都心法 需筑基+。凡人只给警告(不能腾空/聚云)且不能带受限物品。**这张门槛表是 Net 的假设, 请 Game 层对照 Core 实际规则修正。**
- 破雾掌每队至多 1 人 (`RoomRules.MaxPalmPerTeam`, 0=不限)。
- 警告(黄色, 不阻止开始): 凡人不能腾空、飞剑与控水珠同带时控水珠不生效、无攻击/防御法宝、聚云但没有聚云诀/雾都心法/九幽雾诀、破雾掌无破雾。
- AI 默认水平: 正 .8/.7/.6, 邪 .85/.75/.65 (`RoomRules.ZhengAiSkill/XieAiSkill`); 房主可逐个设置 0.1-1.0、神识开关、名字(随机修仙名)、法宝/修为, 并可换队/移除/锁定空位。
- 房间选项: 房间名、地图(云海/演武场/广场)、统一修为、AI 补位、回合时间(60-900 秒, 默认 300)、复活开关+次数(1-9)、友伤、神识限制(全员禁用神识)、同队出生、战前倒计时(1-10 秒, 默认 3)。
- 开始条件: 全部真人已准备(房主自动准备)、所有座位配置合法、双方至少各有一名参战者(含 AI 补位)。修改配置/选项会取消对应玩家的准备。
- 胜负: 一方全灭(「在场」= 存活或仍可复活)即胜; 超时按双方平均气血比例高者胜, 相等平局。结算表: 击杀/死亡/伤害/精防次数/延迟/剩余气血。
- 聊天: 120 字, 房主转发并校验昵称(防伪造), 每人 5 秒内最多 3 条。

## 3. 流程
1. 房主在大厅选「云海正邪 3v3」创建房间 → `NetSession.Room` 建立, MaxPlayers=6。
2. 客人加入 → 审批(版本握手, 房间已满/倒计时/对局中拒绝) → `Room.OnJoin` 自动分座 → `RoomState` 广播。
3. 双方在 `RoomView` 编辑; 房主「开始」→ `StartCountdown` → 每秒广播 → 归零触发 `NetSession.CountdownFinished` → `NetGameDirector.HostStartTeamMatch()`:
   `room.BuildPlan()`(AI 补位) → `OnModeStart` → `OnTeamMatchStart(room, plan)` → 逐个 `ServerSpawnFighter(p)` → `room.MarkPlaying`(座位带 ActorId) → 广播房间状态 → `HostBeginGame`(roster Playing)。
4. 客人收到房间状态后再收到 roster Playing → `OnModeStart` + `OnTeamMatchStart(replica, PlanFromState)`。之后与 2 人模式相同: 60Hz 模拟/20Hz 快照/30Hz 输入。
5. 房主每 0.25 秒 `ServerQueryTeamStatus` → `RoomRules.Decide` → 结束时 `ServerCollectResults` → 结果广播(`qy.res`) → 双方 `OnMatchResult`。
6. 结果界面: 房主「再来一局」(`HostRematch`: 回房间 + 全员视为已准备 + 直接倒计时) 或「回到房间」(`HostBackToRoom`); 客人等待。

## 4. Game 层必须实现 (`INetTeamGameBridge : INetGameBridge`)
基础 `INetGameBridge` 的所有成员照旧(`ServerSpawnPlayer` 在 3v3 中不会被调用)。新增:
| 成员 | 要求 |
|---|---|
| `OnTeamMatchStart(RoomState, List<PlannedActor>)` | 双方调用。读 `room.Options`: 地图、回合时间、**复活开关/次数**、**友伤**、**神识限制**、同队出生。客人侧 `fighters[i].ActorId` 已填好。 |
| `ServerSpawnFighter(PlannedActor p)` | 生成一名参战者(真人或 AI)并返回 actorId。`p.Team` 0/1 → web team 'p'/'e'; `p.Loadout` 是**生效**配置(统一修为已套用): 境界/小境界 → Core realm/stage, 其余字段与 Core `Loadout` 同名(Swords/Orb←Orbs/Pofog/Guard/Jade/Qi/Blink/Wave/Mist/Palm), `Gongfa` 的 Id 是 `Catalog.GongfaIds` 下标(qingyun/duanti/guanwei/juyun/jiuyou/xuesha/wudu)、Lv 1-3。AI: `p.Skill` → `ai.skill`, `p.Sense` → AI 神识, `p.Nick` 显示名。真人: `p.ClientId` 为所有者, `p.SenseAllowed=false` 时禁用神识键 G。出生点用 `p.Index` + `Options.FriendlySpawn`。 |
| `ServerQueryTeamStatus(TeamStatus)` | 每 0.25 秒调用: 每个参战者填 `ActorId/Team/Alive/OutForGood/HpFrac(0..1)`。`OutForGood` = 已阵亡且不会再复活; 胜负据此判定。 |
| `ServerCollectResults(MatchResultMsg)` | 结束时填每行 `Seat/Team/Kills/Deaths/Damage/PerfectDefs/HpFrac`(Nick/IsAi/RttMs 由 Net 补全)。需要 Game 统计击杀/伤害/精防。 |
| `OnMatchResult(MatchResultMsg)` | 显示结算(Net 的 `RoomView` 已画一张默认表, 可自行替换), 并停止玩家操作。 |
| `ClientSpectate(int actorId)` | 本地玩家死亡且无法复活时, 第三人称跟随该队友; -1 = 停止。Net 会在目标死亡时自动换下一个, 也可调用 `NetGameDirector.SpectateNext(±1)` 绑定切换键。 |
| 复活 | `RespawnOn` 时 Game 负责复活逻辑(次数、出生点); 复活后该 actor 的 Dead 标志清除, Net 自动退出旁观。 |
| 快照 | `ActorState.Team` 必须填(0/1), `Flags.Dead` 表示当前死亡(旁观判定用)。 |
| `StatPreview.Override` | 可选: 设置 `Func<Loadout, StatPreview?>` 返回 Core 真实的 calcStats 结果, 房间属性卡将改用它。 |
| 门槛表 | 对照 Core 修正 `Catalog.Items[].MinRealm` 等(Net 的假设)。 |

接入代码:
```csharp
var rt = NetBootstrap.EnsureRuntime(bridge /* 同时实现 INetTeamGameBridge */, true);
// 3v3 的房间界面由 RoomView 自动显示(模式为 Arena3v3 且未开打或在结算时)。
```

## 5. 界面 (RoomView, IMGUI, 无预制体)
标题栏(房间名、房号 IP:端口 + 复制、延迟/房主、关闭/离开) | 左: 正道/邪道两列各 3 张座位卡(头像占位、昵称、[房主]/[AI] 标签、境界·预设、已准备/延迟/AI 水平徽章、法宝功法文字标签、编辑/踢出/移除/换队/坐这里/+添加 AI/锁定) | 右: 标签页「房间」「我的法宝功法」「AI 管理」(法宝功法页含预设按钮、境界、槽位计数器与开关、功法层数、校验红/黄提示、属性预览卡、应用/放弃、保存/载入本机配置) | 底: 聊天栏 + 开始/准备按钮; 倒计时覆盖层; 结算表(再来一局/回到房间)。
客人只能编辑自己的座位, 房主可编辑全部。

## 6. 未验证
- 全部 Unity 层(RoomView 的 IMGUI 布局、NetSession 新增 NGO 调用)未在 Unity 内编译运行; Pure 层用 csc+xunit 替身验证。
- 属性预览与门槛表是 web 数值的镜像, 与 Core 可能不完全一致。
- 对局中途真人掉线: 座位转为「托管」AI 标记(`Cfg.AiName + "(托管)"`), 但 Net 不负责接管该 actor 的 AI, 需 Game 层在 `ServerDespawnPlayer` 中把该 actor 交给 AI。
