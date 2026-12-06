# Text pass, 2026-12-04: AI-flavoured story text rewritten, fewer hints

The user's request: "一些很ai味道的剧情文本改一改。提示不需要那么多。"

## 1. Voiced lines affected (audio to regenerate)

Audio files are named FNV-1a("说话人|台词") + ".mp3" and live in `UnityProject/Assets/StreamingAssets/Audio/` (see `Core/Data/StoryData.cs` `Voice.Hash`, `tools/gen_voice.py`). Recorded audio exists only for story1, story2, npcs.json and one fallback bark in code. story3–6, evil4/5 and the other code barks have no voice files.

- **16 voiced lines are now orphaned** (columns: old mp3 / new hash to generate).
- **3 more** lines in this table were already unvoiced before this pass.
- **Audio test:** `DataTests.Every_line_has_audio_file_with_matching_hash` was already failing before this pass, with lines missing audio in story1 and npcs. It now reports 31 of 220 lines missing.

| file | where | speaker | old | new | old mp3 | new hash |
|---|---|---|---|---|---|---|
| story1_lines.json | intro[2] | (旁白) | 境界愈高，气血愈厚，法力愈深，遁速愈疾。 | 境界每高一层，气血、法力、遁速都要高出一截。 | b6f78e6d.mp3 | 5f01926f |
| story1_lines.json | intro[5] | 沈长老 | 试剑的规矩：先破傀儡，再与执事弟子一战。同境相争，不论生死，只论剑心。 | 试剑的规矩：先破傀儡，再与执事弟子过招。同境相较，点到为止。 | 0647f440.mp3 | a3ed5fe8 |
| story1_lines.json | intro[6] | 沈长老 | 祖师留下的一段腾云咒，筑基后便可施展。你既已筑基，按 F 念咒，便能踏云而行。 | 你既已筑基，腾云咒也该会了。按 F 念咒。 | — (was already unvoiced) | 9185b735 |
| story1_lines.json | intro[7] | 沈长老 | 老夫再传你《青云心法》。此乃我派根基，运转之间，飞剑愈锐，气血愈盛。 | 老夫再传你《青云心法》。本门的根底，练熟了，剑利，气血也厚。 | — (was already unvoiced) | 7f1e138f |
| story1_lines.json | intro[10] | 沈长老 | 剑来了，莫只知闪躲。以法宝击落来剑，方是青云弟子本色。 | 剑来了，别光顾着躲。拿法宝把它打下来。 | 9d8df728.mp3 | 6aa1a4f4 |
| story1_lines.json | after_puppet[3] | 赵凌 | 同境之争，比的是道心。师弟，出剑吧。 | 师弟，出剑吧。我不让你。 | a399d0df.mp3 | 5c014646 |
| story2_lines.json | ch2_end[4] | 林霜 | 雾能藏身，亦能误己。你好自为之。 | 藏得住你，也迷得了你自己的眼。省着用。 | 4b457ffa.mp3 | e44ce6dc |
| story2_lines.json | ch2_end[6] | (旁白) | 云海之下，更深处的黑暗，缓缓睁开了眼。 | 云海底下，有什么东西翻了个身。 | 36d7327d.mp3 | db9ceb13 |
| story2_lines.json | barks.hurt[0] | 林霜 | 守住道心！ | 稳住！ | a28bb0cc.mp3 | f322c713 |
| npcs.json | plaza/exam_deacon talk enroll[2] | 陆沉 | 弟子准备好了，请执事安排。 | 准备好了。 | — (was already unvoiced) | 8cd6cad2 |
| npcs.json | plaza/stele_reader after[0] | 观碑游士 | 字是死的，不甘是活的。 | 明日再来看。 | 8dd8e813.mp3 | c91719ed |
| npcs.json | quiet/watch_sister talk tip[0] | 值守师姐 | 遇强敌时先稳呼吸：气不乱，剑便不乱。 | 碰上打不过的，先把气喘匀了再说。 | d878bd25.mp3 | 4c9a8fe7 |
| npcs.json | quiet/koi_servant after[0] | 养鱼杂役 | 鱼不懂规矩，人得懂。 | 还没到喂食的时辰，别往下丢东西。 | e7fcc42e.mp3 | 05971b32 |
| npcs.json | herb/old_farmer talk first[0] | 老药农 | 年轻人，药和人一样，急不得。三年的根，才有三年的力。 | 年轻人，这垄黄精栽了三年，才挖得出指头粗的根。急不得。 | 4ccc2289.mp3 | 2b5a1ce7 |
| npcs.json | duel/sparring talk first[1] | 切磋弟子 | 问剑台的规矩，输了不丢脸，不练才丢脸。 | 再输一场，我就去后山挑一个月的水。 | 87fdb711.mp3 | 19d64613 |
| npcs.json | duel/old_watcher talk first[1] | 观战老修 | 后生，剑要出得干净，也要收得干净。 | 后生，你那剑鞘口磨得发亮。剑没出，手先动了。 | fcafcc37.mp3 | e3be6d23 |
| npcs.json | dock/lamp_keeper talk first[0] | 守灯老人 | 守了四十年灯，……快得像谁的一声叹息。 | 守了四十年灯，……快得没看清是人还是剑。 | c85dcc94.mp3 | 0ed21da6 |
| npcs.json | dock/lamp_keeper after[0] | 守灯老人 | 灯在，人就在。 | 灯油又该添了。 | 2c2d8681.mp3 | 93cb382b |
| Core/Sim/Sim.Combat.cs:71 (fallback; plays only if the story1 bark pool is empty) | zhaoling phase2 | 赵凌 | 有点意思……接下来，我可不留手了！ | 行啊你。那我也不收着了。 | 323cd597.mp3 | 96185aca |

**Data sync:**
- All 9 JSON files in `_Qingyun/Data` are now byte-identical to `StreamingAssets/Data`.
- Before this pass, StreamingAssets had stale `npcs.json` and `story1_lines.json`, and no `story3_lines.json` at all. A built game reads StreamingAssets first, so it was shipping the old text.
- Syncing therefore also ships the newer story1/npcs content that was already in `_Qingyun/Data`.
- `story3_lines.json` was added to StreamingAssets with no .meta file; Unity will generate one.

## 2. Unvoiced story text changed (summary; full lists below)

| file | lines changed |
|---|---|
| story3_lines.json | 9 |
| story4_lines.json | 12 |
| story5_lines.json | 9 |
| story6_lines.json | 8 |
| evil4_lines.json | 8 |
| evil5_lines.json | 9 |
| Sim.Tower.cs | 37 |
| Sim.Evil3.cs | 35 |
| Sim.Evil4.cs | 16 |
| Sim.EvilTemple.cs | 14 |
| Sim.Evil5.cs | 9 |
| Sim.Hunt.cs | 7 |
| Sim.Evil.cs | 6 |
| Sim.PalaceSeal.cs | 6 |
| Sim.Formation.cs | 6 |
| Sim.Guanxing.cs | 4 |
| Sim.Town.cs | 2 |
| Sim.Movement.cs | 2 |
| Sim.Combat.cs | 1 |
| Journey.cs | 7 |
| GameApp.Journey.cs | 16 |
| GameApp.Hunt.cs | 17 |
| GameApp.Tower.cs | 3 |
| GameApp.Guanxing.cs | 1 |
| GameApp.Temple.cs | 2 |
| GameApp.Evil.cs | 4 |
| GameApp.Evil4.cs | 7 |
| GameApp.Evil5.cs | 7 |
| Hud.cs | 2 |
| Hud.Temple.cs | 5 |
| Hud.Formation.cs | 1 |
| Hud.Xindeng.cs | 2 |
| Hud.Fengyu.cs | 4 |
| Hud.Evil.cs | 7 |

No changes in these files; their literals are combat words, menu labels, names and keys:
- Sim.Xindeng, Fengyu, Flow, Player, XSkill, Weapons, Actions, Sim.cs, Stats, Clash, Tiaoxi, Ctl, Hooks, Defense, Blood
- GameApp.Net, GameApp.cs
- Hud.Structures, Hud.Polish

### Representative before → after
- Sim.Evil3 顾长风: 雾都的鼠辈，也敢觊觎太虚真人的遗宝？ → 雾都的耗子也钻进来了？
- Sim.Evil3 墨寒: 遗宝我要，你的命——楼里也要。 → 晚不晚的，东西和你的脑袋，我一起带走。
- Sim.EvilTemple 照夜尊者: 施主，回头是岸——你身后已无岸可回。 → 施主，莫跑了。山门出不去的。
- evil4 intro[4]: 风雨楼做事，向来是别人流血，我们收账。 → 行。丹到手，楼里那份别少算。
- evil5 end_boss_dead[1]: 守门的人，死在门口。也算尽了本分。 → 倒是块硬骨头。
- story4 hunt_end_loss[3]: 执旗站在兽前，本就是拿命去换的位置。他们换到了。 → 别说了。先把人抬出去。
- story5 rescue_end_loss[3]: 阿弥陀佛。五处阵眼，五队人，各守各的那一处。他们守住了。 → 阿弥陀佛。容贫僧给他们念一遍往生咒，再走。
- story6 gx_outro[4]: 陆兄弟，好一场酣战——你带着四十个凡人弟兄，掀了整座观星楼。 → 陆兄弟，好样的！我那四十个弟兄，还剩几个喘气的？
- Sim.Tower 11F intro: 十一层都过了？好。本座千面，一身三相——剑、雾、风雨。 → 十一层都过了？上来，让本座瞧瞧。
- Sim.Formation 邪修: 血池精气已足……结丹，成了！ → 哈，结丹了！这血池真是好东西。
- story3 town_end[4]: 这座城大半人家已空。远处的夜色中，一声凄厉鸟鸣掠过残垣。 → 城里十户空了七八户。夜里远远传来一声鸟叫，尖得刺耳。
- GameApp.Journey 林霜 (fallback): 此事凶险。待你结丹之后，再来山门广场找我。 → 山下那桩事凶险，你这修为去了是送命。结了丹再来找我。

## 3. Hint inventory

How hints reach the screen:
- `Hud.ShowHint` is a centre line that fades out. Most hints come from Core through `Events.Hint` and then `GameEvents.cs`.
- `Hud.ShowBanner` is a title card.
- `Hud.TopText` is the quest line from `Journey.QuestLine()`.
- The other hints are HUD lines drawn every frame.
- No "show once" flag mechanism exists, so none was added.

| group | before | after | notes |
|---|---|---|---|
| Sim (Tower/Guanxing/Formation/Town/Movement/Player) + Journey quest lines | ~30 | 30 (26 shortened) | Tower floor tips used to appear 2–3 times (goal text, 7 s hint, hero bark); now each appears once, in the hero's bark. Goals keep only the task plus hidden info: time limits, 沈砚倒下即失败, 院外禁空. Quest lines are cut to one short line. |
| Sim evil line / palace / temple / Evil4 / Evil5 / Hunt | 51 strings, ~40 call sites | 51 (43 shortened, about half the length) | Sim code could not be deleted, so the literals were only shortened. Kept: 取丹 is interrupted when hit, 圈里人数 rule, five-minute limit, escape distance, seal 耐久, "截住他 before he leaves the cave". |
| Game: Journey/Hunt/Tower/Guanxing/Temple + Hud/Temple/Formation/Xindeng/Fengyu | ~46 | 45 (most shortened) | The deacon-location prompt is no longer duplicated. Dialogue continue prompt "空格 / 点击 继续 ▼" → "▼" (the Tab skip button stays). Town key strip drops WASD/空格. Beast warnings drop the "——" drama ("人立而起！出红圈或腾空"). The temple goal no longer repeats the timer (the countdown line shows it). 定身 lines are shortened. |
| Game evil: GameApp.Evil/Evil4/Evil5 + Hud.Evil | ~38 | 37 | The 撼山兕 roar warning, which gave the player nothing to act on, is removed. Objectives are shortened; the 110 米 escape rule is kept. |
| JSON dialogue hint lines (story4/5/6, evil4/5) | 29 | 29 (8 shortened) | Array lengths are fixed. The duplicate gx_start[1] is now just "破门。" rescue_ambush[5], which repeated the deacon, is shortened. |
| Voiced story1 intro[6] (F key) | 1 long | 1 short | The 腾云咒 explanation is no longer repeated; "按 F 念咒" is kept, once. |

**Total:** about 195 hint strings before, about 193 after. About 130 were shortened and 2 removed outright. Most of the remaining duplicates are `Events.Hint` calls in Core/Sim; removing them needs code changes, which were out of scope (see section 4).

## 4. Left for a decision or follow-up

**Hint calls in Sim that should be deleted (code changes; the Sim files were limited to literal edits):**
- `Sim.Movement.cs:72`: the low-altitude line is fired as both a Bark and a Hint.
- `Sim.Formation.cs:97-98`: the 元婴-ETA Hint duplicates the GameEvents FormationWarn banner.
- `Sim.EvilTemple.cs` ~148/153: "正道援军还有 2/1 分钟" duplicates the HUD timer.
- `Sim.EvilTemple.cs` ~204: the 金光蓄势 Hint duplicates "金光蓄势！" in Hud.Temple.
- `Sim.Evil4.cs` ~288: the 蛰伏（X） prompt repeats every 8 s; it should show once.
- `Sim.Evil5.cs` ~320: a reinforcement hint fires every wave.
- `Sim.Evil3.cs` 177/259 and `Sim.Evil5.cs` 272: these duplicate the HUD objective lines.

**Bugs found:**
- `Sim.Tower.cs` ~474: the floor-12 phase-2 雾傀 hint fires even for a 雾都 hero, who gets no 雾傀.
- `GameApp.Evil4.cs:161`: the objective names 林霜 as the person sealing the 妖丹, but the code uses `E.Harvester.Name`, which may be someone else.

**Small story additions to confirm:**
- story3 town_end[2]: a survivor says "a cartload of people was taken north".
- story4 hunt_epilogue[2]: ties the town's 血羽妖禽 to the same group.

**Content mismatches (lines left unchanged):**
- evil4 intro[3] says 林霜「封得慢」, but the settings doc gives 林霜 and 墨寒 the same channel time.
- story6 deacon_call[0]「救下了半船人」assumes chapter 5 went badly.

**Realm text:**
- npcs.json hall/scripture_elder lore[0] repeats story1's 腾云咒 narration and lists realms; left for the realm owner.
- Journey.cs:137「五名筑基邪修」should be checked against the current line-up.
- Tower floor 11 text says 两名结丹, but TowerTests now asserts「三名结丹」for floor 11. The balance agent owns that.

**Settings docs quoting old lines:**
- SETTINGS_邪道线·风雨楼·心灯庙.md:89 and :126 quote the old fail/win text.

**Fallback deacon text:**
- The fallback in GameApp.Journey.cs was rewritten. The real deacon text in npcs.json is unchanged except for 陆沉's reply.

# 观星楼去阵法, 2026-12-05

The user's request: "观星楼的几个机制阵法去掉，还能用一次性飞上去。" 血幕、星锁、符柱、天门都没了，提到它们的台词改掉。两份 story6_lines.json（`_Qingyun/Data` 与 `StreamingAssets/Data`）同改、逐字节一致、数组长度不变。story6 本来就没有配音，不涉及音频。

| 段名[下标] | 说话人 | 原文 | 新文 |
|---|---|---|---|
| gx_intro[5] | 严照 | 我的人大半压在正阳门和东华门，只能拨给你一队禁军——弓手、刀盾、长枪，外加六骑，整四十人，都是凡人。院子上空罩着一层血幕，飞不进去——只能从观星门硬闯。 | 我的人大半压在正阳门和东华门，只能拨给你一队禁军——弓手、刀盾、长枪，外加六骑，整四十人，都是凡人。你飞得进去，他们可飞不进去——要带上他们，就得把观星门轰开。 |
| barks.gx_floor1[0] | 陆沉 | 天井上面那道血光……是禁制。得先找到撑着它的东西。 | 天井一直通到楼顶……禁军走楼梯，我先清这一层。 |
| barks.gx_grille[0] | 陆沉 | 符柱一碎，星锁就松了。再往上。 | 这层清干净了。禁军跟上，再往上。 |
| barks.gx_heaven[0] | 陆沉 | 天门开了。楼顶的，等着。 | 司天监拿下了。楼顶的，等着。 |

触发时机也变了：gx_grille 现在在一到三层"本层黑甲兵打光"时说（主角在本层才说），gx_heaven 在四层打光时说。

# 皇城远空斗法改五位元婴, 2026-12-05

The user's request: "远空斗法的元婴改成5位，3魔2正，要时不时有余波传来。" 远空从一青一红两团光改成五位元婴（攻方三：雾都裴夜阑、冥约会岑骸、修罗场伍烈；守方二：天衍阁钟衍之、龙虎坛卓鸣霄），提到「两团光/两位」的句子改掉。两份 evil5_lines.json（`_Qingyun/Data` 与 `StreamingAssets/Data`）同改、逐字节一致、数组长度不变。evil5 没有配音。

| 段名[下标] | 说话人 | 原文 | 新文 |
|---|---|---|---|
| intro[1] | （旁白） | 北面极远的天上，一团青光与一团血光撞在一处，雷声隔了十几息才滚到城头——两道的元婴，都去那里捉对厮杀了。 | 北面极远的天上，五团光搅在一起，三团压着两团打，撞一下，雷声要隔十几息才滚到城头——两边的元婴都在那里。 |
| intro[6] | 厉无咎 | 北边援兵会一拨一拨地来，墙头还有床弩、符箭、法炮。天上那两位分出胜负之前，城必须破。 | 北边援兵会一拨一拨地来，墙头还有床弩、符箭、法炮。天上那五位分出胜负之前，城必须破。 |
| barks.eye_down[0] | 厉无咎 | 又碎一座！大阵在晃了！ | 又碎一座！大阵一晃，天上那两个也跟着晃！ |
| epilogue[0] | （旁白） | 北面天上的两团光，终于有一团熄了。没人知道熄掉的是谁的元婴。 | 北面天上的五团光，终于熄了一团。没人知道熄掉的是谁的元婴。 |

新增提示（代码里, 只在第一道余波预警时出一次）：「远空的余波要落下来了——地上亮圈的地方，快躲开」。

# 不同剧情线不重名, 2026-12-05

The user's request: "不同的剧情线先不要出现同样的人名。" 正道线（有配音）一个字没动；邪道第四章、试剑塔、联机 AI 座位名里与正道线撞名的换了新名字。只换名字，台词意思不变。两份 evil4_lines.json（`_Qingyun/Data` 与 `StreamingAssets/Data`）同改、逐字节一致、数组长度不变。下面所有被改的台词原先都没有配音文件（按「说话人|台词」哈希核过），DataTests 的缺配音条数改前改后都是 31/220。

改名对照：邪道第四章围猎队 林霜→裴云舒、沈砚→孟启、温叙→钟岩、程瑶→唐蓁、杜衡→邵平、了尘→净海、了因→净山（台词里提到的陆沉→孟启）；试剑塔 青云主角 陆沉→陈言、风雨楼主角 墨寒→断弦、二层 了尘→净远、七层 沈砚→周牧、八层 了空/了色→净慈/净忍、十一层同伴 林霜→谢筠、血影→绛衣；联机 AI 名 魇雾/血影/鬼手/赵凌→幽昙/赤霄/千机/惊鸿。

**evil4_lines.json**

| 段名[下标] | 说话人 | 原文 | 新文 |
|---|---|---|---|
| intro[3] | 屠九 | 林霜会去封丹，封得慢。你取得快。拿了就往西岭垭口飞，雾都的人在那边开雾门接你。 | 裴云舒会去封丹，封得慢。你取得快。拿了就往西岭垭口飞，雾都的人在那边开雾门接你。 |
| end_seen[0] | 屠九 | 林霜看见你的脸了。 | 裴云舒看见你的脸了。 |
| end_lin_dead[0] | （旁白） | 谷中，林霜的剑插在乱石间，剑穗被血浸透了。 | 谷中，裴云舒的剑插在乱石间，剑穗被血浸透了。 |
| end_lin_dead[1] | 屠九 | 青云林霜……死在了断云谷。陆沉那小子，怕是要疯。 | 青云裴云舒……死在了断云谷。孟启那小子，怕是要疯。 |
| end_lin_alive[0] | （旁白） | 远处传来林霜的剑鸣，在山壁间撞了几个来回，终于散了。 | 远处传来裴云舒的剑鸣，在山壁间撞了几个来回，终于散了。 |
| barks.start[0] | 林霜 → 裴云舒 | 它撑不住了，最后一轮！ | （同） |
| barks.near_death[1] | 林霜 → 裴云舒 | 它要倒了！取丹的玉匣备好！ | （同） |
| barks.noticed[0] | 林霜 → 裴云舒 | 雾里有人——是雾都的气息！ | （同） |
| barks.noticed[1] | 了尘 → 净海 | 阿弥陀佛……岚气里藏着杀气。 | （同） |
| barks.noticed[2] | 程瑶 → 唐蓁 | 西坡上有人！不是我们的人！ | （同） |
| barks.noticed[3] | 沈砚 → 孟启 | 雾都的人也在谷里？！ | （同） |
| barks.flag_tainted[0] | 温叙 → 钟岩 | 旗座……旗座上是血煞印！有人动过！ | （同） |
| barks.flag_tainted[1] | 林霜 → 裴云舒 | 有人在暗处坏阵——都提防着些！ | （同） |
| barks.flag_tainted[2] | 杜衡 → 邵平 | 旗、旗倒了！不是我碰的！ | （同） |
| barks.harvest[0] | 林霜 → 裴云舒 | 妖丹出体了——我来封丹，你们护住我！ | （同） |
| barks.harvest[1] | 程瑶 → 唐蓁 | 师姐去取丹，我们守着！ | （同） |
| barks.dan_lost[0] | 林霜 → 裴云舒 | 妖丹已封。带回山门。 | （同） |
| barks.dan_stolen[0] | 林霜 → 裴云舒 | 妖丹被夺了——追！别让他出谷！ | （同） |
| barks.dan_stolen[1] | 了因 → 净山 | 施主！放下妖丹！ | （同） |
| barks.dan_stolen[2] | 沈砚 → 孟启 | 是风雨楼的人！拦住他！ | （同） |
| barks.chase[0] | 林霜 → 裴云舒 | 风雨楼的鼠辈——把妖丹留下！ | （同） |
| barks.chase[1] | 林霜 → 裴云舒 | 你飞不出断云谷！ | （同） |
| barks.chase[2] | 了尘 → 净海 | 施主，回头是岸！ | （同） |
| barks.chase[3] | 了因 → 净山 | 师兄，他往西岭去了！ | （同） |

**代码里的喊话（都没有配音）**

| 位置 | 说话人 | 原文 | 新文 |
|---|---|---|---|
| Sim.Evil4.cs Evil4Expose 兜底 | 林霜 → 裴云舒 | 雾里有人！雾都的！ | （同） |
| Sim.Tower.cs 二层开场 | 了尘 → 净远 | 贫僧了尘。施主请。 | 贫僧净远。施主请。 |
| Sim.Tower.cs 七层开场 / 来敌 / 低血 | 沈砚 → 周牧 | 师兄，我冲关了，外头交给你。 / 又来了……师兄！ / 师兄……我快撑不住了！ | （同） |
| Sim.Tower.cs 八层开场 | 了空 → 净慈 | 阿弥陀佛。施主的剑，怕是进不来。 | （同） |
| Sim.Tower.cs 八层 | 了色 → 净忍 | 师兄撑罩，贫僧出手。 | （同） |
| Sim.Tower.cs 十一层开场 | 林霜 → 谢筠 | 这层我跟你上。三个结丹，一人一个半。 | （同） |
| Sim.Tower.cs 十一层开场（雾都/风雨楼主角） | 血影 → 绛衣 | 楼里派我来的。三个结丹，一人一个半，别拖我后腿。 | （同） |


**邪道第五章 · 皇城：骑妖禽的凡人（新增，evil5_lines.json barks.riders，未配音）**

| 位置 | 说话人 | 原文 | 新文 |
|---|---|---|---|
| barks.riders[0] | 厉无咎 | （新增） | 放鸟。墙头那些拿弓的凡人，交给驭禽手。 |
| barks.riders[1] | 驭禽手 | （新增） | 起——！跟紧了，别往修士堆里钻！ |


**邪道第五章 · 皇城：两边的凡人军队（新增，evil5_lines.json barks.army_wall / army_ram，未配音）**

| 位置 | 说话人 | 原文 | 新文 |
|---|---|---|---|
| barks.army_wall[0]（大阵破、转攻城门时） | 禁军校尉 | （新增） | 弓手上垛口！黑甲贼子过了护城河就放箭！ |
| barks.army_wall[1] | 禁军校尉 | （新增） | 床弩手各就各位——墙在人在！ |
| barks.army_ram[0]（撞车第一次撞上城门） | 黑甲都尉 | （新增） | 撞车顶上去！撞开正阳门！ |
| barks.army_ram[1] | 黑甲都尉 | （新增） | 一、二——撞！ |


**邪道第五章 · 皇城：按双方战术重做流程（2026-12-05/06；胜利条件由"守破口"改为"拆塌承天殿、毁掉阵法核心"；三座阵眼改为"阵法薄弱处"）**

代码里新增的喊话 / 提示 / 失败文字（写在 `Core/Sim/Sim.Evil5.cs`、`Sim.Evil5.Tactics.cs`，未进 evil5_lines.json，未配音）：

| 位置 | 说话人 | 原文 | 新文 |
|---|---|---|---|
| 援军到、正道撤离（Bark） | 厉无咎 | （新增） | 后队到了！杀进去——拆了承天殿！ |
| 同上（Hint） | — | （新增） | 援军到了，正道退守阵法核心——拆塌承天殿，毁掉核心 |
| 超时未破阵（Bark） | 厉无咎 | （新增） | 薄弱处磨不穿……正道拿命在拖！撤！ |
| 殿塌（Bark） | 厉无咎 | （新增） | 殿塌了！核心露出来了——砸碎它！ |
| 殿塌（Hint） | — | （新增） | 承天殿塌了——毁掉阵法核心 |
| 薄弱处打穿（Hint） | — | 西阵眼·镇岳碑碎了！还剩 2 座阵眼 | 阵法薄弱处·西被打穿！还剩 2 处阵法薄弱处 |
| 结构名 / 显示名 | — | 阵眼0·西阵眼·镇岳碑 / 阵眼1·南阵眼·天枢碑 / 阵眼2·东阵眼·镇海碑 | 薄弱处·西 / 薄弱处·南 / 薄弱处·东 |
| 结构名 | — | （新增） | 阵法核心 |
| 超时未破阵（失败文字） | — | （新增） | 护城大阵到底没破。正道的人轮番出阵缠斗，硬是把时辰拖了过去。 |
| 超时未破门（Bark） | 厉无咎 | （新增） | 正阳门还立着……来不及了，撤！ |
| 超时未破门（失败文字） | — | （新增） | 正阳门没破。远空的局面一变，攻城的人只能退了。 |
| 门破（Hint） | — | 门破了 | 门破了（去掉了"守圈秒数在 HUD 里"的注释，文字未变） |
| 兵名 | — | （新增） | 破阵手 / 禁军骑兵 / 援军盾兵 / 援军枪兵 / 援军弓手 / 援军都尉 / 援军旗手 / 援军百夫长·雾都结丹 |

evil5_lines.json 里还在说"破口"的几句（本次**没改**，Data 不在这次可改范围；规则已不再要求墨寒守破口，建议由主会话决定是否改）：

| 位置 | 说话人 | 原文 | 建议新文 |
|---|---|---|---|
| intro（第 7 行） | 厉无咎 | 墨寒，风雨楼的规矩我知道——你只认活儿。活儿在这：先砸阵眼，再破正阳门，门一开，你给我钉在破口上。 | 墨寒，风雨楼的规矩我知道——你只认活儿。活儿在这：先砸阵眼，再破正阳门，门一开，跟我杀进去拆了承天殿。 |
| barks.gate_down（第 75 行） | 厉无咎 | 门开了！墨寒——钉住破口！ | 门开了！盾枪先进——墨寒，跟上！ |
| 第 29 行 | 墨寒 | 剩下这些，守破口够了。 | 剩下这些，够拆一座殿了。 |
| end_base（第 12 行）/ end_boss_dead（第 16 行）/ end_tujiu_dead（第 24 行） | — | 正阳门的破口里…… / 秦怀素的剑断在破口的门槛上…… / 破口外的乱尸堆里…… | 尾声写的是破口处的景象，与新流程（城破后拆殿）不冲突，可不改 |
| 带配音 / 台本里说"阵眼"的句子（intro、eye_down 等） | — | …阵眼… | 本次**没改**（按要求带配音的不动）；规则上它们指的就是三处阵法薄弱处，如要统一说法再由主会话改台本 |

# 2026-12-06 删除带旧说法的配音台词

策划决定：带旧说法（破雾/破雾掌 已改名五行妙诀/五行掌诀；皇城的阵眼 已改阵法薄弱处；破口/守破口 皇城已无此流程）的台词先整句删掉，不改写、不重配音，日后再补。两份 evil5_lines.json、npcs.json（`_Qingyun/Data` 与 `StreamingAssets/Data`）同改、逐字节一致。正道第五章（story5_lines.json）的阵眼不动。

| 位置 | 说话人 | 原文 | |
|---|---|---|---|
| evil5_lines.json intro[3] | 屠九 | 城上罩着护城大阵，外城三座阵眼供着它。阵眼不碎，咱们的法宝连城砖都摸不着。 | (已删除) |
| evil5_lines.json intro[4] | 厉无咎 | 墨寒，风雨楼的规矩我知道——你只认活儿。活儿在这：先砸阵眼，再破正阳门，门一开，你给我钉在破口上。 | (已删除) |
| evil5_lines.json end_base[0] | （旁白） | 正阳门的破口里，最后一个正道修士退进了宫城的火光中。邪道大军从墨寒身后潮水般涌进皇城。 | (已删除) |
| evil5_lines.json end_boss_dead[0] | （旁白） | 秦怀素的剑断在破口的门槛上。他到死都面朝着城外。 | (已删除) |
| evil5_lines.json end_tujiu_dead[0] | （旁白） | 破口外的乱尸堆里，压着屠九那根烟袋锅。 | (已删除) |
| evil5_lines.json end_heavy[1] | 墨寒 | 剩下这些，守破口够了。 | (已删除) |
| evil5_lines.json barks.start[0] | 厉无咎 | 雾都、风雨楼的儿郎——砸阵眼！ | (已删除；start 整键删空) |
| evil5_lines.json barks.start[1] | 墨寒 | 南阵眼，跟我来。 | (已删除) |
| evil5_lines.json barks.eye_down[1] | 屠九 | 阵眼碎了——下一座！ | (已删除) |
| evil5_lines.json barks.gate_down[1] | 厉无咎 | 门开了！墨寒——钉住破口！ | (已删除；只剩旁白「正阳门的门扇轰然倒下……」) |
| npcs.json（传功长老，约第 337 行） | 传功长老 | 遇上了，莫硬闯雾里，破雾要靠眼明，不靠蛮力。 | (已删除) |
| Sim.Tower.cs 试剑塔三层 ScriptedBark | 陆沉 / 主角（Who = me） | 他在云里回血。一聚云，就用破雾掌打散。 | (已删除) |
| Sim.Tower.cs 试剑塔四层 ScriptedBark | 主角（Who = me） | 三团雾城……先破雾，再杀人。 | (已删除) |

为保流程：`barks.start` 整键删除（Sim.Evil5.cs 的 `StoryE5?.Bark("start")` 已有 null 判断，开场就不喊话）；CoreTests/Evil5Tests.cs 的「每个喊话都得有」清单里去掉 "start"。

遗留（没删，已不含旧说法）：intro 里墨寒「门开了，我替你守着。别让我等太久。」原是接厉无咎「钉在破口上」那句的回话，上句删后略突兀，是否也删请策划定。
| evil5_lines.json intro | 墨寒 | 门开了，我替你守着。别让我等太久。 | （已删除：原是接「钉在破口上」的回话） |

## 2026-12-06 皇城：城墙可破坏 / 守门禁军（新增提示，均为代码里的无配音提示，不进 JSON）

| 位置 | 类型 | 新文本 |
|---|---|---|
| Sim.Evil5.Walls.cs E5WallsTick | 中央提示（E5Hint，4 秒） | 城墙被打穿了一段 |
| Sim.Evil5.Walls.cs E5WallsTick | 中央提示（E5Hint，4 秒） | 正阳门城楼塌了 |
| Sim.Evil5.Walls.cs E5WallsTick | 中央提示（E5Hint，4 秒） | 角楼塌了——城墙破了一个口子 |
| Sim.Evil5.Walls.cs E5WallsTick | 头顶飘字（Text，hurt） | 坠城 |
| Sim.Evil5.Army.cs E5GuardTick | 中央提示（E5Hint，3 秒） | 守门的禁军被打穿了 |
| Sim.Evil5.Army.cs E5Cadre | 人名 | 守门百夫长·青云执事 |
| Sim.Evil5.cs 失败文字 time_dome（改） | 失败面板 | 原「护城大阵到底没破。正道的人轮番出阵缠斗，硬是把时辰拖了过去。」→「护城大阵到底没破。正道的人守在罩里拼死护阵，硬是把时辰拖了过去。」（正道不再出阵骚扰） |

## 2026-12-06 皇城：援军门破即到 / 元婴掠空（代码里的喊话与提示，不进 JSON；两句厉无咎喊话走 PlayVoice 按文本找配音，需要配音会话补录，其余是无配音提示）

| 位置 | 类型 | 文本 |
|---|---|---|
| Sim.Evil5.Tactics.cs E5ReinAtGate（新） | 喊话（Bark，厉无咎） | 门开了！后队压上来——一口气冲进去！ |
| Sim.Evil5.Tactics.cs E5ReinAtGate（新） | 中央提示（E5Hint，4 秒） | 门破了，援军百人队正从外城压上来 |
| Sim.Evil5.Tactics.cs StartRetreat（改） | 喊话（Bark，厉无咎） | 「后队到了！杀进去——拆了承天殿！」→「他们退了！杀进去——拆了承天殿！」 |
| Sim.Evil5.Tactics.cs StartRetreat（改） | 中央提示（E5Hint，5 秒） | 「援军到了，正道退守阵法核心——拆塌承天殿，毁掉核心」→「正道退守阵法核心——拆塌承天殿，毁掉核心」 |
| Sim.Evil5.Sky.cs FlyTick（新） | 中央提示（E5Hint，3 秒，第一趟） | 远空的元婴追打着掠过头顶——余波要落下来了 |
| GameApp.Evil5.cs 门破目标（改） | HUD 目标 | 「援军一到就杀进皇宫」→「援军百人队已压向皇宫」 |
| GameApp.Evil5.cs 门破进度条（改） | HUD 进度条 | 「援军百人队　N 秒后到」→「正道撑不住了　N 秒后退守承天殿」 |

## 2026-12-06 皇城：雾都母舰的血蝠群（代码里的提示，不进 JSON；无配音）

| 位置 | 类型 | 文本 |
|---|---|---|
| Sim.Evil5.Bats.cs Evil5BatsTick（新） | 中央提示（E5Hint，4 秒，大阵破的那一刻） | 母舰的血池开了——血蝠出舰，扑向正道修士 |
| Sim.Evil5.Bats.cs E5Bat.Name（新） | 人名（神识名牌） | 血蝠群 |

## 2026-12-06 皇城：第二批起血蝠直扑阵法核心、正道回防、核心碎了远空正道元婴遁走（代码里的文本，不进 JSON）

| 位置 | 类型 | 文本 | 要配音 |
|---|---|---|---|
| Sim.Evil5.Bats.cs Evil5BatsTick（新） | 中央提示（E5Hint，4 秒，第一拨扑核心的蝠群出舰时） | 第二拨血蝠扑向承天殿——要从门窗钻进去啃阵法核心 | 否 |
| Sim.Evil5.Bats.cs Evil5BatsTick（新） | 喊话（Bark，严峥；严峥不在场 / 已死时改由秦怀素喊同一句） | 血蝠冲着阵法核心去了！近的几个回殿，拦住它们！ | **要**（两个说话人各一条：`严峥\|…`、`秦怀素\|…`） |
| Sim.Evil5.Tactics.cs CoreBreak（新，原 CoreDamage 里的毁核心段落抽出来） | 中央提示（E5Hint，4 秒，阵法核心碎的那一刻） | 阵法核心碎了——钟衍之没了大阵加持，远空的正道元婴向东遁走 | 否 |
| GameApp.Evil5.cs 阵法核心血条（新） | HUD 进度条（殿还立着、核心被血蝠啃掉一点之后才出现） | 阵法核心（血蝠噬阵）　N% | 否 |
| Sim.Evil5.Tactics.cs SpawnCoreGuard（新，殿中守坛小队） | 人名（神识名牌） | 龙虎坛高功（队正，结丹）／守坛道士（九名，筑基） | 否 |
| Sim.Evil5.Bats.cs E5CoreSwarmTick（新） | 喊话（Bark，龙虎坛高功；殿还立着、第一群血蝠钻进殿门时喊一次，高功已死不喊） | 血蝠进殿了！雷部听令——护住阵心！ | **要**（说话人 `龙虎坛高功`） |

## 2026-12-06 皇城：母舰契坛召兵马（骨卒 / 影卒顺阴气索落进宫城扑阵法核心，代码里的文本，不进 JSON）

| 位置 | 类型 | 文本 | 要配音 |
|---|---|---|---|
| Sim.Evil5.Troops.cs E5TroopsTick（新） | 中央提示（E5Hint，4 秒，第一轮兵马出舰时，即大阵破的那一刻） | 母舰上的契坛开了——骨卒、影卒顺着阴气索落进宫城，直扑阵法核心 | 否 |
| Sim.Evil5.Troops.cs E5TroopsTick（新） | 喊话（Bark，严峥；严峥不在场 / 已死时改由秦怀素喊同一句；第一轮兵马出舰时喊一次） | 船上垂下来的是阴兵！守住殿门，别让它们摸到阵心！ | **要**（两个说话人各一条：`严峥\|…`、`秦怀素\|…`） |
| Sim.Evil5.Troops.cs E5TroopSpawn（新） | 人名（神识名牌，一队一个） | 骨卒队／影卒队 | 否 |

## 2026-12-06 驰援·锁龙涧：破阵不是结束（邪修震荡 2 秒后接着打，杀光邪修与妖禽才胜）

策划：「驰援破阵不是结束，所有邪修震荡2秒然后继续打。」原来破阵那一刻残敌头顶飘「遁走」、全部离场、提示「五眼尽碎——锁龙阵崩了！」，尾声旁白写的是「最后一处阵眼轰然崩塌」。现在尾声在杀光残部之后才放，旁白改成写最后一名邪修倒下。

**配音**：story5_lines.json 是带配音台本的台词（按文本哈希 `Voice.Hash("说话人|台词")` 找 `StreamingAssets/Audio/<hash>.mp3`）。本次核对时 story5 全部台词在仓库里都还没有 mp3（0 条有音频），所以没有作废的旧音频；下表标「需配音」的几句在给第五章配音时要按新文本录。没有动任何音频文件。两份 story5_lines.json（`_Qingyun/Data` 与 `StreamingAssets/Data`）同改，逐字节一致。

### story5_lines.json（台本台词，需配音）

| 位置 | 说话人 | 原文 | 新文 | 新哈希 | 配音 |
|---|---|---|---|---|---|
| rescue_end_clean[0] | （旁白） | 最后一处阵眼轰然崩塌，五色光柱一道接一道熄灭。阵罩像碎冰一样裂开，涧底的夜风重新吹了进来。 | 最后一名血羽邪修栽倒在碎石滩上。五处阵眼只剩断柱，阵罩早已散尽，涧底的夜风重新吹了进来。 | d2ce0977 | 需配音（改写；旧句 6646edc9 本就没有 mp3） |
| rescue_end_loss[0] | （旁白） | 最后一处阵眼轰然崩塌，阵罩碎裂。涧底一时静得只剩溪声。 | 最后一名血羽邪修倒下，涧底一时静得只剩溪声。 | d2f9fd8b | 需配音（改写；旧句 adc9a780 本就没有 mp3） |
| barks.boss_dead_late[0]（新键：破阵后厉枭才死时用） | 厉枭 | （新增，与 boss_dead[0] 同句） | 皇城那边……早开始了…… | 4ed80e40 | 与 boss_dead[0] 同一哈希，配一次两处都用 |
| barks.boss_dead_late[1] | 林霜 | （新增；原 boss_dead[1]「厉枭伏诛！趁金眼没人护着，轰它！」破阵后金眼已碎，不再用） | 厉枭伏诛！剩下的，一个也别放走！ | 8c459bfe | 需配音（新句） |
| barks.rout_rally[0]（新键：阵崩震荡结束时） | 厉枭 | （新增） | 阵破了又如何？本座照样取你们的命！ | 3ef0a16f | 需配音（新句） |
| barks.rout_rally[1] | 林霜 | （新增） | 他们缓过来了——别散开，一个一个收拾！ | e44068fa | 需配音（新句） |
| barks.all_down[0]（新键：杀光残部、判胜时） | 林霜 | （新增） | 血羽会的人，一个不剩。 | 0e3cf6cd | 需配音（新句） |
| barks.all_down[1] | 陆沉 | （新增） | 锁龙涧，清了。 | cd03651c | 需配音（新句） |

没改的：barks.all_broken（「五眼尽破——阵散了！」「锁龙阵，破！」）仍在破阵那一刻喊，意思没变；boss_dead 仍在破阵前厉枭战死时用。

### 代码里的提示与飘字（无配音）

| 位置 | 类型 | 原文 | 新文 |
|---|---|---|---|
| Sim.Rescue.cs RescueWin → RescueCollapse | 头顶飘字（残敌） | 遁走 | 震荡（破阵那一刻，所有邪修头顶） |
| Sim.Rescue.cs RescueWin → RescueCollapse | 中央提示（5 秒，破阵那一刻） | 五眼尽碎——锁龙阵崩了！ | 五眼尽碎——锁龙阵崩了！邪修被震住两息，趁现在杀光他们 |
| Sim.Rescue.cs RescueWin（新） | 中央提示（5 秒，杀光残部判胜时） | （新增） | 血羽会伏尽——锁龙涧之围解了 |
| GameApp.Rescue.cs DrawRescueRoutHud（新） | HUD 顶部大字 | （破阵前是「锁龙阵合拢 m:ss」，破阵后整块撤掉） | 锁龙阵已破 |
| 同上 | HUD 顶部小字 | （新增） | 血羽会残部 N　·　杀光才算解围 |
| 同上 | HUD 中下方（震荡期间） | （新增） | 邪修被阵崩震住了——x.x 息！ |
| 同上 | HUD 右侧面板标题 / 行 | （破阵前是「锁龙阵 · 阵眼」五眼列表） | 血羽会残部；厉枭　在/伏诛；血羽执事　N；守阵邪修　N；噬灵鹫　N |
| 同上 | HUD 右侧面板下注 | （破阵前是「阵眼不经打，靠近就会被守阵邪修集火；躲着不去破阵，厉枭会派猎手来取你。」） | 阵已破，邪修不再守眼——全都扑向你和同门。 |
| 同上 | 屏幕边缘箭头 | （破阵前指向最吃紧的阵眼） | ▶ 名字 N米（指向最近的敌人） |

## 2026-12-06 符箓派：固定法坛 / 契坛召强兵马，出门用法扇 / 黄铜瓶（代码里的飘字、提示、背包名，不进 JSON；全部无配音）

| 位置 | 类型 | 原文 | 新文 |
|---|---|---|---|
| Gear.cs 背包名 zhaojiang | 背包 / 技能名 | 都功印·召将 | 法扇·召将 |
| Sim.Fulu.cs StartSummon | 头顶飘字（起手） | 都功印·立坛 | 法扇·立坛（随身）／都功印·开坛（站在法坛前） |
| Sim.Fulu.cs StartPact | 头顶飘字（起手，只在契坛前） | （新增） | 契坛·签契 |
| Sim.Fulu.cs PlantAltar | 横幅（玩家） | 五营兵马 | 五营兵马（法扇）／五营兵马 · 临时坛 / 宫观坛 / 城隍庙（法坛） |
| Sim.Fulu.cs OpenPact | 横幅（玩家） | 骨军 | 骨军（黄铜瓶）／骨军 · 野契坛 / 会馆契坛 / 骨堂（契坛） |
| Sim.Fulu.cs FuluDamage | 头顶飘字（兵马被打散） | 骨散 / 兵散 | 骨散 / 影散（新增，影卒） / 兵散 |
| Sim.Fulu.Site.cs FlSiteLost | 头顶飘字（坛被打坏） | （新增） | 法坛毁·兵马散 ／ 契坛毁·骨军散 |
| Sim.Fulu.Site.cs FlSiteLost | 中央提示（玩家的坛被打坏，2 秒） | （新增） | 法坛被毁, 兵马散了 ／ 契坛被毁, 骨军散了, 契照样结账 |
| Sim.Fulu.cs FuluSettle（契坛被毁时） | 头顶飘字（结账） | 契满 / 收兵 / 骨军尽散 · … | 新增一种原因：契坛毁 · 契清 / 付契 N 法力 |
| Hud.Fulu.cs | 技能栏名 | 召将 / 立契 | 召将 / 立契；站在己方坛前时为 开坛 / 签契 |
| Hud.Fulu.cs | 技能栏小字 | 站定立坛；立坛中 | 法扇立坛 / 开坛·宫观坛（坛前）；立坛中 / 开坛中；契坛前加「骨堂 · 」等档次名 |
| Tuning.Fulu.cs 盟威箓 / 冥契 | 心法说明 | （按原机制） | 按新机制重写（法扇 / 法坛、黄铜瓶 / 契坛的数值） |
| Views.cs / CharModels.cs | 兵马名（头顶名牌） | （新增） | 神将、影卒 |

## 2026-12-06 符箓派第二版：法扇 / 黄铜瓶落实体（令旗 / 铜瓶）（代码里的飘字、提示、建筑名，不进 JSON；全部无配音）

| 位置 | 类型 | 原文 | 新文 |
|---|---|---|---|
| Sim.Fulu.Site.cs PlaceTempAltar | 建筑名（被打时的名字） | （新增） | 法坛·令旗 ／ 契坛·黄铜瓶 |
| Sim.Fulu.Site.cs FlSiteDamage | 头顶飘字（令旗 / 铜瓶被打坏） | （新增） | 令旗折·兵马散 ／ 铜瓶碎·契断 |
| Sim.Fulu.Site.cs FlSiteLost | 中央提示（玩家的令旗 / 铜瓶被打坏，2 秒） | （新增） | 令旗被打折, 兵马散了 ／ 铜瓶被砸, 契断了, 照样结账 |
| Sim.Fulu.cs FuluSettle（铜瓶被砸时） | 头顶飘字（结账） | — | 新增一种原因：铜瓶碎·契断 · 契清 / 付契 N 法力 |
| Hud.Fulu.cs | 技能栏名 | 开坛 / 签契 的判断看「手上有坛」 | 只看固定坛：用法扇 / 黄铜瓶时仍显示 召将 / 立契 |

## 2026-12-07 符箓兵马按三坛改名，神将会五行，能请上坛的法坛请下天将（代码里的名牌、飘字、提示，不进 JSON；全部无配音，没有要重配的）

| 位置 | 类型 | 原文 | 新文 |
|---|---|---|---|
| Sim.Fulu.cs FuluTune.Troops（Shield） | 兵马名（头顶名牌） | 天兵 | 护坛兵 |
| Sim.Fulu.cs FuluTune.Troops（Thunder） | 兵马名（头顶名牌） | 雷将 | 雷兵 |
| Sim.Fulu.cs SpawnHeaven | 名牌（新的上坛兵马，按修士显示） | （新增） | 天将 |
| Sim.Fulu.cs SpawnHeaven | 头顶飘字（请下时） | （新增） | 天将临坛 |
| Sim.Fulu.cs FlCasterTick | 头顶飘字（30 秒到） | （新增） | 天将回天 |
| Sim.Fulu.cs PlantAltar | 横幅（玩家，请下天将时） | 五营兵马 · 城隍庙 | 五营兵马 · 城隍庙 · 天将临坛（只在标了能请上坛的坛） |
| Hud.Fulu.cs | 技能栏小字（站在能请上坛的坛前、不在冷却里） | 开坛·城隍庙 | 开坛·城隍庙·可请天将 |
| Tuning.Fulu.cs 盟威箓 | 心法说明 | 临时坛 3 盾 2 雷、宫观坛再加 1 神将、城隍庙 4 盾 3 雷 2 神将 | 临时坛 3 护坛兵 2 雷兵、宫观坛再加 1 神将、城隍庙 4 护坛兵 3 雷兵 2 神将；神将会本门五行神通；另加一句「少数能请上坛的法坛另请下 1 位天将（与修士无差别，留 30 秒，这座坛 120 秒才能再请）」 |

查过 JSON 台词和剧情数据：没有一句台词里出现「天兵」「雷将」（只有设定文档里当传说用的「天兵雷将」），所以没有要重配的配音。

## 2026-12-07 观星楼：随军高功一楼设坛、骑兵护坛、魔道守顶与分兵扑坛、远天元婴斗法

策划：「正道酣战：给主角派一个结丹符箓派龙虎山高功，在观星楼一楼设坛行法召唤兵马帮衬。有一个结丹武道护卫。骑兵不能上楼，所以也会护卫在他身边。」追加：顶楼开战后敌方修士直扑高功；邪道优先退守顶楼（顶楼施法干扰护国大阵），发现可能守不住才主动出击；观星楼酣战也加上元婴斗法背景。

**配音**：story6_lines.json 的台词按 `Voice.Hash("说话人|台词")` 找 `StreamingAssets/Audio/<hash>.mp3`。核对时下表所有哈希（含 gx_door 旧句 874e27ec）在仓库里都没有 mp3，没有作废的旧音频，没有动任何音频文件。
两份 story6_lines.json（`_Qingyun/Data` 与 `StreamingAssets/Data`）同改，内容一致。**新说话人「龙虎坛高功」「玄岳护法」要配声线**（高功：中年道士，沉稳；护法：武人，短促）。
兵马名用新叫法（护坛兵、雷兵，属中坛兵马）；不再写「天兵雷将」。

### story6_lines.json（台本台词，要配音）

| 位置 | 说话人 | 原文 | 新文 | 新哈希 | 配音 |
|---|---|---|---|---|---|
| barks.gx_door[0] | 陆沉 | 禁军跟上，楼梯口结阵！骑兵留在院里，别放一个黑甲出去。 | 禁军跟上，楼梯口结阵！骑兵进楼，护住高功的法坛。 | a70761c7 | 要配音（改写；旧句 874e27ec 本就没有 mp3） |
| barks.gx_escort[0]（新键：闻警时） | 龙虎坛高功 | （新增） | 陆仙师只管往上打。楼门一破，贫道就进一层立坛请兵。 | 7161a71f | 要配音（新句、新声线） |
| barks.gx_escort[1] | 玄岳护法 | （新增） | 高功行法，近身的交给我。 | 30eb8217 | 要配音（新句、新声线） |
| barks.gx_altar[0]（新键：第一次开坛） | 龙虎坛高功 | （新增） | 香火虽薄，坛已立定——护坛兵列阵，雷兵听令！ | a5785020 | 要配音（新句） |
| barks.gx_altar[1] | 玄岳护法 | （新增） | 坛前这几步，谁也别想过。 | c100794e | 要配音（新句） |
| barks.gx_raid[0]（新键：魔道分兵出击） | 宁无归 | （新增） | 楼下那道士的坛压着星枢。你们两个，下去掀了他的坛！ | 260788ef | 要配音（新句） |
| barks.gx_raid[1] | 霍蚀 | （新增） | 楼主放心，仪还在我手里转着。 | a91cef4e | 要配音（新句） |
| barks.gx_raid_seen[0]（新键：出击的人到了一层，正道发觉） | 玄岳护法 | （新增） | 楼上下来人了，直奔法坛！骑兵，合围！ | 87bf8ffd | 要配音（新句） |
| barks.gx_raid_seen[1] | 龙虎坛高功 | （新增） | 来得正好。雷兵，照天井打！ | 108917df | 要配音（新句） |

没改的：gx_intro 里「外加六骑」与现在的 10 骑不符（2026-12-05 改编成时就不符），本次没动，留给策划定。

### 代码里的提示与 HUD 文本（无配音）

| 位置 | 类型 | 原文 | 新文 |
|---|---|---|---|
| Sim.Guanxing.Escort.cs GxRaidStart | 中央提示 | （新增） | 魔道分兵下楼，直扑一层的龙虎坛高功！ |
| Sim.Guanxing.Sky.cs GxSkyFly（第一趟掠空） | 中央提示 | （新增） | 远天斗法的两位元婴追打着，从楼顶高空掠过 |
| Sim.Guanxing.Escort.cs | 人物名（头顶名牌 / 血条） | （新增） | 龙虎坛高功、玄岳护法 |
| Sim.Guanxing.Escort.cs GxEscortStart（PlaceFuluAltar 的地名参数） | 法坛地名 | （新增） | 观星楼 |
| GameApp.Guanxing.cs DrawGxSkyBar | HUD 交锋条两端 | （新增） | 正道 ／ 邪道 |
| 同上 | HUD 交锋条下的说明 | （新增） | 远天斗法 · 霍蚀转仪扰乱星枢，交锋线正往邪道推 ／ 远天斗法 · 霍蚀转仪扰乱星枢（法坛镇着，慢了一半） ／ 远天斗法 · 星枢复位，正道元婴借大阵反扑 ／ 远天斗法 · 霍蚀撒了手，星枢暂歇 |
| GameApp.Guanxing.cs 右栏 | 高功 / 护法血条名后缀 | （新增） | （随军） ／ （开坛） ／ （守坛） ／ （护法） |
