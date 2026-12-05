using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 邪道 · 雾都线 第四章「断云谷 · 夺丹」: 入口(第三章胜利后解锁)、开场对白、战斗 HUD(行迹 / 目标 / 困兽旗与污旗 / 妖丹读条 / 垭口距离 / 两方名单)、
    /// 按结局拼接的尾声(是否露脸 / 裴云舒生死 / 正道折损 / 污旗 / 亲手所杀 / 同伴阵亡)、胜负面板、AutoShot 指令。玩法见 Core/Sim/Sim.Evil4.cs。
    /// </summary>
    public partial class GameApp
    {
        StoryLines _se4; string _e4Result = "", _e4Sub = ""; Evil4State _e4For; Evil4View _e4View;
        public StoryLines SE4 { get { if (_se4 == null) { try { var j = ReadData("evil4_lines.json"); if (j != null) _se4 = StoryLines.Parse(j); } catch (Exception e) { Debug.LogWarning("[Qingyun] evil4: " + e.Message); } if (_se4 == null) _se4 = new StoryLines(); } return _se4; } }
        public static bool EvilUnlocked4 => PlayerPrefs.GetInt(Sim.EvilUnlock4Key, 0) > 0;
        const string Evil4Title = "第四章 · 断云谷夺丹";

        void EnsureEvil4View()
        {
            if (_e4View != null) return;
            var g = new GameObject("QY_Evil4View"); g.transform.SetParent(transform, false); _e4View = g.AddComponent<Evil4View>();
        }

        // ------------------------------------------------------------ 入口
        /// <summary>开第四章: 断云谷 → 开场对白(西岭岚气里) → 潜伏 / 截杀 / 夺丹 / 脱身 → 尾声 → 胜利面板。intro=false 跳过开场对白(重来 / 截图)。</summary>
        public void StartEvil4Chapter(bool intro = true)
        {
            if (Phase == Phase.Net) return;
            Dev.Open = false; Ctl.InputBlocked = false; Hud.BigMessage = ""; Hud.TopText = ""; _evilResult = ""; _evilSub = ""; _e4Result = ""; _e4Sub = ""; _e4For = null;
            FadeThen(() =>
            {
                foreach (var nn in _npcs) if (nn.View != null) nn.View.Destroy(); _npcs.Clear();
                Phase = Phase.Story; Sim.Sandbox = false;
                BeginEvil4Fight();
                Hud.ShowBanner(Evil4Title, 1);
                var L = intro ? SE4.Section("intro") : null;
                if (L != null && L.Count > 0)
                {
                    Sim.Mode = GameMode.Dialogue; Ctl.SetCursor(false);
                    var sp = E4.LurkSpawn; _cineCenter = U.V(new Vec3(sp.X * .6f, BeastValley.Height(sp.X * .6f, sp.Z * .6f) + 6f, sp.Z * .6f));
                    Hud.StartDialogue(L, () => { if (Sim.Evil4On && Sim.Mode == GameMode.Dialogue) { Sim.Mode = GameMode.Fight; Sim.Ready = 3f; } });
                }
                else { Ctl.SetCursor(true); Rig.Snap = true; }
            });
        }

        void BeginEvil4Fight()
        {
            EnsureEvil4View();
            Sim.Story4 = S4; Sim.StoryE4 = SE4;
            Sim.OnFightWon = OnEvil4Won; Sim.OnEvilFailed = OnEvil4Failed; Sim.OnHuntFailed = null;
            Sim.StartFight(Sim.Evil4Kind);
            Rig.Snap = true;
        }

        void OnEvil4Won()
        {
            var E = Sim.Evil4; _e4For = E;
            var outro = Evil4Outro();
            var p = E4.Exit; _cineCenter = U.V(new Vec3(p.X, BeastValley.Height(p.X, p.Z) + 4f, p.Z));
            Sim.Mode = GameMode.Dialogue; Ctl.SetCursor(false);
            Hud.StartDialogue(outro, () => { _e4For = E; _e4Result = "win"; _e4Sub = Evil4WinText(); Sim.Mode = GameMode.Wait; Ctl.SetCursor(false); PlayerPrefs.SetInt(Sim.EvilUnlock5Key, 1); PlayerPrefs.Save(); });
        }

        void OnEvil4Failed(string text) { _e4For = Sim.Evil4; _e4Result = "fail"; _e4Sub = text ?? ""; Ctl.SetCursor(false); }

        string Evil4WinText()
        {
            var E = Sim.Evil4; var Hs = Sim.Hunt; if (E == null || Hs == null) return "撼山兕的妖丹，揣进了你怀里。";
            string s = "撼山兕的妖丹，揣进了你怀里。" + (E.SeenBeforeGrab ? "" : "\n正道到最后也没看清你的脸。");
            s += "\n" + Qingyun.Core.E4.LeadName + (Hs.Fallen.Contains(Qingyun.Core.E4.LeadName) ? "殒命谷中" : "生还") + "　· 正道殒命 " + Hs.Fallen.Count + " 人" + (E.KilledByUs.Count > 0 ? "（死于你手：" + string.Join("、", E.KilledByUs.ToArray()) + "）" : "");
            if (E.Taints > 0) s += "　· 污旗 " + E.Taints + " 面";
            if (E.AlliesLost.Count > 0) s += "\n折了：" + string.Join("、", E.AlliesLost.ToArray());
            return s;
        }

        /// <summary>尾声: 收尾 → (屠九阵亡) → 是否露脸 → 裴云舒生死 → 折损过半 → 污旗 → 亲手所杀 → 血羽鸦 → 结语。屠九死了, 他的台词改由雾都接应来说。</summary>
        List<DialogueLine> Evil4Outro()
        {
            var L = SE4; var E = Sim.Evil4; var Hs = Sim.Hunt; var outl = new List<DialogueLine>();
            bool tuDead = E != null && E.AlliesLost.Contains("屠九");
            void Add(string key, string arg = null)
            {
                var sec = L.Section(key); if (sec == null) return;
                foreach (var l in sec)
                {
                    string who = l.Who; if (tuDead && who == "屠九" && key != "end_tujiu_dead") who = "雾都接应";
                    outl.Add(new DialogueLine(who, arg != null ? l.Text.Replace("{0}", arg) : l.Text));
                }
            }
            Add("end_base");
            if (E != null && Hs != null)
            {
                if (tuDead) Add("end_tujiu_dead");
                Add(E.SeenBeforeGrab ? "end_seen" : "end_unseen");
                Add(Hs.Fallen.Contains(Qingyun.Core.E4.LeadName) ? "end_lin_dead" : "end_lin_alive");
                if (Hs.Fallen.Count >= 3) Add("end_heavy");
                if (E.Taints > 0) Add("end_taint");
                var mine = E.KilledByUs.FindAll(n => n != Qingyun.Core.E4.LeadName);      // 裴云舒之死已在上面单说
                if (mine.Count > 0) Add("end_killed", string.Join("、", mine.ToArray()));
                if (E.AlliesLost.Contains("血羽鸦")) Add("end_crow_dead");
            }
            Add("epilogue");
            if (outl.Count == 0) outl.Add(new DialogueLine("墨寒", "这颗丹，归风雨楼了。"));
            return outl;
        }

        void Evil4Retry() { _e4Result = ""; _e4Sub = ""; _e4For = null; Hud.BigMessage = ""; Phase = Phase.Story; BeginEvil4Fight(); Ctl.SetCursor(true); }
        void Evil4Back() { _e4Result = ""; _e4Sub = ""; _e4For = null; Sim.ExitHunt(); Sim.OnEvilFailed = null; _titleMenu = "evil"; ToTitle(); }

        // ------------------------------------------------------------ HUD
        static readonly string[] E4PlateShort = { "左肩", "右肩", "背脊", "尾根" };
        /// <summary>OnGUI 每帧: 只在邪道第四章里画。</summary>
        void DrawEvil4Hud()
        {
            if (Sim == null || Phase == Phase.Title || Phase == Phase.Map || !Sim.Evil4On) return;
            var E = Sim.Evil4; var Hs = Sim.Hunt; var P = Local; float W = Screen.width, H = Screen.height, s = Mathf.Clamp(H / 900f, .7f, 1.5f), t = Time.unscaledTime;
            bool fight = (Sim.Mode == GameMode.Fight || Sim.Mode == GameMode.Dead) && !Hud.InDialogue;
            bool result = _e4Result.Length > 0 && _e4For == E;
            if (fight && !result)
            {
                // —— 撼山兕: 兽身血条 + 玄甲 ——
                if (!Hs.Dead)
                {
                    var B = Hs.Body; float bw = 560 * s, bx = (W - bw) * .5f, by = 30 * s;
                    string state = Hs.Enraged ? (Hs.Formation ? "  · 撞阵" : "  · 破围奔逃") : Hs.Act == BeastAct.Stagger ? "  · 失衡" : Hs.Formation ? "  · 困于阵中" : "";
                    Hud.Text(new Rect(bx, by - 26 * s, bw, 24 * s), "撼山兕" + state, Hud.Title, Hs.Enraged ? new Color(1f, .45f, .35f) : new Color(1f, .88f, .6f), TextAnchor.MiddleLeft);
                    var bar = new Rect(bx, by, bw, 14 * s); Hud.Box(bar, new Color(0, 0, 0, .7f));
                    Hud.Box(new Rect(bar.x + 2, bar.y + 2, (bar.width - 4) * Mathf.Clamp01(B.Hp / Mathf.Max(1, B.MaxHp)), bar.height - 4), Hs.Enraged ? new Color(.85f, .2f, .12f) : new Color(.72f, .42f, .16f));
                    Hud.Box(new Rect(bar.x + bar.width * Hs.EnrageAt - 1, bar.y - 3, 2, bar.height + 6), new Color(1f, .9f, .6f, .8f));
                    Hud.Frame(bar, new Color(.86f, .7f, .3f), 1.5f);
                    float pw = (bw - 30 * s) / 4f;
                    for (int i = 0; i < 4 && i < Hs.Plates.Count; i++)
                    {
                        var p = Hs.Plates[i]; var r = new Rect(bx + i * (pw + 10 * s), by + 18 * s, pw, 14 * s);
                        Hud.Box(r, new Color(0, 0, 0, .55f));
                        if (!p.Broken) Hud.Box(new Rect(r.x + 1, r.y + 1, (r.width - 2) * Mathf.Clamp01(p.A.Hp / Mathf.Max(1, p.A.MaxHp)), r.height - 2), new Color(.45f, .5f, .58f));
                        Hud.Text(r, E4PlateShort[i] + (p.Broken ? " · 已破" : ""), Hud.Small, p.Broken ? new Color(1f, .6f, .35f) : new Color(.92f, .94f, 1f), TextAnchor.MiddleCenter);
                    }
                }

                // —— 左: 行迹 + 目标 + 同伴 ——
                float lx = 18 * s, ly = H * .26f, lw = 300 * s;
                var lp = new Rect(lx, ly, lw, 176 * s); Hud.Box(lp, new Color(.06f, .03f, .04f, .72f)); Hud.Frame(lp, new Color(.75f, .25f, .25f, .8f), 1.2f);
                string stage = E.DanTaken ? (E.HoldT > 0 ? "等接应" : "脱身") : E.DanOut ? "夺丹" : "伏击";
                Hud.Text(new Rect(lx + 10 * s, ly + 4 * s, lw - 20 * s, 24 * s), "断云谷 · " + stage, Hud.Label, new Color(1f, .7f, .6f));
                // 行迹(察觉度)
                var sr = new Rect(lx + 10 * s, ly + 32 * s, lw - 20 * s, 12 * s); Hud.Box(sr, new Color(0, 0, 0, .6f));
                float sk = E.Exposed ? 1f : Mathf.Clamp01(E.Suspicion);
                Color sc = E.Exposed ? new Color(.95f, .25f, .2f) : Color.Lerp(new Color(.4f, .75f, .55f), new Color(1f, .55f, .2f), sk);
                if (!E.Exposed && E.Gain > .05f) sc = Color.Lerp(sc, Color.white, .25f + .25f * Mathf.Sin(t * 10));
                Hud.Box(new Rect(sr.x + 1, sr.y + 1, (sr.width - 2) * sk, sr.height - 2), sc);
                string sl = E.Exposed ? "行迹已露（" + E.ExposedBy + "）" : E.Gain > .02f ? "被察觉中 · " + (E.Watcher != null ? E.Watcher.Name : "正道") + " 的神识" : P != null && Sim.InValleyFog(P.Pos, BeastValley.Height(P.Pos.X, P.Pos.Z)) ? "藏身岚气" : "隐匿";
                if (!E.Exposed && P != null && P.ZhefuT > 0) sl += " · 蛰伏中";
                Hud.Text(new Rect(sr.x, sr.yMax + 1, sr.width, 18 * s), sl, Hud.Small, E.Exposed ? new Color(1f, .45f, .4f) : new Color(.85f, .9f, .88f));
                // 目标
                string goal;
                float exD = HDistXZ(P != null ? P.Pos : E4.Exit, E4.Exit) - E4.EXIT_R;
                if (E.DanTaken) goal = exD > 0 ? "飞往西南的西岭垭口（红光柱）· 还有 " + Mathf.RoundToInt(exD) + " 米" : "守在光圈里等雾门开（挨打会拖慢）";
                else if (E.DanOut) goal = "落地站到妖丹旁取丹（挨打会断）\n" + (E.Harvester != null && !E.Harvester.Dead ? E.Harvester.Name : "正道") + "在封丹，打断他";
                else goal = "伏在岚气里，等正道放倒撼山兕\n妖丹一出就扑上去（可污旗拖慢他们）";
                Hud.Text(new Rect(lx + 10 * s, ly + 66 * s, lw - 20 * s, 40 * s), goal, Hud.Small, new Color(1f, .9f, .7f));
                // 同伴
                float ay = ly + 112 * s;
                foreach (var a in E.Allies)
                {
                    Hud.Text(new Rect(lx + 10 * s, ay, 70 * s, 18 * s), a.Name, Hud.Small, a.Dead ? new Color(.55f, .5f, .5f) : new Color(1f, .85f, .82f));
                    var hb = new Rect(lx + 86 * s, ay + 5 * s, 130 * s, 8 * s); Hud.Box(hb, new Color(0, 0, 0, .6f));
                    if (a.Dead) Hud.Text(new Rect(hb.x, ay, hb.width, 18 * s), "殁", Hud.Small, new Color(1f, .4f, .35f), TextAnchor.MiddleCenter);
                    else Hud.Box(new Rect(hb.x + 1, hb.y + 1, (hb.width - 2) * Mathf.Clamp01(a.Hp / Mathf.Max(1, a.MaxHp)), hb.height - 2), new Color(.75f, .25f, .3f));
                    Hud.Text(new Rect(hb.xMax + 6 * s, ay, 70 * s, 18 * s), a.Dead ? "" : Sim.Evil4AlliesEngaged ? "随你出手" : "伏于岚气", Hud.Small, new Color(.8f, .78f, .76f));
                    ay += 22 * s;
                }

                // —— 取丹读条 ——
                if (E.DanOut && !E.DanTaken && !E.DanLost)
                {
                    float cw = 420 * s, cx = (W - cw) * .5f, cy = H * .62f;
                    var r1 = new Rect(cx, cy, cw, 16 * s); Hud.Box(r1, new Color(0, 0, 0, .7f)); Hud.Box(new Rect(r1.x + 2, r1.y + 2, (r1.width - 4) * E.PlayerChan, r1.height - 4), new Color(1f, .75f, .25f)); Hud.Frame(r1, new Color(.86f, .7f, .3f), 1.2f);
                    Hud.Text(r1, "取丹 " + Mathf.RoundToInt(E.PlayerChan * 100) + "%", Hud.Small, Color.white, TextAnchor.MiddleCenter);
                    var r2 = new Rect(cx, cy + 22 * s, cw, 16 * s); Hud.Box(r2, new Color(0, 0, 0, .7f)); Hud.Box(new Rect(r2.x + 2, r2.y + 2, (r2.width - 4) * E.RightChan, r2.height - 4), new Color(.55f, .8f, 1f)); Hud.Frame(r2, new Color(.5f, .7f, .9f), 1.2f);
                    Hud.Text(r2, (E.Harvester != null ? E.Harvester.Name : "正道") + " 封丹 " + Mathf.RoundToInt(E.RightChan * 100) + "%", Hud.Small, Color.white, TextAnchor.MiddleCenter);
                    if (P != null && HDistXZ(P.Pos, E.DanPos) > E4.DAN_REACH) WorldMark(E.DanPos + new Vec3(0, 1.5f, 0), "妖丹 " + Mathf.RoundToInt(HDistXZ(P.Pos, E.DanPos)) + "米", new Color(1f, .82f, .35f), s);
                }
                // —— 雾门进度(到了垭口光圈里才走) ——
                if (E.DanTaken && (E.HoldT > 0 || exD <= 0))
                {
                    float cw = 420 * s, cx = (W - cw) * .5f, cy = H * .62f; float k = Mathf.Clamp01(E.HoldT / Mathf.Max(.1f, E4.EXIT_HOLD));
                    var r1 = new Rect(cx, cy, cw, 18 * s); Hud.Box(r1, new Color(0, 0, 0, .7f)); Hud.Box(new Rect(r1.x + 2, r1.y + 2, (r1.width - 4) * k, r1.height - 4), new Color(.85f, .2f, .22f)); Hud.Frame(r1, new Color(.95f, .45f, .4f), 1.2f);
                    Hud.Text(r1, "雾门开启 " + Mathf.RoundToInt(k * 100) + "%" + (exD > 0 ? "  · 回到光圈里！" : ""), Hud.Small, Color.white, TextAnchor.MiddleCenter);
                }
                if (E.DanTaken && P != null) WorldMark(new Vec3(E4.Exit.X, BeastValley.Height(E4.Exit.X, E4.Exit.Z) + 8, E4.Exit.Z), "西岭垭口 " + Mathf.RoundToInt(HDistXZ(P.Pos, E4.Exit)) + "米", new Color(1f, .4f, .35f), s);

                // —— 右: 困兽旗(可污) + 正道名单 ——
                float px = W - 280 * s, py = H * .22f, pwid = 262 * s;
                int rows = Hs.Party.Count; var panel = new Rect(px, py, pwid, (40 + 4 * 30 + 26 + rows * 20 + 8) * s);
                Hud.Box(panel, new Color(.03f, .05f, .07f, .72f)); Hud.Frame(panel, new Color(.45f, .75f, .85f, .7f), 1.2f);
                string fst = Hs.FormationBroken ? "阵已破" : Hs.Formation ? "已成" : "插旗 " + Hs.FlagsPlanted + "/4";
                Hud.Text(new Rect(px + 10 * s, py + 6 * s, pwid - 20 * s, 24 * s), "青云困兽阵 · " + fst, Hud.Label, Hs.FormationBroken ? new Color(1f, .5f, .4f) : new Color(.7f, .95f, 1f));
                for (int i = 0; i < 4 && i < Hs.Flags.Count; i++)
                {
                    var f = Hs.Flags[i]; float ry = py + (36 + i * 30) * s;
                    string st = f.Tainted ? "血煞印 · 已废" : f.TaintProgress > .01f ? "污旗中" : f.Planted ? "已插" : f.Planter != null ? f.Planter.Name + " 插旗中" : "待插";
                    if (!f.Tainted && P != null && !Hs.Dead && HDistXZ(P.Pos, f.Pos) < E4.TAINT_REACH + 3) st += P.Pos.Y - BeastValley.Height(P.Pos.X, P.Pos.Z) < 3f ? "（站定读条）" : "（落地才能污旗）";
                    Hud.Text(new Rect(px + 10 * s, ry, pwid - 20 * s, 16 * s), "旗" + "一二三四"[i] + "  " + st, Hud.Small, f.Tainted ? new Color(1f, .45f, .4f) : f.Planted ? new Color(.7f, 1f, .8f) : new Color(.9f, .92f, .95f));
                    var pr = new Rect(px + 10 * s, ry + 17 * s, pwid - 20 * s, 6 * s); Hud.Box(pr, new Color(0, 0, 0, .6f));
                    float v = f.Tainted ? 1 : f.TaintProgress > .01f ? f.TaintProgress : f.Planted ? 1 : f.Progress;
                    Hud.Box(new Rect(pr.x + 1, pr.y + 1, (pr.width - 2) * Mathf.Clamp01(v), pr.height - 2), f.Tainted || f.TaintProgress > .01f ? new Color(.9f, .2f, .2f) : f.Planted ? new Color(.45f, .9f, 1f) : new Color(.85f, .8f, .45f));
                }
                float ny = py + (36 + 4 * 30 + 2) * s;
                Hud.Text(new Rect(px + 10 * s, ny, pwid - 20 * s, 22 * s), "正道围猎", Hud.Label, new Color(.85f, .92f, 1f)); ny += 24 * s;
                foreach (var a in Hs.Party)
                {
                    bool hunting = !E.Exposed || a.Ai == null || a.Ai.Prefer != "player";
                    Hud.Text(new Rect(px + 10 * s, ny, 64 * s, 18 * s), a.Name, Hud.Small, a.Dead ? new Color(.55f, .5f, .5f) : new Color(.92f, .94f, 1f));
                    var hb = new Rect(px + 74 * s, ny + 5 * s, 110 * s, 8 * s); Hud.Box(hb, new Color(0, 0, 0, .6f));
                    if (a.Dead || a.Gone) Hud.Text(new Rect(hb.x, ny, hb.width, 18 * s), a.Dead ? "殒" : "退", Hud.Small, new Color(1f, .4f, .35f), TextAnchor.MiddleCenter);
                    else Hud.Box(new Rect(hb.x + 1, hb.y + 1, (hb.width - 2) * Mathf.Clamp01(a.Hp / Mathf.Max(1, a.MaxHp)), hb.height - 2), a.Hp < a.MaxHp * .3f ? new Color(.9f, .35f, .25f) : new Color(.4f, .8f, .5f));
                    if (!a.Dead && !a.Gone) Hud.Text(new Rect(hb.xMax + 4 * s, ny, 60 * s, 18 * s), a == E.Harvester && E.DanOut && !E.DanTaken && !E.DanLost ? "封丹" : !hunting ? "追你" : Hs.Dead ? "守尸" : "收割", Hud.Small, hunting ? new Color(.75f, .8f, .85f) : new Color(1f, .5f, .4f));
                    ny += 20 * s;
                }

                // —— 兽的预警 ——
                if (Hs.Winding && !Hs.Dead)
                {
                    string w = Hs.Act == BeastAct.Stomp ? "人立而起！出红圈或腾空" : Hs.Act == BeastAct.Breath ? "张口蓄火！绕到侧面" : Hs.Act == BeastAct.Tail ? "甩尾！离开它身后"
                        : Hs.Act == BeastAct.Throw ? (Hs.Tgt == P ? "衔石瞄你！横移" : "") : "";
                    if (w.Length > 0 && P != null && HDistXZ(P.Pos, Hs.Pos) < 70) Hud.Text(new Rect(0, H * .7f, W, 32 * s), w, Hud.Title, new Color(1f, .55f + .25f * Mathf.Sin(t * 14), .3f), TextAnchor.MiddleCenter);
                }
            }

            // —— 胜负 ——
            if (result)
            {
                bool win = _e4Result == "win";
                Hud.Box(new Rect(0, 0, W, H), new Color(0, 0, 0, .45f));
                var r = new Rect(W * .5f - 320 * s, H * .5f - 160 * s, 640 * s, 320 * s); Hud.Box(r, new Color(.05f, .04f, .05f, .95f)); Hud.Frame(r, win ? new Color(.86f, .7f, .3f) : new Color(.8f, .2f, .2f), 2);
                Hud.Text(new Rect(r.x, r.y + 16 * s, r.width, 70 * s), win ? "夺丹功成" : "夺丹失败", Hud.Big, win ? new Color(1f, .85f, .45f) : new Color(.95f, .3f, .25f), TextAnchor.MiddleCenter);
                var ws = Hud.Sized(Hud.Label, Mathf.RoundToInt(16 * s), true);
                Hud.Text(new Rect(r.x + 30 * s, r.y + 92 * s, r.width - 60 * s, 120 * s), _e4Sub, ws, new Color(.92f, .9f, .85f), TextAnchor.MiddleCenter);
                float by = r.yMax - 76 * s, bw = 170 * s, bh = 50 * s;
                if (Button(new Rect(r.x + 60 * s, by, bw, bh), win ? "再来一次" : "重来")) Evil4Retry();
                if (Button(new Rect(r.xMax - 60 * s - bw, by, bw, bh), "返回邪道线")) Evil4Back();
            }
            else if (Sim.Mode == GameMode.Dead)
            {
                float bw = 150 * s, bh = 44 * s, y = H * .4f + 140;
                if (Button(new Rect(W * .5f - bw - 12 * s, y, bw, bh), "重来")) Evil4Retry();
                if (Button(new Rect(W * .5f + 12 * s, y, bw, bh), "返回")) Evil4Back();
            }
        }

        /// <summary>屏幕上标出世界坐标 p(在镜头后 / 出屏时贴到屏幕边缘)。</summary>
        void WorldMark(Vec3 p, string label, Color c, float s)
        {
            if (Cam == null) return;
            var sp = Cam.WorldToScreenPoint(U.V(p)); float W = Screen.width, H = Screen.height;
            float x = sp.x, y = H - sp.y;
            if (sp.z < 0) { x = W - x; y = H - 60 * s; }
            x = Mathf.Clamp(x, 70 * s, W - 70 * s); y = Mathf.Clamp(y, 70 * s, H - 70 * s);
            Hud.Box(new Rect(x - 5 * s, y - 5 * s, 10 * s, 10 * s), c);
            Hud.Text(new Rect(x - 90 * s, y + 6 * s, 180 * s, 20 * s), label, Hud.Small, c, TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------ 开发 / 截图(AutoShot)
        /// <summary>
        /// AutoShot 指令: evil4 [intro] 开第四章(默认跳过开场对白, 直接开打) / ev4info / ev4expose / ev4beast hp比例 | enrage | kill /
        /// ev4dan(兽身剩 1 血, 下一击即死) / ev4danstand(站到妖丹旁) / ev4grab(取丹进度 0.99) / ev4tp x z [高] 墨寒瞬移 / ev4taint i [进度] / ev4win(传到垭口) / ev4fail(封丹进度 0.99) /
        /// ev4skip(跳过当前对白) / ev4menu(标题页邪道子菜单) / ev4unlock [0]。
        /// </summary>
        public string Evil4Shot(string[] a)
        {
            string c = a[0];
            if (c == "evil4")
            {
                bool intro = a.Length > 1 && a[1] == "intro";
                if (intro) { StartEvil4Chapter(true); return ""; }
                Dev.Open = false; Hud.BigMessage = ""; _e4Result = ""; _e4For = null; Phase = Phase.Story; Sim.Sandbox = false;
                BeginEvil4Fight(); Sim.Ready = 0; Ctl.SetCursor(true);
                return "";
            }
            if (c == "ev4skip") { Hud.SkipDialogue(); return ""; }
            if (c == "ev4menu") { _titleMenu = "evil"; ToTitle(); return ""; }
            if (c == "ev4unlock") { PlayerPrefs.SetInt(Sim.EvilUnlock4Key, a.Length > 1 && a[1] == "0" ? 0 : 1); PlayerPrefs.Save(); return ""; }
            var E = Sim.Evil4; var Hs = Sim.Hunt; if (E == null || Hs == null || !Sim.Evil4On) return "no evil4 | ";
            var P = Sim.Player;
            switch (c)
            {
                case "ev4info":
                    return "ev4 sus=" + E.Suspicion.ToString("0.00") + " exp=" + E.Exposed + " taints=" + E.Taints + " beast=" + Hs.Body.Hp.ToString("0") + "/" + Hs.Body.MaxHp.ToString("0") + " enr=" + Hs.Enraged + " dead=" + Hs.Dead
                        + " danOut=" + E.DanOut + " taken=" + E.DanTaken + " P=" + P.Pos + " hp=" + P.Hp.ToString("0") + " fallen=" + Hs.Fallen.Count + " mode=" + Sim.Mode + " | ";
                case "ev4expose": E.Suspicion = 1.2f; return "";
                case "ev4beast":
                    if (a.Length > 1 && a[1] == "hp") { Hs.Body.Hp = Hs.Body.MaxHp * float.Parse(a[2]); return ""; }
                    if (a.Length > 1 && a[1] == "enrage") { foreach (var p in Hs.Plates) p.A.Hp = 1; Hs.Body.Hp = Hs.Body.MaxHp * (Hs.EnrageAt - .02f); return ""; }
                    if (a.Length > 1 && a[1] == "kill") { Hs.Body.Hp = 1; return ""; }
                    return "";
                case "ev4tp":
                    {
                        float x = float.Parse(a[1]), z = float.Parse(a[2]), h = a.Length > 3 ? float.Parse(a[3]) : 0, g = BeastValley.Height(x, z);
                        P.Pos = new Vec3(x, g + h, z); P.Fly = h > .5f; P.OnGround = !P.Fly; P.Vel = Vec3.Zero; Rig.Snap = true; return "";
                    }
                case "ev4taint":
                    {
                        int i = int.Parse(a[1]); float pr = a.Length > 2 ? float.Parse(a[2]) : .6f; var f = Hs.Flags[i];
                        float g = BeastValley.Height(f.Pos.X + 2.5f, f.Pos.Z + 2.5f); P.Pos = new Vec3(f.Pos.X + 2.5f, g, f.Pos.Z + 2.5f); P.Fly = false; P.OnGround = true; P.Vel = Vec3.Zero;
                        f.TaintProgress = pr; Rig.Snap = true; return "";
                    }
                case "ev4dan":
                    if (!Hs.Dead) Hs.Body.Hp = 1;
                    return "";
                case "ev4danstand":
                    if (!E.DanOut) return "dan not out | ";
                    P.Pos = new Vec3(E.DanPos.X + 2f, BeastValley.Height(E.DanPos.X + 2f, E.DanPos.Z), E.DanPos.Z); P.Fly = false; P.OnGround = true; P.Vel = Vec3.Zero; Rig.Snap = true; return "";
                case "ev4grab":
                    if (!E.DanOut) return "dan not out | ";
                    P.Pos = new Vec3(E.DanPos.X + 1f, BeastValley.Height(E.DanPos.X + 1f, E.DanPos.Z), E.DanPos.Z); P.Fly = false; P.OnGround = true; E.PlayerChan = .99f; return "";
                case "ev4win":
                    if (!E.DanTaken) return "dan not taken | ";
                    { var x = E4.Exit; P.Pos = new Vec3(x.X, BeastValley.Height(x.X, x.Z) + 3, x.Z); P.Fly = true; P.OnGround = false; E.HoldT = MathF.Max(E.HoldT, E4.EXIT_HOLD - .3f); }
                    return "";
                case "ev4hold":      // 到垭口, 雾门进度设为 a[1] 秒(缺省 3), 看等接应的 HUD
                    if (!E.DanTaken) return "dan not taken | ";
                    { var x = E4.Exit; P.Pos = new Vec3(x.X, BeastValley.Height(x.X, x.Z) + 2, x.Z); P.Fly = true; P.OnGround = false; E.HoldT = a.Length > 1 ? float.Parse(a[1]) : 3f; Rig.Snap = true; }
                    return "";
                case "ev4fail": Sim.Evil4.RightChan = .99f; return "";
            }
            return "";
        }
    }
}
