using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 邪道 · 雾都线 第五章「皇城」: 入口(第四章胜利后解锁)、开场对白、战斗 HUD(阶段目标: 薄弱处耐久 / 门扇耐久 / 器械 / 破口守势;
    /// 两军人数; 远空斗法倒计时; 指向目标的屏幕标记)、按结局拼接的尾声、胜负面板、AutoShot 指令。
    /// 玩法见 Core/Sim/Sim.Evil5.cs, 场景见 CityScene.cs / CitySkirmish.cs, 攻城外观见 Evil5View.cs。
    /// </summary>
    public partial class GameApp
    {
        StoryLines _se5; string _e5Result = "", _e5Sub = ""; Evil5State _e5For; Evil5View _e5View;
        public StoryLines SE5 { get { if (_se5 == null) { try { var j = ReadData("evil5_lines.json"); if (j != null) _se5 = StoryLines.Parse(j); } catch (Exception e) { Debug.LogWarning("[Qingyun] evil5: " + e.Message); } if (_se5 == null) _se5 = new StoryLines(); } return _se5; } }
        public static bool EvilUnlocked5 => PlayerPrefs.GetInt(Sim.EvilUnlock5Key, 0) > 0;
        const string Evil5Title = "第五章 · 皇城";

        void EnsureEvil5View()
        {
            if (_e5View != null) return;
            var g = new GameObject("QY_Evil5View"); g.transform.SetParent(transform, false); _e5View = g.AddComponent<Evil5View>(); g.AddComponent<Evil5Sky>();      // 远空五位元婴斗法 + 余波预警/落地(Evil5Sky.cs)
        }

        // ------------------------------------------------------------ 入口
        /// <summary>开第五章: 皇城 → 开场对白(外城南门内, 远望北天两团光) → 打穿薄弱处 / 破门 / 清场上墙 / 援军到后拆殿毁核心 → 尾声 → 胜利面板。intro=false 跳过开场对白。</summary>
        public void StartEvil5Chapter(bool intro = true)
        {
            if (Phase == Phase.Net) return;
            Dev.Open = false; Ctl.InputBlocked = false; Hud.BigMessage = ""; Hud.TopText = ""; _evilResult = ""; _evilSub = ""; _e5Result = ""; _e5Sub = ""; _e5For = null;
            FadeThen(() =>
            {
                foreach (var nn in _npcs) if (nn.View != null) nn.View.Destroy(); _npcs.Clear();
                Phase = Phase.Story; Sim.Sandbox = false;
                BeginEvil5Fight();
                Hud.ShowBanner(Evil5Title, 1);
                var L = intro ? SE5.Section("intro") : null;
                if (L != null && L.Count > 0)
                {
                    Sim.Mode = GameMode.Dialogue; Ctl.SetCursor(false);
                    _cineCenter = U.V(new Vec3(0, 14f, 150f));
                    Hud.StartDialogue(L, () => { if (Sim.Evil5On && Sim.Mode == GameMode.Dialogue) { Sim.Mode = GameMode.Fight; Sim.Ready = 3f; } });
                }
                else { Ctl.SetCursor(true); Rig.Snap = true; }
            });
        }

        void BeginEvil5Fight()
        {
            EnsureEvil5View();
            CityRiders.Ensure(transform);      // 骑妖禽的凡人: 鸟背上的骑手 / 箭 / 火罐 / 器械着火(CityRiders.cs)
            CityCrowd.Ensure(transform);      // 两边的凡人军队: 禁军 / 黑甲军批量画, 旗、箭、撞车、云梯(CityCrowd.cs)
            Evil5Ship.Ensure(transform);      // 皇城上空的雾都母舰(血池、血色护罩)与破阵后出舰的血蝠群(Evil5Ship.cs)
            Sim.StoryE5 = SE5;
            Sim.OnFightWon = OnEvil5Won; Sim.OnEvilFailed = OnEvil5Failed; Sim.OnHuntFailed = null;
            Sim.StartFight(Sim.Evil5Kind);
            Rig.Snap = true;
        }

        void OnEvil5Won()
        {
            var E = Sim.Evil5; _e5For = E;
            var outro = Evil5Outro();
            _cineCenter = U.V(CityPlan.Breach + new Vec3(0, 6f, 0));
            Sim.Mode = GameMode.Dialogue; Ctl.SetCursor(false);
            Hud.StartDialogue(outro, () => { _e5For = E; _e5Result = "win"; _e5Sub = Evil5WinText(); Sim.Mode = GameMode.Wait; Ctl.SetCursor(false); });
        }

        void OnEvil5Failed(string text) { _e5For = Sim.Evil5; _e5Result = "fail"; _e5Sub = text ?? ""; Ctl.SetCursor(false); }

        static bool E5Dead(Actor a) => a != null && (a.Dead || a.Gone);

        string Evil5WinText()
        {
            var E = Sim.Evil5; if (E == null) return "正阳门已破，皇城门户洞开。";
            int atk = E.Attackers.Count; string s = "正阳门已破，皇城门户洞开。";
            s += "\n攻城 " + atk + " 人，折损 " + E.AtkFallen + "　· 正道殒命 " + E.DefFallen + "（援兵 " + E.ReinArrived + " 人）";
            s += "\n守城器械拆毁 " + E.MachinesDown + "/" + E.Machines.Count + "　· 用时 " + E5Clock(Sim.FightT);
            var lost = new List<string>(); if (E5Dead(E.Commander)) lost.Add("厉无咎"); if (E5Dead(E.Tujiu)) lost.Add("屠九");
            if (lost.Count > 0) s += "\n折了：" + string.Join("、", lost.ToArray());
            if (E.Boss != null) s += "\n守将秦怀素" + (E5Dead(E.Boss) ? "战死" : "退守承天殿");
            return s;
        }
        static string E5Clock(float sec) { sec = Mathf.Max(0, sec); int m = (int)(sec / 60), ss = (int)(sec % 60); return m + ":" + ss.ToString("00"); }

        /// <summary>尾声: 收尾 → 秦怀素生死 → 屠九阵亡 → 折损轻重 → 拆器械 → 结语。屠九 / 厉无咎死了, 他们的台词改由雾都弟子 / 雾都执事来说。</summary>
        List<DialogueLine> Evil5Outro()
        {
            var L = SE5; var E = Sim.Evil5; var outl = new List<DialogueLine>();
            bool tuDead = E != null && E5Dead(E.Tujiu), liDead = E != null && E5Dead(E.Commander);
            void Add(string key)
            {
                var sec = L.Section(key); if (sec == null) return;
                foreach (var l in sec)
                {
                    string who = l.Who;
                    if (tuDead && who == "屠九" && key != "end_tujiu_dead") who = "雾都弟子";
                    if (liDead && who == "厉无咎") who = "雾都执事";
                    outl.Add(new DialogueLine(who, l.Text));
                }
            }
            Add("end_base");
            if (E != null)
            {
                if (E.Boss != null) Add(E5Dead(E.Boss) ? "end_boss_dead" : "end_boss_alive");
                if (tuDead) Add("end_tujiu_dead");
                Add(E.AtkFallen * 2 >= Mathf.Max(1, E.Attackers.Count) ? "end_heavy" : "end_light");
                if (E.MachinesDown >= 5) Add("end_machines");
            }
            Add("epilogue");
            if (outl.Count == 0) outl.Add(new DialogueLine("墨寒", "门开了。"));
            return outl;
        }

        void Evil5Retry() { _e5Result = ""; _e5Sub = ""; _e5For = null; Hud.BigMessage = ""; Phase = Phase.Story; BeginEvil5Fight(); Ctl.SetCursor(true); }
        void Evil5Back() { _e5Result = ""; _e5Sub = ""; _e5For = null; Sim.ExitHunt(); Sim.OnEvilFailed = null; _titleMenu = "evil"; ToTitle(); }

        // ------------------------------------------------------------ HUD
        static readonly string[] E5PhaseName = { "一 · 打穿阵法薄弱处", "二 · 破正阳门", "三 · 杀进皇宫", "破城" };
        static readonly string[] E5EyeShort = { "西 · 薄弱处", "南 · 薄弱处", "东 · 薄弱处" };
        static readonly string[] E5MachName = { "床弩", "符箭塔", "法炮" };

        void Bar(Rect r, float k, Color c, string label = null)
        {
            Hud.Box(r, new Color(0, 0, 0, .6f));
            Hud.Box(new Rect(r.x + 1, r.y + 1, (r.width - 2) * Mathf.Clamp01(k), r.height - 2), c);
            if (label != null) Hud.Text(r, label, Hud.Small, Color.white, TextAnchor.MiddleCenter);
        }

        /// <summary>OnGUI 每帧: 只在邪道第五章里画。</summary>
        void DrawEvil5Hud()
        {
            if (Sim == null || Phase == Phase.Title || Phase == Phase.Map || !Sim.Evil5On || Sim.Evil5 == null) return;
            var E = Sim.Evil5; var P = Local; float W = Screen.width, H = Screen.height, s = Mathf.Clamp(H / 900f, .7f, 1.5f), t = Time.unscaledTime;
            bool fight = (Sim.Mode == GameMode.Fight || Sim.Mode == GameMode.Dead) && !Hud.InDialogue;
            bool result = _e5Result.Length > 0 && _e5For == E;
            if (fight && !result)
            {
                // —— 顶部: 远空斗法倒计时 + 守将血条 ——
                float left = E5.TIME_LIMIT - Sim.FightT; bool urgent = left < 60;
                {
                    float bw = 420 * s, bx = (W - bw) * .5f, by = 14 * s;
                    Hud.Text(new Rect(bx, by, bw, 24 * s), "远空斗法　" + E5Clock(left), Hud.Label, urgent ? new Color(1f, .35f + .25f * Mathf.Sin(t * 8), .3f) : new Color(1f, .85f, .7f), TextAnchor.MiddleCenter);
                    var r = new Rect(bx, by + 26 * s, bw, 6 * s); Hud.Box(r, new Color(0, 0, 0, .55f));
                    float k = Mathf.Clamp01(left / E5.TIME_LIMIT); float half = r.width * .5f;
                    Hud.Box(new Rect(r.x + half - half * k, r.y + 1, half * k, r.height - 2), new Color(.45f, .95f, .8f, .9f));      // 青光
                    Hud.Box(new Rect(r.x + half, r.y + 1, half * k, r.height - 2), urgent ? new Color(.6f, .15f, .12f, .9f) : new Color(.95f, .2f, .15f, .9f));      // 血光
                }
                if (E.Boss != null && !E5Dead(E.Boss))
                {
                    var B = E.Boss; float bw = 520 * s, bx = (W - bw) * .5f, by = 58 * s;
                    Hud.Text(new Rect(bx, by, bw, 22 * s), "守将 · " + B.Name, Hud.Label, new Color(.75f, .9f, 1f), TextAnchor.MiddleLeft);
                    var r = new Rect(bx, by + 22 * s, bw, 12 * s); Bar(r, B.Hp / Mathf.Max(1, B.MaxHp), new Color(.4f, .7f, 1f)); Hud.Frame(r, new Color(.6f, .8f, 1f), 1.2f);
                }

                // —— 左: 阶段目标 ——
                float lx = 18 * s, ly = H * .24f, lw = 310 * s;
                bool coreRow = E.Phase >= 1 && E.Phase < 3 && !E.HallDown && Sim.CoreIntegrity < .999f;      // 血蝠从门窗钻进殿里啃核心(Sim.Evil5.Bats.cs): 殿没塌也显示核心耐久
                int rows = (E.Phase == 0 ? 3 : 2) + (coreRow ? 1 : 0);
                var lp = new Rect(lx, ly, lw, (64 + rows * 30 + 74) * s); Hud.Box(lp, new Color(.06f, .03f, .04f, .74f)); Hud.Frame(lp, new Color(.78f, .25f, .25f, .8f), 1.2f);
                Hud.Text(new Rect(lx + 10 * s, ly + 4 * s, lw - 20 * s, 24 * s), "皇城 · " + E5PhaseName[Mathf.Clamp(E.Phase, 0, 3)], Hud.Label, new Color(1f, .72f, .6f));
                float y = ly + 32 * s;
                string goal;
                if (E.Phase == 0)
                {
                    goal = "打穿罩面上三处阵法薄弱处（发暗的裂隙），大阵自破";
                    for (int i = 0; i < 3; i++)
                    {
                        var e = E.Eyes[i]; bool dn = e == null || e.State == StructState.Destroyed; float hp = e == null ? 0 : e.Hp / Mathf.Max(1, e.MaxHp);
                        Hud.Text(new Rect(lx + 10 * s, y, 96 * s, 18 * s), E5EyeShort[i], Hud.Small, dn ? new Color(.6f, .55f, .5f) : (P != null && P.SiegePost == i ? new Color(1f, .9f, .55f) : new Color(1f, .88f, .8f)));
                        var r = new Rect(lx + 108 * s, y + 4 * s, lw - 128 * s, 11 * s);
                        if (dn) Hud.Text(new Rect(r.x, y, r.width, 18 * s), "已碎", Hud.Small, new Color(1f, .5f, .4f), TextAnchor.MiddleCenter);
                        else Bar(r, hp, Color.Lerp(new Color(.9f, .3f, .2f), new Color(1f, .78f, .3f), hp));
                        y += 30 * s;
                    }
                }
                else if (E.Phase == 1)
                {
                    goal = "轰开正阳门（站在护城河外出手）\n墙头器械可以先拆";
                    var d = E.Door; float hp = d == null ? 0 : d.Hp / Mathf.Max(1, d.MaxHp);
                    Hud.Text(new Rect(lx + 10 * s, y, 96 * s, 18 * s), "正阳门", Hud.Small, new Color(1f, .88f, .8f));
                    Bar(new Rect(lx + 108 * s, y + 4 * s, lw - 128 * s, 11 * s), hp, new Color(.8f, .25f, .15f), Mathf.RoundToInt(hp * 100) + "%"); y += 30 * s;
                    int alive = E.Machines.Count - E.MachinesDown;
                    Hud.Text(new Rect(lx + 10 * s, y, lw - 20 * s, 18 * s), "守城器械　剩 " + alive + " / " + E.Machines.Count + "（已拆 " + E.MachinesDown + "）", Hud.Small, alive > 0 ? new Color(1f, .8f, .6f) : new Color(.7f, 1f, .75f)); y += 30 * s;
                }
                else
                {
                    var X = Sim.Evil5Mortals; var r = new Rect(lx + 10 * s, y + 2 * s, lw - 20 * s, 16 * s);
                    if (E.Phase >= 3) { goal = "皇城已破"; y += 30 * s; }
                    else if (!E.Retreat)
                    {   // 门破: 援军百人队门破即到、直奔承天殿(策划 2026-12-06「援军早到, 破门就有援军顶上」); 盾枪清场 → 上墙; 守满 HOLD_T 秒正道退守承天殿
                        goal = X != null && X.Cleared ? "黑甲兵上墙杀弓手、拆器械\n援军百人队已压向皇宫" : "盾枪进门清场，顶住禁军骑兵反冲锋\n援军百人队已压向皇宫";
                        float k = E.HoldT / Mathf.Max(.1f, E5.HOLD_T);
                        Bar(r, k, new Color(.85f, .3f, .22f), "正道撑不住了　" + Mathf.CeilToInt(Mathf.Max(0, E5.HOLD_T - E.HoldT)) + " 秒后退守承天殿"); Hud.Frame(r, new Color(.95f, .5f, .4f), 1f); y += 30 * s;
                    }
                    else if (!E.HallDown)
                    {
                        goal = "正道退守承天殿——拆塌主殿\n（断柱 / 毁屋架 / 凿台基）";
                        float k = Sim.HallIntegrity;
                        Bar(r, k, new Color(.8f, .55f, .25f), "承天殿　" + Mathf.RoundToInt(k * 100) + "%"); Hud.Frame(r, new Color(.95f, .7f, .4f), 1f); y += 30 * s;
                    }
                    else
                    {
                        goal = "毁掉阵法核心\n（只有你的魔功破得开）";
                        float k = Sim.CoreIntegrity;
                        Bar(r, k, new Color(1f, .78f, .3f), "阵法核心　" + Mathf.RoundToInt(k * 100) + "%"); Hud.Frame(r, new Color(1f, .85f, .5f), 1f); y += 30 * s;
                    }
                    y += 6 * s;
                }
                if (coreRow)
                {
                    float k = Sim.CoreIntegrity; var r = new Rect(lx + 10 * s, y + 2 * s, lw - 20 * s, 16 * s);
                    Bar(r, k, new Color(.85f, .12f, .14f), "阵法核心（血蝠噬阵）　" + Mathf.RoundToInt(k * 100) + "%"); Hud.Frame(r, new Color(1f, .4f, .4f), 1f); y += 30 * s;
                }
                Hud.Text(new Rect(lx + 10 * s, y, lw - 20 * s, 40 * s), goal, Hud.Small, new Color(1f, .9f, .72f)); y += 42 * s;
                // 两军
                int au = E.AttackersAlive, du = E.DefendersAlive; float tot = Mathf.Max(1, au + du);
                var ar = new Rect(lx + 10 * s, y, lw - 20 * s, 10 * s); Hud.Box(ar, new Color(0, 0, 0, .6f));
                Hud.Box(new Rect(ar.x + 1, ar.y + 1, (ar.width - 2) * au / tot, ar.height - 2), au < E5.ROUT_N + 6 ? new Color(1f, .35f, .2f) : new Color(.8f, .2f, .25f));
                Hud.Box(new Rect(ar.x + 1 + (ar.width - 2) * au / tot, ar.y + 1, (ar.width - 2) * du / tot, ar.height - 2), new Color(.35f, .6f, .9f));
                string rein = E.NextReinT > Sim.FightT && E.NextReinT - Sim.FightT < 30 ? "　· 援兵 " + Mathf.CeilToInt(E.NextReinT - Sim.FightT) + " 秒" : "";
                Hud.Text(new Rect(lx + 10 * s, y + 12 * s, lw - 20 * s, 18 * s), "攻城 " + au + "　守城 " + du + rein + (au < E5.ROUT_N + 6 ? "　· 将溃！" : ""), Hud.Small, new Color(.9f, .88f, .86f));

                // —— 右: 同伴 ——
                {
                    float px = W - 220 * s, py = H * .26f, pw = 200 * s;
                    var pr = new Rect(px, py, pw, 72 * s); Hud.Box(pr, new Color(.05f, .03f, .04f, .65f));
                    float ry = py + 8 * s;
                    foreach (var a in new[] { E.Commander, E.Tujiu })
                    {
                        if (a == null) continue; bool dead = E5Dead(a);
                        Hud.Text(new Rect(px + 8 * s, ry, 64 * s, 18 * s), a.Name, Hud.Small, dead ? new Color(.55f, .5f, .5f) : new Color(1f, .85f, .82f));
                        var hb = new Rect(px + 74 * s, ry + 5 * s, pw - 84 * s, 8 * s);
                        if (dead) Hud.Text(new Rect(hb.x, ry, hb.width, 18 * s), "殁", Hud.Small, new Color(1f, .4f, .35f), TextAnchor.MiddleCenter);
                        else Bar(hb, a.Hp / Mathf.Max(1, a.MaxHp), new Color(.78f, .25f, .3f));
                        ry += 26 * s;
                    }
                }

                // —— 目标标记 ——
                if (P != null && E.Phase < 3)
                {
                    var o = E.HallDown ? CityPlan.CorePos : Sim.Evil5Objective(P.SiegePost);
                    string lab = E.Phase == 0 ? "薄弱处" : E.Phase == 1 ? "正阳门" : E.HallDown ? "阵法核心" : E.Retreat ? "承天殿" : "门内广场";
                    WorldMark(new Vec3(o.X, E.Phase == 1 ? CityPlan.GateDoorH + 2 : E.HallDown ? 7 : 12, o.Z), lab + " " + Mathf.RoundToInt(HDistXZ(P.Pos, o)) + "米", new Color(1f, .8f, .35f), s);
                }
                // —— 器械锁定预警 ——
                if (P != null)
                    foreach (var m in E.Machines)
                        if (m.Alive && m.AimT > 0 && m.Tgt == P)
                        {
                            string w = m.Kind == 2 ? "法炮罩住你了！出红圈" : m.Kind == 0 ? "床弩锁定你！横移" : "符箭塔瞄你！闪开";
                            Hud.Text(new Rect(0, H * .7f, W, 32 * s), w, Hud.Title, new Color(1f, .55f + .25f * Mathf.Sin(t * 14), .3f), TextAnchor.MiddleCenter);
                            break;
                        }
            }

            // —— 胜负 ——
            if (result)
            {
                bool win = _e5Result == "win";
                Hud.Box(new Rect(0, 0, W, H), new Color(0, 0, 0, .45f));
                var r = new Rect(W * .5f - 330 * s, H * .5f - 170 * s, 660 * s, 340 * s); Hud.Box(r, new Color(.05f, .04f, .05f, .95f)); Hud.Frame(r, win ? new Color(.86f, .7f, .3f) : new Color(.8f, .2f, .2f), 2);
                Hud.Text(new Rect(r.x, r.y + 16 * s, r.width, 70 * s), win ? "皇城已破" : "攻城失败", Hud.Big, win ? new Color(1f, .85f, .45f) : new Color(.95f, .3f, .25f), TextAnchor.MiddleCenter);
                var ws = Hud.Sized(Hud.Label, Mathf.RoundToInt(16 * s), true);
                Hud.Text(new Rect(r.x + 30 * s, r.y + 92 * s, r.width - 60 * s, 140 * s), _e5Sub, ws, new Color(.92f, .9f, .85f), TextAnchor.MiddleCenter);
                float by = r.yMax - 76 * s, bw = 170 * s, bh = 50 * s;
                if (Button(new Rect(r.x + 60 * s, by, bw, bh), win ? "再来一次" : "重来")) Evil5Retry();
                if (Button(new Rect(r.xMax - 60 * s - bw, by, bw, bh), "返回邪道线")) Evil5Back();
            }
            else if (Sim.Mode == GameMode.Dead)
            {
                float bw = 150 * s, bh = 44 * s, by = H * .4f + 140;
                if (Button(new Rect(W * .5f - bw - 12 * s, by, bw, bh), "重来")) Evil5Retry();
                if (Button(new Rect(W * .5f + 12 * s, by, bw, bh), "返回")) Evil5Back();
            }
        }

        // ------------------------------------------------------------ 开发 / 截图(AutoShot)
        /// <summary>
        /// AutoShot 指令: evil5 [intro] 开第五章(默认跳过开场对白) / ev5info / ev5eyes [n](打穿前 n 处薄弱处, 缺省全部) / ev5gate(打破门扇) /
        /// ev5hold [秒](门破后计时, 到 HOLD_T 正道撤离; 援军门破即到) / ev5hall(援军到 + 拆塌承天殿, 露出阵法核心) / ev5win(拆殿 + 毁核心) / ev5tp x z [高] 墨寒瞬移 / ev5cam 预设(overview | eyes | gate | breach | wall | duel | skirmish | palace | troops …) /
        /// ev5time 秒(把战斗时间拨到) / ev5fly(下一帧起飞一趟元婴掠空) / ev5fly cam [抬头弧度](镜头转向掠空的人) / ev5skip / ev5menu / ev5unlock [0] / ev5perf(画面统计)。
        /// </summary>
        public string Evil5Shot(string[] a)
        {
            string c = a[0];
            if (c == "evil5")
            {
                bool intro = a.Length > 1 && a[1] == "intro";
                if (intro) { StartEvil5Chapter(true); return ""; }
                Dev.Open = false; Hud.BigMessage = ""; _e5Result = ""; _e5For = null; Phase = Phase.Story; Sim.Sandbox = false;
                BeginEvil5Fight(); Sim.Ready = 0; Ctl.SetCursor(true);
                return "";
            }
            if (c == "ev5skip") { Hud.SkipDialogue(); return ""; }
            if (c == "ev5menu") { _titleMenu = "evil"; ToTitle(); return ""; }
            if (c == "ev5unlock") { PlayerPrefs.SetInt(Sim.EvilUnlock5Key, a.Length > 1 && a[1] == "0" ? 0 : 1); PlayerPrefs.Save(); return ""; }
            var E = Sim.Evil5; if (E == null || !Sim.Evil5On) return "no evil5 | ";
            var P = Sim.Player;
            switch (c)
            {
                case "ev5info":
                    {
                        int mAim = 0; foreach (var m in E.Machines) if (m.Alive && m.AimT > 0) mAim++;
                        int shots = 0; foreach (var sh in E.Shots) if (sh.On) shots++;
                        return "ev5 ph=" + E.Phase + " dome=" + E.DomeOn + " eyes=" + E.EyesAlive + " door=" + (E.Door != null ? E.Door.Hp.ToString("0") : "-") + " mach=" + (E.Machines.Count - E.MachinesDown) + " aim=" + mAim + " shots=" + shots
                            + " hold=" + E.HoldT.ToString("0.0") + " retreat=" + E.Retreat + " hall=" + Sim.HallIntegrity.ToString("0.00") + " core=" + Sim.CoreIntegrity.ToString("0.00") + " atk=" + E.AttackersAlive + " def=" + E.DefendersAlive + " rein=" + E.ReinArrived
                            + " actors=" + Sim.Actors.Count + " t=" + Sim.FightT.ToString("0") + " P=" + P.Pos + " hp=" + P.Hp.ToString("0") + " mode=" + Sim.Mode + " won=" + E.Won + " fail=" + E.Fail + " | ";
                    }
                case "ev5eyes":
                    {
                        int n = a.Length > 1 ? int.Parse(a[1]) : 3;
                        for (int i = 0; i < 3 && n > 0; i++) { var e = E.Eyes[i]; if (e == null || e.State == StructState.Destroyed) continue; Sim.DamageStructure(e, e.Hp + 10, P); n--; }
                        return "";
                    }
                case "ev5gate":
                    if (E.DomeOn) foreach (var e in E.Eyes) if (e != null && e.State != StructState.Destroyed) Sim.DamageStructure(e, e.Hp + 10, P);
                    if (E.Door != null && E.Door.State != StructState.Destroyed) { if (E.Phase < 1) return "dome still up (run again next frame) | "; Sim.DamageStructure(E.Door, E.Door.Hp + 10, P); }
                    return "";
                case "ev5hold":
                    if (E.Phase != 2) return "not holding | ";
                    E.HoldT = a.Length > 1 ? float.Parse(a[1]) : E5.HOLD_T * .5f; return "";
                case "ev5hall": case "ev5win":
                    if (E.Phase != 2) return "gate not open | ";
                    if (!E.Retreat) { E.HoldT = MathF.Max(E.HoldT, E5.HOLD_T - .05f); return "retreat starts next frame (run again) | "; }
                    foreach (var hp in E.Hall) if (hp.Name.Contains("柱") && hp.State != StructState.Destroyed) Sim.HallDamage(hp, hp.Hp + 1, P, new Vec3(hp.X, 3, hp.Z));
                    if (c == "ev5win" && E.Core != null) Sim.CoreDamage(E.Core.Hp + 1, P, CityPlan.CorePos);
                    return "";
                case "ev5time":
                    Sim.FightT = a.Length > 1 ? float.Parse(a[1]) : E5.TIME_LIMIT - 61; return "";
                case "ev5fly":      // ev5fly: 下一帧起飞一趟元婴掠空 / ev5fly cam [抬头弧度]: 镜头转向正在掠空的那位(截图用)
                    if (a.Length > 1 && a[1] == "cam")
                    {
                        if (!Sim.Evil5FlyPos(0, out var fp)) return "not flying | ";
                        var d = fp - P.Chest; float hz = MathF.Sqrt(d.X * d.X + d.Z * d.Z);
                        Ctl.Yaw = MathF.Atan2(-d.X, -d.Z);      // Sim.AimFrom: 方向 = (-sin yaw, ·, -cos yaw)
                        Ctl.Pitch = a.Length > 2 ? float.Parse(a[2]) : Mathf.Clamp(MathF.Atan2(d.Y, hz), -1.1f, 1.15f);
                        return "flyer " + fp + " | ";
                    }
                    E.NextFlyT = Sim.FightT; return "fly next frame | ";
                case "ev5tp":
                    {
                        float x = float.Parse(a[1]), z = float.Parse(a[2]), h = a.Length > 3 ? float.Parse(a[3]) : 0, g = CityPlan.Height(x, z);
                        P.Pos = new Vec3(x, g + h, z); P.Fly = h > .5f; P.OnGround = !P.Fly; P.Vel = Vec3.Zero; Rig.Snap = true; return "";
                    }
                case "ev5shock":
                    {   // ev5shock kind [x z] [warn]: 立刻起一道余波预警(0 血雾 / 1 拳罡 / 2 雷光), 缺省落在墨寒前方 10 米; warn = 预警秒数(截预警画面时可拉长)
                        int k = a.Length > 1 ? int.Parse(a[1]) : 1; float x, z;
                        if (a.Length > 3) { x = float.Parse(a[2]); z = float.Parse(a[3]); } else { x = P.Pos.X + MathF.Sin(P.Yaw) * 10; z = P.Pos.Z + MathF.Cos(P.Yaw) * 10; }
                        float w = a.Length > 4 ? float.Parse(a[4]) : E5Sky.WARN;
                        var s = new E5Shock { Kind = k, Src = k == 0 ? 0 : k == 1 ? 2 : 4, Pos = new Vec3(x, MathF.Max(0, Sim.Env.TerrainH(x, z)), z), Dir = new Vec3(1, 0, 0), WarnT = w, WarnMax = w };
                        s.R = k == 0 ? E5Sky.FOG_R : k == 1 ? E5Sky.FIST_R : E5Sky.BOLT_W * .5f; s.Len = k == 2 ? E5Sky.BOLT_LEN : 0;
                        E.ShockWarn.Add(s); return "";
                    }
                case "ev5cam":
                    {
                        // 预设镜头: 把墨寒放到取景点(悬空), 朝向目标; 截图用
                        string pr = a.Length > 1 ? a[1] : "overview"; Vec3 at, look;
                        switch (pr)
                        {
                            case "eyes": at = new Vec3(0, 34, 150); look = new Vec3(0, 20, 0); break;
                            case "gate": at = new Vec3(18, 12, 70); look = new Vec3(0, 12, 8); break;
                            case "breach": at = new Vec3(-14, 10, 40); look = CityPlan.Breach + new Vec3(0, 3, 0); break;
                            case "weak": at = new Vec3(10, 12, 100); look = new Vec3(0, 5, 70); break;      // 南薄弱处(罩外看罩面)
                            case "core": at = new Vec3(18, 26, -80); look = new Vec3(0, 3, -112); break;      // 殿前看承天殿 / 阵法核心
                            case "wall": at = new Vec3(-30, 22, 46); look = new Vec3(-34, 15, 10); break;
                            case "duel": at = new Vec3(0, 30, 80); look = new Vec3(0, 215, -560); break;
                            case "gateback": at = new Vec3(3, 5, -16); look = new Vec3(0, 5, 10); break;      // 正阳门背面(城内)
                            case "skirmish": at = new Vec3(-150, 9, 128); look = new Vec3(-150, 1, 100); break;
                            case "palace": at = new Vec3(0, 40, 30); look = new Vec3(0, 6, -110); break;
                            case "ship": at = new Vec3(24, 14, 215); look = E5Bat.SHIP + new Vec3(0, 6, 0); break;      // 外城远看母舰(罩外)
                            case "shipup": at = new Vec3(14, 5, 2); look = E5Bat.SHIP + new Vec3(0, -6, 0); break;      // 城里仰看母舰(隔着大阵罩)
                            case "batsout": at = E5Bat.SHIP + new Vec3(46, -34, 72); look = E5Bat.SHIP + new Vec3(0, -24, 0); break;      // 破阵那一刻: 侧下方看血蝠群从船底涌出
                            case "skyup": at = new Vec3(14, 3, -16); look = new Vec3(0, 66, -52); break;      // 门内广场仰看: 母舰底下、头顶上的蝠群(遮天蔽日)
                            case "batcore": at = new Vec3(28, 15, -76); look = new Vec3(0, 5, -100); break;      // 殿前斜上方: 扑核心的蝠群停在承天殿门窗外往里钻
                            case "troops": at = new Vec3(16, 44, -58); look = new Vec3(0, 6, -100); break;      // 中和殿南边高处斜看: 阴气索从母舰垂到殿前 / 殿两侧, 骨卒影卒成队往殿门涌, 头顶是蝠群: 阴气索从母舰垂到殿前、骨卒影卒成队往殿门涌, 头顶是蝠群
                            case "bats":      // 破阵后看血蝠群: 有在场的群就对着最高的那一群(刚出舰), 否则看母舰底下
                                {
                                    E5Swarm best = null; if (Sim.E5Bats != null) foreach (var s in Sim.E5Bats.Swarms) if (!s.Done && (best == null || s.A.Pos.Y > best.A.Pos.Y)) best = s;
                                    if (best != null) { look = best.A.Chest; at = look + new Vec3(14, -4, 26); if (at.Y < 4) at.Y = 4; }
                                    else { at = new Vec3(30, 40, 60); look = E5Bat.SHIP + new Vec3(0, -40, 10); }
                                    break;
                                }
                            default: at = new Vec3(0, 90, 300); look = new Vec3(0, 0, -40); break;
                        }
                        // weak / core: 固定机位(AutoShot.CamAt)看目标, 墨寒放到机位身后, 不挡镜头; 其余预设照旧跟着墨寒
                        AutoShot.CamAt = false;
                        if (pr == "ship" || pr == "shipup" || pr == "bats" || pr == "batsout" || pr == "skyup" || pr == "batcore" || pr == "troops")
                        {   // 母舰: 固定机位看船, 墨寒放到机位身后
                            AutoShot.CamAt = true; AutoShot.CamAtP = U.V(at); AutoShot.CamAtT = U.V(look); AutoShot.CamAtFov = pr == "ship" ? 50 : 0;
                            var back = (at - look).Normalized(); at = at + back * 6f + new Vec3(0, 1, 0);
                        }
                        if (pr == "weak" || pr == "core")
                        {
                            if (pr == "weak") { at = new Vec3(9, 7, 90); look = new Vec3(0, 4.8f, 70); }      // 南薄弱处: 罩外斜前方, 平视罩面那块暗斑
                            else { at = new Vec3(9, 9, -98); look = CityPlan.CorePos + new Vec3(0, 2.6f, 0); }      // 阵法核心: 殿前斜上方(殿塌后露出)
                            AutoShot.CamAt = true; AutoShot.CamAtP = U.V(at); AutoShot.CamAtT = U.V(look); AutoShot.CamAtFov = 0;
                            var back = (at - look).Normalized(); at = at + back * 6f + new Vec3(0, 1, 0);      // 墨寒在机位身后
                        }
                        P.Pos = at; P.Fly = true; P.OnGround = false; P.Vel = Vec3.Zero;
                        var d = look - at; P.Yaw = MathUtil.LookYaw(d.X, d.Z); P.Input.CamYaw = P.Yaw + MathF.PI; P.Input.CamPitch = MathF.Atan2(d.Y, MathF.Sqrt(d.X * d.X + d.Z * d.Z));
                        Rig.Snap = true; return "";
                    }
                case "ev5perf":
                    {
                        var k = _sceneRoot != null ? _sceneRoot.GetComponentInChildren<CitySkirmish>() : null; var f = _sceneRoot != null ? _sceneRoot.GetComponent<CityFires>() : null;
                        return "ev5perf skirmish=" + (k != null ? k.Instances + " inst / drawn " + k.DrawnInstances + " in " + k.DrawnClusters + " clusters" : "off") + " fires=" + (f != null ? f.Count : 0) + " bats=" + Evil5Ship.DrawnBats + (Sim.E5Bats != null ? " swarms=" + Sim.E5Bats.Alive : "") + " troops=" + Evil5Ship.DrawnTroops + (Sim.E5Bats != null ? "/" + Sim.E5Bats.TroopsAlive : "") + " ropes=" + Evil5Ship.DrawnRopes + " | ";
                    }
            }
            return "";
        }
    }
}
