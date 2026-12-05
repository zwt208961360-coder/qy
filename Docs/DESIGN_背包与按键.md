# 背包与按键

## 怎么用

- `B` 开关背包(原来 B 是「功法」面板,心法现在是背包里的一栏)。`Esc` 也能关。打开时解除鼠标锁定、屏蔽全部游戏操作(`PlayerControl.BagOpen`,和打字时的 `Typing` 一样)。游戏不暂停。
- 「法宝神通」页:左边「已有」,右边「已装备」(攻击 / 防御 / 身法 / 神通 / 神通·不占位 / 心法)。点左边一行装上,点右边「卸下」卸下;右边每件旁边是它的按键,点一下改键。鼠标停在一行上,底部显示 FABAO 表里的名字、Tag 和伤害/法力/冷却。
- 「基础操作」页:移动、跳/上升、下降、遁、腾云、转真气、神识、锁定、交谈、背包、修行、视角、切磋、背景音乐,以及全部法宝神通键。
- 「恢复默认按键」:键位回到原来写死的那一套。

## 什么时候能换装

- 可以换:山门(城镇)、地图、开战倒计时(`Sim.Ready > 0`,备战)。
- 不能换(只能看和改键):战斗中(`Mode == Fight` 且 `Ready <= 0`)、阵亡、联机对局(房间开局时按门派统一套配置,本局固定)、操控的不是主角时。

## 数据放在哪

| 内容 | 位置 |
|---|---|
| 可装备件的目录、槽位规则、互斥、存档格式 | `Core/Data/Gear.cs`(纯 C#) |
| 换装后重建法宝池 | `Core/Sim/Sim.Gear.cs` 的 `Sim.ApplyGear` |
| 房间座位校验 | `RoomConfig.ValidateSeat` 调 `Gear.SlotErrors`,与背包同一套 |
| 键位表、冲突检测、读写 | `Core/Data/KeyBindTable.cs`(纯 C#) |
| 读键(Input System) | `Game/KeyBinds.cs` |
| 背包界面与接入 | `Game/Backpack.cs`(GameApp 的 partial) |
| 测试 | `CoreTests/Tests/GearTests.cs` |

存档(PlayerPrefs):

- 配置:`qy.bag.v1.<门派>`(主角没有门派时为 `qingyun`,邪修为 `evil`),格式 `sword=3;guard=1;...|gf=卸下的心法`。只存一份自由配置;每当游戏给主角换了一套配置(进章节、开战时重设 Loadout),「已有」= 这套配置 ∪ 门派默认配置 ∪ 门派可用法宝(`Sects.PoolOf`,新法宝,经 `Loadout.Pool` 进 `Gear.Owned`) ∪ 已学心法,再把存档配置限制在「已有」里套上。没打开过背包就没有存档,行为和以前完全一样。
- 键位:`qy.keys.v1`,只存与默认不同的项,`动作=键码+副键码;...`。

## 槽位规则(沿用现有规则,没有新上限)

- 攻击:飞剑(含金刚杵) + 控水珠 ≤ `SLOTS.Sword`(3)。
- 防御:随身剑/法力团 + 玉盾 + 黑煞真气 ≤ `SLOTS.Defense`(2)。
- 身法:以身合剑(邪修为血遁) / 飘摇 ≤ `SLOTS.Func`(1)。
- 神通:剑气/幽冥刺 + 聚云(调息/禅定/蛰伏) + 破雾/拈花指 + 破雾掌 ≤ `SLOTS.Spell`(4)。
- 心法 ≤ `SLOTS.Gongfa`(4)。
- 互斥(同一个键、同一个位,装上一件自动换下另一件):飞剑↔金刚杵(只有一件)、以身合剑↔飘摇(E)、剑气↔幽冥刺(R)、破雾↔拈花指(1)。
- 汲血、羽灯、镇心印、狮子吼、金刚定:现有规则不计槽位,单列「神通·不占位」。
- 装备只决定带什么,数值仍由境界/心法/FABAO 决定(`Sim.CalcStats`)。

## 加一件新法宝到背包

1. `Loadout` 加字段(带了没有 / 几件)。
2. `Tuning.FABAO` 加表项(Name、Tag、Dmg、Cost、Cd)。
3. `Gear.Items` 加一行:`Id`、`Fabao`(FABAO 键)、`Slot`、`Action`(按键动作 id)、互斥组 `Excl`(如果它替代某件)、`Get/Set`。FABAO 里没有的写进 `Gear.ExtraNames`。
4. 要新按键:`KeyBindTable.Actions` 加一个动作(id、名字、页、生效场合 `BindCtx`、默认键),`Control.cs` 里用 `Pressed("动作id")` 调 `Sim.Key*`,技能栏用 `KeyBinds.Label("动作id")`。
5. 门派默认里有它,就在 `Sects.LoadoutOf` 加上;剧情要给主角,就在该章设 `P.Loadout` 时带上。背包会自动把它算进「已有」。

## 键位表结构

- 动作:`BindAction { Id, Name, Page(基础操作/法宝神通), Ctx(Any/Town/Fight), Default[] }`。默认值 = 原来 `Control.cs` 写死的键(遁 = 左 Shift + 右 Shift,交谈 = E + 回车)。
- 键码:Input System 的 `Key` 枚举名(`W`、`Space`、`Digit1`…)、`Mouse0`~`Mouse4`(左/右/中/后侧/前侧)、`WheelUp`/`WheelDown`。
- 冲突:同一个键且生效场合重叠(`Any` 与谁都重叠;`Town` 与 `Fight` 不重叠,所以 E 可以同时是山门交谈和战斗里的以身合剑)。冲突时玩家选「交换」(对方拿到自己的旧主键)或「取消」。
- 保留键:`Esc`(取消/菜单)、`F2`(开发面板)、`Tab`(跳过剧情/观战切换)。不可改:方向键转视角、御剑时滚轮调速、阵亡后 R 重来、演武场调试键、Enter 战斗指令框。
- 长按/按住类手势(长按左键御剑、按住 R/2 蓄力、按住 K/Q/Z 举盾)由 Sim 的 Press/Release 处理,绑到哪个键就在哪个键上生效。滚轮没有「松开」,绑到滚轮的按住类动作会在停止滚动的下一帧松开。
- 攻击法宝、近身斩/随身剑、锁定 这三个动作绑在鼠标键/滚轮上时,和原来一样只在鼠标锁定时生效(未锁定时左键用来锁定鼠标);改绑到键盘后不受此限。
