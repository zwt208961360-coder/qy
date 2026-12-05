# 远程接力说明(2026-12-04)

## 〇、第二台电脑(Windows 10,`E:\wentao\qy`)的进度记录

断了就从这里接着做。每做完一项在这里改一行。

- **环境**:没有系统级 .NET。借用 Unity 自带的 .NET 8 SDK:在 `CoreTests` 目录里 `bash qydotnet.sh build --no-incremental`、`bash qydotnet.sh test --no-build`(脚本顺带把临时目录指到 `obj/tmp`,否则平衡测试写 `%TEMP%` 会被拒)。
- **`CoreTests.csproj` 不在仓库里**(`.gitignore` 排除了 `*.csproj`)。本机已重建:net8.0、LangVersion 9、xunit 2.6.6、Newtonsoft.Json 13.0.3,编译 `..\UnityProject\Assets\_Qingyun\Core\**\*.cs` 和 `Tests\**\*.cs`。换电脑要再建一次。
- Python 3.14 + numpy 可用;没有 Blender(`build.py` 的纯 Python 路径可用,`--fbx` 不可用)。Unity 6000.6.11f1 已装。
- 这台电脑上另有一份旧拷贝 `E:\wentao\青云电脑\qy-main`(用户自己开着 Unity),不要动它。
- 基线(`c2662a2`):280 个测试,失败 4 个,和第一节列的一致。
- **任务 D 现状**:台词改写和提示缩短上一轮已经做完(明细在 `cmd/keep/text_changes.md`)。本机只做了它第 4 节列的收尾:删重复提示、操作提示只出现一次。
- **A、B、D 已做完并本地提交(2026-12-05)**,全量测试 283 个通过 282 个,唯一失败是缺配音的老问题。没有 push。
- **时限 2 分钟 / 6 分钟改的是正道第三章**(用户说明;第三节 A 里写的 `Sim.Evil3.cs` 是错的):`Sim.Formation.cs` 的 `BreakthroughDelay` 180→120、`YuanyingDelay` 600→360。
- **原始编成下各关实测胜率(AI 代打 .7,每关量一次,等用户决定哪关要调)**:
  - 进了 40%–60%:正一 45% / 40%、正二 55%、邪一 约 40%(带一只筑基初期的鸟)、试剑塔 1–11 层 41%–56%。
  - 没进:正五驰援 38%、**正三 13%**(改成 2/6 分钟之前是 45%)、**正六观星楼 5%**、**邪二心灯庙 11%**、**邪三洞府 3%**(撤掉结丹鸦、追兵改回结丹后墨寒打不过顾长风)、**试剑塔 12 层 13%**。
  - 明细在 `Docs/BALANCE_REPORT.md` 7.3 节。
- D 这次没有改任何台词(JSON 没动),只删/缩了代码里的重复提示,配音不受影响。
- **山门已重做并移植进 Unity(2026-12-05)**:设计在网页调试台(`Tools/WebLab/shanmen.html` + `shanmen.js`,纯代码建模 → 浏览器看效果 → 移植 Unity),Unity 侧是 `Game/ShanmenModel.cs`(逐函数对应 shanmen.js)+ `Resources/Shaders/QYSurf.shader`(qySurf 逐行移植)+ `QYShanmenSea/Mist.shader`。石台上不再长草;半径 44 米圆台、八根柱的碰撞位置、出生点、出口都没变。改设计时先改 shanmen.js 再同步 C#/HLSL。
  - 网页服务:`python Tools/WebLab/server.py 8765`,页面 `http://127.0.0.1:8765/shanmen.html`,控制台 `LAB.view('a')`、`LAB.shot('名字')` 存图到 `Tools/WebLab/shots/`(参考图 s8a/s8c/s8d/s8h)。
  - Unity 截图:`bash cmd/run.sh '["town plaza","webcam 0 1.7 20 0 12 -63.6 46","wait 3","shot p1"]'`(`webcam` 用网页坐标摆机位)。
  - 还差:Unity 没有 AO(檐下、墙脚接触暗影弱)、暗部比网页亮、整体对比低一些、天空云少、没开 MSAA 细栏杆闪;新版没有浮岛。
- **2026-12-05 晚的状态(断了从这里接)**:
  - 已完成并推送到 main:队友指令 Enter 快捷键;观星楼去阵法 + 楼体分部件耐久 + 禁军自己跟上(梯子还是抽象的);任务 C(凡人建模、挥剑);山门第 9 轮同步进 Unity;法宝自行锁定距离翻倍、御剑改为伤害 ×1.5;世界观总纲 `SETTINGS_世界观·青云界.md` 和门派谱 `SETTINGS_门派谱.md`。
  - **射程翻倍带出 5 个测试失败,还没修**:驰援站桩 12 局里 3 局同门自己破阵、邪五站桩不再必输、灵光寺守方离岗 47 米、`WuduAdvTests` 破雾射程旧数值、驰援胜率 55% 超出旧区间。修法:只动守方 AI 的应对距离和测试,不把射程改回去、不增减人。
  - **观星楼样板已做完(2026-12-05 夜,工作区未提交)**:流水线说明在 `Docs/BUILD_KIT.md`(下一座建筑照着做);Core 的 `GuanxingPlan.Build()` → `BuildExport.GuanxingJson()` → `Tools/WebLab/data/guanxing.json` → 网页 `guanxing.html/js` + 构件库 `kit.js`(山门 `shanmen.js` 已改为引用它,截图与拆分前一致)→ Unity `Game/BuildKit.cs` + `GuanxingModel.cs`;276 个可破坏部件合并成 23 个网格,打坏哪件由 `GuanxingParts` 改「已毁部件表」隐去并露出残骸。禁军上楼改成实体转角木梯(`GuanxingPlan.StairBoxes/StairPath`、`Sim.Guanxing.cs` 的 `GxAllyClimb`),木梯可破坏、坏了攀索兜底。对比图 `Tools/WebLab/shots/gx_cmp_*.jpg`(左网页右 Unity)。还差的见 `BUILD_KIT.md` 之外的汇报:Unity 无 AO、天空云与网页不同、远景仍是旧皇城布景、楼内无真实灯光。以下这条是做之前写的:
  - **观星楼第二轮打磨(2026-12-05,工作区未提交)**:门背后的「横杠」查明是第一轮建的三根深色穿带 + 一根悬在半高的门闩,已改成五道同漆穿带 + 齐胸高搭在铁闩架里的横闩;山门影子方向已修(`ShanmenDay` 把 `RenderSettings.sun` 指到 `Scenery.Sun`);构件库加了接触暗影 `setAO`、灯光 `setLamps`、城砖 17 / 墁地 18 / 风化的抹灰与筒瓦、远山 `peak`;观星楼的远景(坊市、远山)改用构件库建,不再调 `CityScene.BuildBackdrop`;残骸按部件类型出。办法都写进了 `Docs/BUILD_KIT.md` 的「打磨一座建筑」一节,下一步细化所有关卡的地面和山照它做。打包版已验证(观星楼、部件显隐、山门)。对比图 `Tools/WebLab/shots/gx2_*.jpg`。
  - **(旧)进行中、没做完**:观星楼样板(「Core 部件清单 → 网页按真实构造建模 → 移植 Unity、打坏哪块隐藏哪块」的流水线 + 两边共用的建筑构件库 `Tools/WebLab/kit.js` / `Game/BuildKit.cs` + 实体楼梯 + `Docs/BUILD_KIT.md`)。半成品快照推在远端分支 `wip/guanxing-kit`(可能编译不过,只作备份);做完后再照样板做皇城、灵光寺、古修洞府、废城。
  - 等用户定:观星楼胜率 17.5%、正三 13%、邪二 11%、邪三 3%、塔 12 层 13% 要不要调;门派谱里的名字和旧地。
- **2026-12-05 用户新提的一批要求(逐项做,做完一项推一次)**:
  1. 邪道第五关皇城:远空斗法的元婴改成 5 位(3 魔 2 正),时不时有余波传到战场。
  2. 所有关卡的地面太粗糙,山也是——要细化(用山门/观星楼那套构件库和材质)。
  3. 不同的剧情线先不要出现同样的人名。
  4. 正道第五章驰援的飞舟要大一点,舟上要有战斗器械。
  5. 不同人物的衣物、法宝别太同质化。
  6. 人物跑步时有穿模,要修。
  7. 现有门派多设计几种法宝,贴合背景;**方案先给用户看,不要直接做**。
  8. 所有关卡默认全开放。
  9. 每次更新都要上传 GitHub。
  10. 先打磨观星楼,再铺开别的建筑。
  11. 平衡:风雨楼气血不变,幽冥刺伤害稍微提高;雾都雾内回法力降低(2.2→1.4);心灯庙 AI 不再站到队友前面挡。
  12. 修山门的影子方向。
  13. 剧情里不叫「魔道」,那一边是各有特色的「民主门派」。
- 任务 C(凡人建模与挥剑)已完成(见上)。
- Unity 图形界面启动时会弹「不要以管理员运行」的警告框(这台机器是内置管理员账户,选「以普通用户重启」会原样弹回),用户已同意点「Ignore Warning」。提交时排除 `ProjectSettings/*` 和 `UniversalRenderPipelineGlobalSettings.asset` 的改动(编辑器自己写的)。

这份文档给在另一台电脑上接手的会话看。先读 `.claude/skills/qingyun-dev/SKILL.md`(项目规矩),再读这里。

### 断点(2026-12-05 再次撞用量上限时)
- main 已推送到「观星楼第二轮打磨、城门横杠、山门影子」(2a4412b)以及之前的全部内容。
- **工作区里有没提交的半成品**,快照推在远端分支 `wip/snapshot`(可能编译不过,只作备份):
  - 皇城(邪五):五位元婴与余波**已做完并自测通过**(`Sim.Evil5.Sky.cs`、`Game/Evil5Sky.cs`、城门横杠修在 `TownKit.Parts.cs`),但和另两块(凡人军团 `Sim.Mortal.cs`/`Sim.Evil5.Army.cs`/`CityCrowd.cs`、骑妖禽 `Sim.Evil5.Riders.cs`/`CityRiders.cs`)共用 `Sim.Evil5.cs`,那两块没做完,所以整体没提交。三块合齐后要统一量一次胜率。余波伤害对墨寒偏高(拳罡 72,墨寒气血 112),等用户定。
  - 跑步穿模 + 随身剑第一视角:在做。
  - 背包、改键、删底部控制行:在做。
  - 天空统一、驰援飞舟加大加器械、锁龙涧地面与山:在做。
- **在独立 worktree 里、没合进来的**:飞剑寻路与御剑锁定(`.claude/worktrees/` 下,做完会有一个提交,拣进 main 即可)。
- **还没开始**:新法宝实现(方案见 `DESIGN_新法宝方案.md` 开头的策划修改;等飞剑寻路合入后再开)、其余各关地面与山、凡人兵受光与新场景对齐。
- 等用户定:新法宝先做哪几件;风雨楼演武场 15%、心灯庙结丹偏强;邪四改名后与正四「同一场围猎」的关联变弱。

## 一、仓库现状

- 这次提交是**进行中快照**:四个任务做到一半被中断(见第三节),代码能编译,但有测试失败。
- 核心测试:`cd CoreTests && dotnet build --no-incremental && dotnet test`。提交时 280 个里 276 通过,4 个失败:
  - `DataTests.Every_line_has_audio_file_with_matching_hash`:老问题,16 条台词缺配音,不用管。
  - `TowerTests.Original_lineups_same_for_every_sect`、`TempleRaidBalanceTests.Defenders_hold_near_the_temple_core`、`GuanxingBalanceTests.Proxy_hero_win_rate_is_about_even`:都是「恢复原始编成」做到一半留下的,做完任务 A 应当消失。
- Unity 侧(`UnityProject/Assets/_Qingyun/Game`)在提交时**没有重新验证编译**:「凡人建模与挥剑」做到一半。接手后第一件事是打开 Unity 看有没有编译错误。
- 没进仓库、需要时从原电脑拷:`Music/`、`OpenNPC-Local/`、`Resources/Audio/Bgm/*.mp3`、`cmd/keep/` 下的对比截图(181 MB)。

## 二、用户定下的规矩(都已写进 skill,这里是提要)

1. 同境界修士的白板气血、伤害、法力必须一致,不许挂隐藏倍率。
2. **不许为了凑胜率增减、挪动人。** 每关用用户最初设计的编成;调难度只用境界与小境界(文案同步)、心法层数、法宝、AI 水平、目标与时限。用原始编成进不了 40%–60% 就保留编成、报出实际胜率。
3. 不靠血量拖时间:阵眼、建筑、Boss 不堆血、不加护罩,摸到就该很快打掉;压力来自敌人本身强而主动。
4. 每关要有真实失败条件:玩家站着不动,敌方必须能赢,并有测试。
5. 分工:设计活用 Opus 子代理,机械活用 Sonnet 子代理,主会话只审核。**省 token**:一次最多开 1–2 个子代理;平衡不再反复磨,每关量一次胜率报给用户,由用户决定哪关要调。
6. 只有主会话提交;子代理不提交、不 stash、不 checkout。用户没说就不 push。
7. 文件是 CRLF,改已有文件用精确替换,不要整文件重写。

## 三、被中断的四个任务(按优先级)

### A. 恢复原始编成并重调(纯 C#,不需要 Unity)
用户原话:「你的难度调的太随便了，找找我让你自己调整之前的难度，别乱加减人。邪道第一章可以带一只筑基初期的鸟。」「邪道第三章时限减到2分钟，6分钟。」

- 用 `git log` / `git show <提交>:<路径>` 找出自动调平衡之前的编成。自动调平衡的提交是 `2cecde2`、`09bd160`(试剑塔平衡表部分)以及之后的全部改动;基线看 `0bf569a` 及更早,和 `Docs/SETTINGS_*` 的历史。
- 已知要撤销的「加减人」:试剑塔 6 层(守卫 2→1、雾垒 3→2)、7 层(分批到场、风雨只来 2 个)、8 层(了色降境界)、10 层雾都打 3 人、11 层(结丹 3→2)、12 层(召雾傀、主角境界);心灯庙青云弟子被删;皇宫给墨寒加的血羽鸦、追兵境界与台词改动;观星楼鸦七被挪到三层、霍蚀被改成永远不出手。
- 保留:观星楼主角带的 40 名禁军(用户要的);心灯庙「守方靠心灯固守、有守阵、5 分钟后元婴增援」的设计(用户要的)。
- 明确允许的例外:邪道第一章墨寒可带**一只筑基初期**的鸟。
- 邪道第三章(`Sim.Evil3.cs`)时限:找出这一章的两个时限,短的改 120 秒、长的改 360 秒;如果找不出明确的两个,列出来问用户,不要猜。
- 这个任务做到一半:`TowerTests` 里已加了 `Original_lineups_same_for_every_sect`,`Sim.Tower.cs` 等文件改到一半。先 `git diff HEAD~1` 之外再读一遍当前文件,确认哪些已恢复。

### B. 驰援重做(正道第五章,纯 C#)
用户原话:「驰援，守阵邪修太弱。阵眼别有护罩，邪修强一些。我什么都不干邪修都赢不了。阵眼血量少一点。你不要通过血量拖时间来设计。」

- 文件:`Core/Sim/Sim.Rescue.cs`、`Rescue.Tune.cs`、`CoreTests/Tests/Rescue*Tests.cs`、`Docs/SETTINGS_正道第五章·驰援.md`。
- 去掉阵眼护罩(`EYE_GUARD_K` 一类);阵眼血量大幅降低;守阵邪修靠境界、心法、法宝、AI 和主动拦截变强,不增减人数。
- 加测试:主角站着不动,每个种子邪修都赢。

### C. 凡人建模 + 随身剑挥剑动作(需要 Unity 和 Python/Blender 管线)
用户原话:「凡人现在没有建模。」「随身剑打人要有挥剑动作。同样的挥剑动作可以配给凡人。」

- 已有半成品:`Tools/Blender/chars/defs/m_*.py`(士兵、弓手、校尉、马、平民)、`w_*.py`(弓、箭、刀、枪、盾)、`qy/mortal.py`。生成命令 `python Tools/Blender/chars/build.py all --noview`。
- 还要做:把模型接进 `Game/GuanxingView.cs`(观星楼)、`Game/CitySkirmish.cs` + `QYCrowd.shader`(皇城);先查清用户在 exe 包里为什么看不到凡人(可能是打包后实例化着色器变体被剔除)。
- 挥剑:`MeleeHitActor`(`Sim.Combat.cs`)命中时在 `Game/Views.cs` 的 `UpdatePose` 里加预备、挥弧、收招,刀过目标的时刻对齐伤害结算;手部目标用 `BodyPt/BodyDir`(跟随前倾的身体)。凡人剑兵复用同一动作。
- 只改画面侧,不动 Core 的玩法和时序。

### D. 剧情文本去 AI 味 + 精简提示
用户原话:「一些很ai味道的剧情文本改一改。提示不需要那么多。」

- 台词在 `Assets/_Qingyun/Data/*.json`,`StreamingAssets/Data/` 下有逐字节相同的副本,两边必须一致。
- 配音按台词文字的哈希对应,改一句废一句。只改确实需要改的,改动过的有配音台词记到 `cmd/keep/text_changes.md`。
- 提示:每个操作提示只在第一次用得上时出现一次,每阶段留一行目标,其余删掉或缩短;时限、隐藏失败条件这类信息不能删。

## 四、用户提了还没动的事

- **青云山门**(`Game/ShanmenDay.cs`、`MeadowKit.cs`、`EnvPolish.cs` 的 plaza 分支):用户不满意:「山门石头地面长一堆草你觉得合适吗？旁边山上可以长。这石头地面也太难看了，你在网页迭代的画面咋了。」要改:石板平台上不长草,草长到旁边的山和浮岛上;石板地面本身要重做材质(现在有一大片没有砖缝的纯蓝平面);整体画面要达到网页调试台 `Tools/WebLab`(参考图 `Tools/WebLab/shots/d1–d3.jpg`)的水平。山门被改成了白天,用户还没表态是否保留。
- **AI 打架智能补丁** `cmd/keep/ai_iter.patch`:沙盒里做好的五项 AI 决策改进(法力不够不合剑、饿蓝关神识、低蓝落地回蓝、绕门落地步行、优先收残血)。**没有应用**,用户还没说要不要。应用后各关胜率会变。
- **配音**:16 条旧台词和第五、六章、邪道第五章的全部新台词没有配音。见 `Docs/HANDOFF_音频与配音.md`。

## 五、已完成、在本次提交里的东西

- 废城画面攻坚(阴影、灯笼点光、高度雾、云、余烬):`QYAtmo.hlsl`、`QYToon.shader`、`QYSky.shader`、`EnvPolish.cs`。
- 网页调试台 `Tools/WebLab` 与草地展示场景(AutoShot 命令 `meadow`)。
- 新章节:正道第五章驰援、第六章观星楼(带禁军)、邪道第五章皇城、心灯庙重做;所有修士隐藏倍率已删。
- 人物:前飞时剑指不再戳进后脑;第三人称手换成圆润的精细手,新增握剑、握拳手型。
- 顿帧:只有玩家自己的法宝相撞或玩家自己斩落飞剑时才顿帧,旁人对拼不卡。
- 打包:Unity 空闲时 `touch cmd/build.flag`,输出 `Build/Qingyun/Qingyun.exe`,结果写 `cmd/build.txt`。
- Unity 截图工具:`mkdir cmd/.lock` 占用,`bash cmd/run.sh '[...]'`,用完 `rmdir cmd/.lock`;命令表在 `Game/AutoShot.cs`。
