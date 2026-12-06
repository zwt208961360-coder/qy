---
name: qingyun-dev
description: 青云(QingyunUnity)项目的开发规矩。改玩法、数值、平衡、关卡、AI、画面，或给子代理写任务说明之前先读。
---

# 青云开发规矩

## 数值与平衡

**同境界白板一致(硬规矩)。** 同一境界、同一小境界的角色，不带心法和法宝时的基础属性必须相同：伤害、气血、法力、护体真气、速度。玩家、友军、敌人、任何章节、试剑塔都一样，只由 `T.REALMS` / `T.STAGES` 决定(`Sim.CalcStats`)。

- 不许用章节专属或敌我专属的隐藏系数改修士的伤害或血量(例如"本章主角受伤减半""敌方小队血量 ×0.33""某层某派血量系数表")。
- 关卡难度只能来自设定里存在的东西：境界与小境界、心法层数、法宝与装备、人数与编成、友军(含凡人军队)、AI 水平、地形与阵法、目标与时限。
- 对白、设定文档里写的境界必须和代码里的境界一致。想让敌人弱，就真的降境界并改台词，不要挂着"结丹"的名字用筑基的数值。
- 凡人士兵、妖兽、阵眼、建筑不是修士，数值可以单独设，但同一兵种在各处要一致。
- 目标是每关 AI 代打胜率约五成(`PlayerProxy`，见 `CoreTests/Tests/*BalanceTests.cs`)。达不到时改上面列的东西，而不是加系数。
- 发现旧代码违反这条，报告出来并改掉，不要沿用。
- 不要靠血量拖时间来做难度(阵眼、建筑、Boss 的大血条、目标物护罩都算)。关卡的长度和压力要来自敌人本身够强、够主动；目标物摸到了就该很快打掉。
- 每关都要有真实的失败条件：玩家站着不动，敌方必须能赢(杀掉主角或完成自己的目标)。给这一点写测试。策划 2026-12-06 定：主角什么都不干时胜率在 10% 以下就可以，不要求局局都输；测试按多个种子量站桩胜率，断言低于 10%(例如 20 个种子最多赢 1 局)。
- 每关都要写明双方战术(攻方怎么打、守方怎么守、凡人军队各干什么)，写在该关的设定文档里；AI 和凡人军队按战术行动。大战场双方凡人军队都是百人级。
- 打包给用户玩：`touch cmd/build.flag`(Unity 空闲时自动打到 `Build/Qingyun/Qingyun.exe`，结果写 `cmd/build.txt`)。

## 工程约定

- 核心模拟是纯 C#(`UnityProject/Assets/_Qingyun/Core`，`Sim` 是跨 `Sim.*.cs` 的 partial 类，AI 在 `AiBrain*.cs`)；Unity 画面在 `Game/`。
- 测试：`cd CoreTests && dotnet test --filter <名字>`。量平衡前用 `dotnet build --no-incremental`，否则可能测到旧 dll。
- Unity 截图工具同一时间只能一个人用：`mkdir cmd/.lock` 占用，用完 `rmdir`。运行 `bash cmd/run.sh '[...]'`，命令表在 `Game/AutoShot.cs`。
- 画面效果(天空、雾、草、水、落花、特效)先在网页调试台 `Tools/WebLab` 调好，再把着色器移植到 `Resources/Shaders`；噪声与雾的公式两边保持逐行一致(`QYAtmo.hlsl`)。
- 改已有文件用 Edit，不要用脚本整文件重写(文件是 CRLF)。新 `.cs` 要带 `.meta`。
- 只有主会话提交；子代理不提交、不 stash、不 checkout。用户没要求就不 push。
- 不要提交：`Music/`、`OpenNPC-Local/`、`Resources/Audio/Bgm/*.mp3`、`cmd/` 下的临时文件、`Tools/Blender/chars/out/`、`ProjectSettings` 里不是自己改的内容。
