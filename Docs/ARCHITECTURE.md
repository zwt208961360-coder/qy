# 青云试剑 · Unity 版架构 (所有 U 智能体共读)

## 背景
网页原型(`C:\QingyunUnity\WebPrototype`, 入口 src/game.js ~2300 行, 另有 journey.js/world*.js/rig.js/fabao_models.js/style.js/net.js...)已经验证了玩法与数值。Unity 版以它为**设计与数值的唯一来源**: 数值、规则、剧情、对白、配音哈希、地点、流程都要一一对应移植。网页端设计说明见 Docs/DESIGN_journey.md(开放世界流程)与 DESIGN_net.md(联机设计, 思路可沿用, 传输换成 Netcode for GameObjects)。

## 技术选型
- Unity 6 LTS (6000.x), URP, C#, 新 Input System, Cinemachine, TextMeshPro(ugui 包内)。
- 联机: Netcode for GameObjects (NGO) + Unity Transport; 服务器权威 (房主=Host: 同时是服务器与客户端)。直连 IP:端口(局域网/VPN/端口映射)为默认; Unity Relay/Lobby(UGS)作为可选(需要账号, 先留接口)。
- VRM 角色: UniVRM 1.0 (`https://github.com/vrm-c/UniVRM.git?path=/Assets/VRM10#v0.128.3` 之类, 以 Packages/manifest.json 为准); 画风: lilToon 或 Unity Toon Shader (卡通着色+描边)。
- 我(Claude)不能运行 Unity 编辑器, 所以: **玩法逻辑做成纯 C# 库(无 UnityEngine 依赖)并用 `dotnet test` 在本机验证**; Unity 层只做薄的 MonoBehaviour 外壳。Unity 层代码必须写得保守(不依赖运行时反射/编辑器操作), 并附 `Docs/UNITY_SETUP.md` 步骤。

## 目录
```
C:\QingyunUnity
  WebPrototype\         网页原型(参考, 只读)
  Docs\                 文档
  UnityProject\         Unity 工程(用户用 Unity Hub 打开此文件夹)
    Packages\manifest.json
    ProjectSettings\ProjectVersion.txt
    Assets\_Qingyun\
      Core\             纯 C# (asmdef: Qingyun.Core, noEngineReferences=true)  规则/数值/AI 决策/数据模型/事件
      Data\             JSON 数据(StreamingAssets 副本)、ScriptableObject 定义
      Game\             MonoBehaviour: 角色/法宝/飞行/镜头/输入/特效 (asmdef: Qingyun.Game)
      Net\              NGO 联机 (asmdef: Qingyun.Net)
      UI\               HUD/对话框/地图/大厅 (asmdef: Qingyun.UI)
      Editor\           编辑器脚本: 一键生成场景/预制体/材质 (asmdef: Qingyun.Editor, Editor only)
    Tests\              (可选) EditMode 测试
  CoreTests\            dotnet 测试工程(引用 Core 源码文件), 用 `dotnet test` 本机运行
```
Core 的源码放在 `Assets\_Qingyun\Core`, CoreTests 工程用 `<Compile Include="..\UnityProject\Assets\_Qingyun\Core\**\*.cs" />` 引用同一份源码。目标框架 netstandard2.1 / net8(测试)。Core 内不得使用 UnityEngine; 向量用自带的 `Vec3` struct(float x,y,z + 常用运算), 数学用 System.MathF。

## Core 必须覆盖(对应网页 game.js 的纯规则部分)
1. 数值: REALMS(凡人/筑基/结丹/元婴/阳神: pow=1, spd, ling, hp, qi, fly), STAGES(1/1.04/1.08/1.12), calcStats, 功法(GONGFA: 青云心法/青云锻体诀/观微诀/聚云诀/雾都心法/九幽雾诀/血煞诀, 含精防附加效果 perf), 槽位 SLOTS。
2. 法宝表(FABAO: 飞剑/随身剑/玉盾/黑煞真气/乾坤梭/剑气/聚云/破雾/破雾掌/控水珠/腾云/御剑 ctrl/…), MISC 常量, 耐久模型(dmgK/spdK/costK, durTick 恢复规则, 损毁与修复), 全部数值与网页一致, 放在 `Tuning` 类里, 可被 JSON 覆盖(开发面板需求)。
3. 伤害管线: 护体真气(qi)先吸收 → 气血; 罡风(高度≥150, rate 随高度); 束缚(bind)/迟滞(recallSlow)/云散(cloudBroken)/法力枯竭(manaLock 1.5s)等状态机; 法力: 腾云一次 5、飞行不耗、回复 4%/2%/s、枯竭锁定; 真气转化 2:1 6/s。
4. 防御规则: 玉盾/黑煞稳挡无精防不伤来袭法宝; 随身剑可精防并损毁来袭法宝; 精防附加效果按功法(青云=弹刀灌注剑气, 雾都=召回迟滞, 无=击落+硬直); 近身斩规则(MELEE_* 常量); 神识(观微诀)与云雾可见性规则(canSee/senseOK/blindTo); 锁定(中键)规则。
5. AI 决策(纯函数/状态机, 输入是世界观察, 输出是"输入帧"): aiThink 的反应延迟/技能分级(林霜.9, 魇雾真人.9, 血影.7, 鬼手.65, 赵凌.75, 傀儡.1)、攻击节奏(rich 法力因子)、防御选择(pickDefense/aiDefend)、云中脱出、御剑与锁定行为、真气转化。AI 与玩家共用同一套"动作接口" `IActorActions`(fireSword/fireWave/raiseGuard/blink/castMist/meleeSlash/ctlStart/qiChannel/cloudCast...)。
6. 数据: story1_lines.json / story2_lines.json / npcs.json 的类型化加载器(用 Newtonsoft.Json: Unity 包 com.unity.nuget.newtonsoft-json; 测试里用 NuGet)。配音: 文件名 = FNV-1a(UTF-16 `说话人|台词`) 8 位十六进制 .mp3(与网页相同), 放 StreamingAssets/Audio。

## Game 层(Unity)要点
- 角色 = CharacterController 或 Rigidbody 运动学 + 自写飞行(腾云)移动; 法宝池 = 预创建对象池; 命中检测用 Physics.OverlapCapsule/SphereCast 或自写胶囊-线段(与网页碰撞盒一致: 角色胶囊 r=.38 h≈1.65; 法宝=线段/球)。
- 镜头 Cinemachine(第三人称/第一人称/御剑第一视角/锁定); 输入 Input System(WASD/鼠标/中键/滚轮/左键长按/右键/1-3/F/G/X/Z/Q/E/R 等, 键位同网页)。
- 场景: 六个地点 + 云海 + 2D 宗门地图(UI Toolkit/UGUI 画布); 初期用编辑器脚本从程序化几何/占位模型生成, 之后替换美术。
## Net 层要点
服务器权威: 客户端发输入帧(30Hz), 服务器模拟并以 NetworkVariable/自定义快照(20Hz)同步角色/法宝/云团; 事件(飘字/音效/喊话)走 RPC; 版本握手; 房主迁移不做。合作(云海群战: 房主陆沉+客人林霜)、对战(演武场)。

## 工作方式
- 所有文件写在 C:\QingyunUnity 下(只写自己负责的目录), 不要动 WebPrototype。
- 完成后给中文报告: 做了什么、`dotnet test` 结果、未验证项(Unity 内未运行)。
