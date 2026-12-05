# 建筑流水线:分部件耐久 + 场景建模(样板 = 观星楼)

重要建筑(观星楼已做;皇城、灵光寺、古修洞府、废城照此做)都走同一条线:

```
Core 部件清单 ──导出──▶ JSON ──▶ 网页建模(kit.js + 场景.js) ──逐函数移植──▶ Unity(BuildKit.cs + 场景Model.cs)
   (唯一的事实来源)                 浏览器里看效果、反复改                    直接读 Core 清单生成, 不经 JSON
        │                                                                          │
        └── 碰撞、耐久、打坏后的瓦砾盒 ◀──────── 部件 id 一一对应 ────────▶ 画面: 打坏哪件, 哪件消失、换成残骸
```

原则只有一条:**画面不另写一份几何**。部件在哪、多大、第几层、多少耐久,都只写在 Core 的 `XxxPlan.Build()` 里;网页和 Unity 逐件读它建模。

## 文件对照

| 作用 | 网页(先做) | Unity(后移植) |
|---|---|---|
| 构件库(通用) | `Tools/WebLab/kit.js` | `Game/BuildKit.cs` + `Resources/Shaders/QYSurf.shader` |
| 山门 | `shanmen.js` | `Game/ShanmenModel.cs` |
| 观星楼 | `guanxing.js`(读 `data/guanxing.json`) | `Game/GuanxingModel.cs`(读 `GuanxingPlan.Build()`)、`GuanxingScene.cs`(场景与黄昏天光)、`GuanxingParts.cs`(显隐) |
| 部件清单 | `Tools/WebLab/data/guanxing.json` | `Core/World/GuanxingPlan.cs` |
| 导出器 | — | `Core/World/BuildExport.cs` + `CoreTests/Tests/BuildExportTests.cs` |

构件库里有什么(两边同名):`put/box/cyl/lathe/ball/limb/torus/frust/panel/bar/tube`(几何)、`placed/scaled`(局部坐标)、`part(id, ruin)`(部件归属)、
`hipRoof/roofAt/eave/dougong/dougongLine/balustrade/lantern`(营造)、`surfMat` 与材质种类 0–16(花纹只依赖世界坐标或米制 uv)、天空/雾/主光/后期、`LAB` 调试接口。

## 下一座建筑照做的步骤

1. **Core 里切部件**(`Core/World/XxxPlan.cs`)。每个可破坏部件一个 `Structure`:唯一 `Id`、名字带类型前缀(`院墙·南西·3`、`楼墙·2层南·墩1`)、碰撞盒 = 真实位置尺寸、耐久。
   - 一件 ≤ 约 10 米;切缝放在构造上本来就有缝的地方(开间、窗边、层间)。附着物不单独成件——它跟着所属部件走(见第 4 步)。
   - 耐久常数集中在文件顶部一处,设定文档里列表。不靠血量拖时间(结丹几剑到十来剑)。
   - 不可破坏的(楼板、台面、台沿)`Indestructible = true`,它们不占部件序号。
   - 凡人要走的路必须是实体:楼梯 = 一级一个薄盒子(级高 ≤ `Sim.StepUp` 0.6 米,建议 0.25),上层楼板在梯段上方留洞。观星楼的做法见 `GuanxingPlan.StairBoxes/StairPath`。
   - 注意 `Structure.SetDestroyedBox()`:任何部件打坏后都在**地面**留一个占地 84%、高 1.2 米的瓦砾盒(楼上的部件也是)。残骸的画法要与它对上(见第 4 步)。
2. **导出**:在 `BuildExport.cs` 里仿 `GuanxingJson()` 写一个 `XxxJson()`(通用的 `Structures()` 已经把每件的 id / kind / name / 位置 / 耐久 / 所在层 / 盒子都写出来,你只需补本场景的平面常数),在 `BuildExportTests.cs` 加一条 `Check("xxx.json", …)`。
   - 导出:`cd CoreTests && QY_EXPORT=1 bash qydotnet.sh test --no-build --filter "FullyQualifiedName~BuildExport"`。
   - 平时这条测试校验 JSON 没过期:改了部件清单忘了重新导出,测试会红。
3. **网页建模**:新建 `xxx.html`(抄 `guanxing.html`)和 `xxx.js`。`import … from './kit.js'`,`fetch('data/xxx.json')`,然后:
   - `setU({...})` 定天光(与山门同一套大气/光照/后期,只换参数);材质表 `M = { 键: surfMat(种类, 底色, {blk, bump, emit}) }`。
   - 每类部件写一个函数(`courtWall(s)`、`towerWall(s)`、`pillar(s)`…),**只用构件库的函数拼**,尺寸全部取自 `s.boxes` 与平面常数。先查真实做法再动手(这东西现实里干什么、怎么搭起来),写在文件头。
   - 主循环逐件:`part(s.solid ? -1 : s.id); 建模(s); part(s.id, true); ruin(s, [...])`。
   - 看图迭代:`python Tools/WebLab/server.py 8765`,打开 `http://127.0.0.1:8765/xxx.html`,控制台 `LAB.view('a')`、`await LAB.shot('名字')`(存到 `shots/`)、`LAB.break('院墙·南西')`、`LAB.restore()`。
   - 行尾注释后面不要再跟语句;标签页在后台时画面可能不绘制(截图发黑先查这个)。
4. **附着物跟着部件走**:在 `part(s.id)` 与下一次 `part(...)` 之间 `put` 的一切都属于这件部件。观星楼的例子:一段墙头上的腰檐(瓦面、围脊、檐椽、额枋、斗拱、檐柱)都在 `towerWall(s)` 里跟着那段墙一起建;院墙的垛口、压面石跟着那段院墙;柱础、替木、灯跟着柱。
   所以腰檐不能做成绕楼一整圈,要按墙段一段段出(`eave()` 的 `ea/eb` 标出哪一端是转角,转角的戗脊归其中一面的墙段)。
   - 残骸 `ruin(s, 材质键…)`:一层的部件画成 Core 那个瓦砾盒的样子(占地 84%、高约 1.2 米的一堆);楼上的画成落在本层楼板内侧的碎块(纯外观)。用 `reseed(1000 + s.id)` 取随机数,两边形状才一样。
5. **移植 Unity**:新建 `Game/XxxModel.cs`,`using static Qingyun.Game.BuildKit;`,把 `xxx.js` 逐函数抄成 C#(函数名、参数、数值照搬;JS 的 `Math.round` 用 `JsRound`,带小数步长的 `for` 用 `double` 做循环变量,`rnd()` 的调用顺序保持一致)。
   - 搭建:`Begin(7)` → 逐件 `SetPart(序号)` / `SetPart(序号, true)` → `End("xxx_", out nv, true)`(第三个参数 `true`:所有网格都带 uv1,**没有部件的网格也要带**,否则着色器读到未定义值,顶点会乱塌)。部件序号从 1 起,0 留给不可破坏的东西;`id → 序号` 存一张表给显隐用。
   - 材质:`SurfMat("xxx_" + 键, MatDef, parts: true)`。新花纹先在 `kit.js` 的 `qySurf` 里加一个种类号,再把同一段逐行抄进 `QYSurf.shader`。
   - 场景:仿 `GuanxingScene.Build()` 挂模型 + 一个显隐组件(仿 `GuanxingParts`,二十行)。天光仿 `GuanxingScene.Dusk()`,由 `EnvPolish.Apply` 里本场景的 `case` 调用(在全局复位之后),并把 `RenderSettings.sun` 指到 `Scenery.Sun`(否则投影用的是编辑器场景里那盏正午的 "Directional Light")。
   - 首次进场景着色器在后台编译,头几秒是青色,截图多等几秒。
6. **核对**:同机位截图逐项比(`webcam x y z tx ty tz fov` 用的就是网页坐标),`gxbreak 名字前缀` 之类的指令打坏几件,看两边残骸是否一致;`perf` 量帧时间。

## 部件显隐是怎么做的(为什么不是一件一个物体)

- 观星楼有 276 个可破坏部件、约 40 万顶点。一件一个 GameObject = 每件按材质拆开后上千个绘制批次,还要各进 4 级阴影。
- 现在的做法:**按材质合并**成 23 个网格;每个顶点的 `uv1 = (部件序号, 是否残骸)`;`BuildKit.PartTable` 管一张 1024×1 的 R8 贴图(全局 `_QYPartTex`),第 n 个像素 = 第 n 件是否已毁;
  `QYSurf` 的顶点着色器(三个通道:正面、投影、深度)取这一格——已毁部件的几何塌缩成一个点,不出片元也不投影;残骸反过来,只在已毁时出现。
- 好处:批次数恒等于材质数,与部件数、打坏了多少件无关;打坏一件只改一个字节,不重建网格、不产生 GC、不建不毁物体。重来时 Core 复原部件,画面跟着复原。
- 代价:顶点着色器多取一次贴图;已毁部件的顶点仍然过一遍顶点阶段;整个网格不能按部件做视锥剔除(楼始终在画面里,无所谓)。部件数上限 1023(不够就把贴图加宽)。
- 网页上不走这条路(合并后重新 `finish()` 即可,调试台不在乎这点开销),但 `part()/ruin` 的语义两边一样。
- 实测(2560×1440,编辑器内,观星楼开战后 67 黑甲 + 40 禁军):约 150 帧/秒,p50 6.4 毫秒,p95 7.3 毫秒。

## 观星楼的几点经验

- 玩法尺寸一律以 Core 为准,画面只在碰撞盒外面"加肉"(下碱、檐、垛口),不改盒子。门洞比额枋高,就让额枋斗拱在门洞处断开,不去动门。
- 站位(`Posts()`)会和新加的实体(楼梯、梯井口)抢地方:先把各层站位列出来再定位置。观星楼的木梯贴西南角两段实墙墩走(第一跑贴西墙、第二跑贴南墙),不挡窗、不占站位。
- 凡人没有互相推挤,一群人走同一条窄路会叠成一团:梯上分两路、按间隔放人(`GxTune.AllyStairGap`),梯脚旁各自有候场位,上去后从梯口散开。
- 楼梯这类路要有兜底:掉下去回梯脚重走;一段路超时直接算走到;楼梯被打坏改攀索。每条都有测试(`GuanxingTests` 的 `Stairs_…`、`Allies_walk_up…`、`Broken_stairs…`)。
