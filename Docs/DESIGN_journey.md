# 青云试剑 · 开放世界整合设计 (所有 J 智能体共读)

## 目标流程
标题页按钮: **从头来过**(新增) / 继续(有存档时) / 第二章·云海 / 演武场(原样保留, 老入口不能坏)。

从头来过 → 第一章「外门选拔」(现有 STORY: 沈长老对白 → 傀儡 → 赵凌, 对白读 story1_lines.json) → 结尾与长老对话 →
**俯瞰 2D 宗门地图**(canvas, 自己绘制的水墨风俯视图; 玩家小人标记用 WASD 在宗门各处自由移动, 有山/水/建筑阻挡, 靠近地点出现“按 E 进入”)→
进入地点 = **独立 3D 场景**(每个地点单独建模, 不是同一个广场换颜色), 玩家 3D 人物步行(也可腾空? 否: 城内模式只允许步行+遁, 关闭战斗键与法力消耗 HUD), 场景里有若干 NPC 站桩, 靠近按 E 对话(对白框沿用现有 #dlg, 有配音), 走到出口光柱/拱门按 E 或到边缘返回 2D 地图 →
在问剑台(或云海渡口)与 **师姐林霜** 对话 → 对话结束进入 第二章 云海群战(现有 startChapter2 / cloudgroup) → 战后回到 2D 地图(结局对白后)。
死亡/失败: 回到上一个检查点(地图)。
存档: localStorage 键 `qy_journey_v3` {stage, site, visited, flags}; 标题有存档时多一个“继续”。

## 六个地点 (kind id 固定)
| id | 名称 | 特点 | NPC(至少) |
|---|---|---|---|
| plaza | 山门广场 | 现有试剑坪(原 'plaza'), 剑心殿/牌坊/石阶 | 守门弟子, 沈长老(章节结尾处) |
| hall | 传功殿 | 大殿内景: 梁柱、藏经阁书架、功法碑、蒲团 | 传功长老, 抄经小师弟 |
| quiet | 静心院 | 竹林小院: 竹屋、石桌、池塘小桥、石灯 | 值守师姐, 打坐师兄 |
| herb | 灵药圃 | 梯田药畦、药棚、药炉、溪流水车 | 药圃弟子, 老药农 |
| duel | 问剑台 | 悬崖高台、剑碑林、演武圈、兵器架 | 林霜师姐(关键, 触发第二章), 切磋弟子 |
| dock | 云海渡口 | 悬空木栈道、云舟、系缆桩、灯塔, 云海在脚下 | 云舟执事, 巡山弟子 |
每个场景: 自己的地形/碰撞(QY.terrainH/walkable/colliders 分发), 自己的天空/雾/光(sceneInfo.fog/bg/sun/hemi), 直径约 60~90 米可步行区, 绘制调用 ≤ 350(用 batchStatic/Instanced), 适合 2.5D 的构图: 有近景/中景/远景分层(远山剪影、云带), 固定偏高的第三人称视角友好。

## 接口约定 (务必遵守, 各 agent 才能合并)
### world.js (J2 负责)
- `QY.buildWorld(parent, kind)` 支持 kind ∈ plaza|hall|quiet|herb|duel|dock|cloud。
- 每个场景的 `QY.sceneInfo` 除现有字段外新增:
  - `town:true`(六个地点为 true, cloud 为 false)
  - `spawn:[x,z]`(玩家入口位置), `spawnYaw`
  - `exit:{x,z,r}`(出口圈, 圈内按 E 返回地图), 并在场景里造出可见出口标识(灯笼门/光柱)
  - `npcSpots:[{x,z,yaw}]`(NPC 站位, 已排除碰撞; 数量 ≥ 4)
  - `bounds:{r}` 可走半径
  - `name`
### npcs.json (J4 负责, 放 src/npcs.json, game 与 journey 读取)
```
{ "locations": { "plaza": { "title":"山门广场","enter_bark":"...", "npcs":[
   {"id":"gatekeeper","name":"守门弟子","spot":0,"look":{rig 参数: robe,trim,hair,skin,scale,female,longHair,...},
    "talk":[ {"id":"first","if":null,"lines":[["守门弟子","..."],...]}, ... ], "after":[[who,text],...]  } ]}, ... },
  "lin_shuang_call": [[who,text],...]  // 问剑台师姐对话, 结束触发第二章
  "elder_after_exam": [[who,text],...] // 第一章结束后长老对白, 结束进入 2D 地图
  "ch2_epilogue": [[who,text],...] }
```
对白风格: 修仙小说腔, 简短有味, 不要 AI 腔/说教; 每个 NPC 2~4 句, 可有 1 个小分支(用 flags 记录, 如问路/讲功法, 提供一点世界观/功法提示)。语音由 tools/gen_voice.py 生成(要让它读 npcs.json), audio/<hash>.mp3, 缺失时 voice.js 已退回系统语音。
### journey.js (J1 负责, 新文件 src/journey.js, 在 main.js 里 import 于 game.js 之后)
- 状态机 stage: menu → exam(第一章) → elder(对话) → map(2D 地图) → town(3D 地点) → ch2(第二章) → epilogue → map。
- 2D 地图: 全屏 canvas(叠在 3D 画布上), 程序绘制水墨风宗门俯视图(山脊、云带、河流、小径、六个地点的建筑图标), 玩家标记 WASD 移动、带惯性与碰撞(用位图或多边形 mask), 靠近地点高亮并提示“E 进入 · 地点名”, 已到访标记, 左上角显示当前任务提示(如“去问剑台寻林师姐”), 地图缩放/视差(云层缓慢漂移)让它有 2.5D 质感。
- 进入/离开地点的过渡(淡入淡出 + 地点名横幅)。
- 城内模式 (S.mode='town'): 玩家步行(WASD/Shift 遁, 鼠标转视角, 无战斗), 隐藏战斗 HUD(法力/技能栏/威胁标记), 显示任务提示与交互提示; NPC 靠近 3 米出现“E 交谈”, 对话用现有 #dlg 对白框+voice; NPC 站桩有轻微待机动作并面向玩家; 腾空/法宝键在城内无效。
- 与 game.js 的钩子由 J1 在 game.js 里加最小改动并导出到 `QY.game`(S, P, ACTORS, startFight, startChapter2, loadScene, applyRealm, showDialogue(lines, onDone), setMode 等)。
### style.js (J3 负责, 新文件 src/style.js)
- `QY.style.apply(root)`(给建好的场景/人物统一上 2.5D 风格), `QY.style.enable(bool)`, 在 game.js 的 loadScene 之后与人物 rig 创建处加最小钩子。
- 风格目标 (“近似 2.5D”): 赛璐珞/水墨混合 — MeshToonMaterial + 3~4 阶渐变贴图; 角色与重点道具反转壳描边(深色细线, 不加粗); 远景分层山影(雾蓝渐变剪影, 视差随相机缓动); 天空渐变+薄云带; 轻微暗角(CSS vignette)与柔光; 保持帧率(自适应画质 QUAL 可关描边/暗角)。不要 bloom 全屏后处理(性能)。

## 通用规则
- 各 agent 只在自己的 ag/<名字>/ 里工作, 不碰别人的文件; game.js 改动要小而集中(加钩子, 逻辑放新文件), 结尾列出改动的函数/行。
- 构建: 在 ag/<名字>/ 里 `node build.js`; 服务: `python -m http.server <端口> --directory dist`; 用自己的浏览器标签; 页面隐藏时 rAF 被节流, 用 `window.__g.stepGame(1/60, true)` 驱动测试。
- game.js/world.js 用 LF 换行。报告用中文, 简明: 改了什么、怎么测的、没验证什么。
