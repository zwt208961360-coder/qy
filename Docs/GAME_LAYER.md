# 青云试剑 · Game 层 (Qingyun.Game) 说明

## 运行方法
1. 用 Unity 6000.6.11f1 打开 `UnityProject`, 等脚本编译完成。
2. 菜单 **Qingyun / Create Test Scene** (生成 `Assets/Scenes/Arena.unity` 并加入 Build Settings; 场景里只有一个 `QingyunBootstrap` 物体)。
3. 点 Play。即使不建场景, 在任意场景按 Play 也会由 `[RuntimeInitializeOnLoadMethod]` 自动创建游戏(启动参数 `-qynetdemo` / 场景中有名为 `QY_NoBootstrap` 的物体则不创建, 以免干扰 NetDemo)。
4. 一切由代码创建: 相机、光照、天空、平台/石柱/云海/月亮、角色、法宝、云团、HUD、音频, 无需预制体/材质资源。
5. 数据 JSON 读取 `StreamingAssets/Data/*.json` (已复制自 `_Qingyun/Data`), 编辑器下找不到则回退 `Assets/_Qingyun/Data`。配音读 `StreamingAssets/Audio/<fnv>.mp3`。

## 程序集
- `Qingyun.Game` (Assets/_Qingyun/Game): 引用 Qingyun.Core / Qingyun.Net / Unity.InputSystem / Unity.Netcode.Runtime + Newtonsoft.Json。不依赖 URP/Cinemachine/TMP 程序集(材质按 `GraphicsSettings.currentRenderPipeline` 在 URP Lit 与内置 Standard 间自动选择, 半透明统一用 Sprites/Default, 因此当前未指定 URP 资产的工程也能显示)。
- `Qingyun.Editor` (Assets/_Qingyun/Editor, 仅编辑器): 菜单 `QingyunMenu`。

## 文件
| 文件 | 内容 |
|---|---|
| `GameApp.cs` | 总控: 创建 Sim、60Hz FixedUpdate 驱动、视图同步、相机/输入/HUD、演武场、重试 |
| `GameApp.Journey.cs` | 标题菜单、旅程(第一章→长老对白→2D 地图→六地点→第二章云海群战→尾声)、存档(PlayerPrefs `qy_journey_v3`)、NPC 对话 |
| `GameApp.Net.cs` / `NetBridge.cs` | 联机入口与 `GameNetBridge : INetTeamGameBridge` |
| `Views.cs` | `ActorView`(基本体人形/倾斜/云团/背剑/玉盾/黑煞罩/束缚/名牌血条)、`WeaponView`(剑/控水珠/云雾束/剑气/破雾掌 + 拖尾)、`MistView`、`WorldView` |
| `Scenery.cs` / `Town.cs` / `ArenaEnv.cs` | 云海场景、六个地点、`WorldEnv` 派生(地形/可走/碰撞柱) |
| `Control.cs` | `PlayerControl`(新 Input System 键鼠) 与 `CameraRig`(第三人称带碰撞/第一人称/御剑剑视角/锁定软跟随/电影机位) |
| `Hud.cs` | IMGUI 水墨金线 HUD: 三条属性、法宝栏(冷却/耐久)、状态标签、高度、锁定与神识标记、对白、横幅、喊话、功法面板 |
| `GameAudio.cs` | 程序化音效(参数镜像网页 sfx)、五声音阶 BGM(OnAudioFilterRead, 音量 .16)、配音 UnityWebRequestMultimedia |
| `Fx.cs` / `GameEvents.cs` | 飘字(TextMesh 池)、粒子迸发; `SimEvents` 实现(并可记录为网络事件) |
| `DevPanel.cs` | F2 开发面板: Tuning 表(Get/Set)、JSON 覆盖(ApplyJson)、无敌、跳转演武场; 持久化 `qy_dev_tune` |

## 坐标约定
Core 沿用 three.js 右手系, Unity 为左手系: 映射 `Unity=(x, y, -z)` (`U.V` / `U.C`), 这样 D 键与屏幕右侧一致; 朝向 yaw 用 `U.YawRot`。

## 键位 (同网页)
WASD 移动 · Space 跳/再按腾空/飞行上升 · C 降 · Shift 遁 · F 腾云开关 · 鼠标视角(点击锁定光标, Esc 释放) · 左键点按发剑 / 按住 ≥0.3s 御剑(滚轮调速, 右键收剑, 御剑中鼠标转向) · 右键 近身斩/随身剑 · 中键 锁定 · Q 玉盾 · Z 黑煞真气 · E 乾坤梭 · R 剑气 · X 聚云 · 1 破雾 · 2 破雾掌 · 3(按住) 法力转真气 · G 神识 · V 第一人称 · B 功法面板 · F2 开发面板 · 9 BGM 开关 · J/K 同网页备用键 · 方向键转镜头 · 城内 E 交谈 · 死亡后 R 重来。演武场附加: M 聚云诀+1, `,` 观微诀+1, N 青云+1, T 切换境界, O 云海群战。

## 联机
标题「联机」→ `NetBootstrap.EnsureRuntime(GameNetBridge)` 并显示 LobbyView。房间/3v3 由 Net 层 RoomView 提供。
- 房主持有真实 Sim; 本机玩家也走输入帧路径(PlayerControl 在联机时通过 `OnAct` 排队动作, 由 `ClientSampleInput` 转为 `InputFrameMsg`, `ServerApplyInput` 在房主上还原为 Sim 调用)。
- 客人持有"镜像 Sim"(不步进, 仅作容器): `ClientRender` 把插值帧写入镜像 Actor/Weapon/Mist, 再由同一套 `WorldView` 渲染。武器 id = 角色 id*16 + 规范槽位(飞剑/控水珠/破雾/剑气/破雾掌), 快照只含飞行/召回/击落中的武器。
- 动作编码: Sword=J, Wave, Blink, Mist(Arg0 聚云/1 破雾/2 破雾掌), CloudCast(Arg0 起跳/1 F), Jade/Qi(Arg1 按下/0 松开), CtlStart(Arg1/0 左键按下/松开), CtlEnd(滚轮±1), Melee(Arg1 神识, 2 锁定, 10/11 右键, 12/13 K)。
- 3v3: `OnTeamMatchStart` + `ServerSpawnFighter`(境界/法宝/功法转 Core ActorSpec, AI 用 `PlannedActor.Skill/Sense`)、`ServerQueryTeamStatus`、`ServerCollectResults`、复活(次数/3 秒延迟)、`ClientSpectate`(相机跟随队友)。

## 已知限制 / 未做
- 全部在 Unity 之外只做了编译验证(`C:\QingyunUnity\GameCompileCheck`, `dotnet build -p:WithEditor=1`), 运行时行为(材质显示、字体、IMGUI 布局、联机)**未在编辑器内试玩**。
- 友军伤害(`FriendlyFire`)Core 未实现; 神识 `Assist` 在 Core 里是全局开关, 多真人共用; `SenseLimit=1` 仅禁用 G 键。
- 客人没有本地预测(`ClientPredict` 为空), 操作有一个往返延迟的手感。
- 3v3 击杀归属为"最近敌人"近似; 伤害统计用气血损失近似。
- 美术全是基本体占位; 无 Cinemachine; 无 VRM。城内无碰撞物(只有圆形边界与出口光柱); 2D 地图为简化 IMGUI 绘制(非水墨位图)。
- 标题页暂不响应 F2。
