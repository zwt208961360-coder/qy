using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 正道第四章「断云谷 · 围猎撼山兕」: 旅程入口(凡人城镇之后找试剑执事)、标题直入、剧情流程(开场 → 围猎 → 按阵亡名单的尾声)、
    /// 战斗 HUD(兽身血条 / 四块玄甲 / 困兽旗进度 / 预警字 / 破围警告 / 同门名单)、兽逃回兽穴的失败面板。玩法见 Core/Sim/Sim.Hunt.cs。
    /// </summary>
    public partial class GameApp
    {
        StoryLines _s4; string _huntFail = "";
        public StoryLines S4 { get { if (_s4 == null) { try { var j = ReadData("story4_lines.json"); if (j != null) _s4 = StoryLines.Parse(j); } catch (Exception e) { Debug.LogWarning("[Qingyun] story4: " + e.Message); } if (_s4 == null) _s4 = new StoryLines(); } return _s4; } }

        // ------------------------------------------------------------ 入口
        /// <summary>标题「第四章」: 直接按第三章之后的进度开一段旅程。</summary>
        public void StartChapter4Entry()
        {
            Dev.Open = false; Ctl.InputBlocked = false; Hud.BigMessage = "";
            Journey = new JourneyState(Npcs); Journey.NewGame(); Journey.Site = "plaza";
            foreach (var f in new[] { "exam_started", "exam_done", "ch2_done", "jindan_breakthrough", "town_story_started", "town_story_done", "hunt_started" }) Journey.SetFlagTrue(f);
            Journey.GongfaLevels["qingyun"] = 2; Journey.GongfaLevels["guanwei"] = 1;
            var P = Sim.Player;
            P.Gongfa = new List<GongfaLv> { new GongfaLv("qingyun", 2), new GongfaLv("guanwei", 1) };
            P.Loadout = new Loadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true, Pofog = 2, Palm = true };
            P.Realm = 2; P.Stage = 0; Sim.EnsurePools(P); Sim.ResetActor(P); Sim.ApplyRealm(P);
            FadeThen(StartChapter4);
        }

        /// <summary>旅程里: 凡人城镇之后与试剑执事交谈 → 第四章。返回 true = 已接管这次交谈。</summary>
        bool TryBeginHunt(TownNpc n)
        {
            if (n.Def == null || n.Def.Id != "exam_deacon" || !Journey.Flag("town_story_done") || Journey.Flag("hunt_done") || Sim.Player.Realm < 2) return false;
            var lines = S4.Section("deacon_call"); if (lines == null || lines.Count == 0) lines = new List<DialogueLine> { new DialogueLine("试剑执事", "陆沉，断云谷出了一头撼山兕。宗门命你随林霜前去围猎。") };
            Sim.Mode = GameMode.Dialogue; Ctl.SetCursor(false);
            Hud.StartDialogue(lines, () => { Journey.SetFlagTrue("hunt_started"); SaveJourney(); Hud.TopText = ""; FadeThen(StartChapter4); });
            return true;
        }

        /// <summary>第四章流程: 断云谷 → 开场对白 → 围猎 → 尾声(按阵亡名单) → 回山门地图。</summary>
        void StartChapter4()
        {
            foreach (var nn in _npcs) if (nn.View != null) nn.View.Destroy(); _npcs.Clear();
            Hud.TopText = ""; _huntFail = ""; Phase = Phase.Story; Sim.Sandbox = false;
            var r = Runner = MakeRunner(); var L = S4;
            Sim.Story4 = L; Sim.OnHuntFailed = t => { _huntFail = t ?? ""; Ctl.SetCursor(false); };
            var P = Sim.Player; if (P.Realm < 2) { P.Realm = 2; P.Stage = 0; }
            if (P.Gongfa.FindIndex(x => x.Id == "guanwei") < 0) P.Gongfa.Add(new GongfaLv("guanwei", 1));
            Sim.Assist = true; Sim.RemoveEnemies(); Sim.ApplyRealm(P); P.Hp = P.MaxHp; P.Ling = P.MaxLing;
            r.Steps = new List<StoryStep>
            {
                new StoryStep { Type = StepType.Scene, Arg = Sim.HuntScene },
                new StoryStep { Type = StepType.Fn, Fn = () => { _cineCenter = new Vector3(0, 7, -20); var sp = BeastValley.PartySpawn; var pp = Sim.Player; pp.Pos = new Vec3(sp.X, Sim.FloorAt(sp.X, sp.Z), sp.Z); pp.Fly = false; pp.OnGround = true; pp.Yaw = Mathf.PI; } },
                new StoryStep { Type = StepType.Dialogue, Lines = L.Section("hunt_intro") },
                new StoryStep { Type = StepType.Fight, Arg = Sim.HuntKind },
                new StoryStep { Type = StepType.Fn, Fn = () => { r.Steps[r.Step].Lines = HuntOutro(); _cineCenter = HuntOutroCenter(); } },
                new StoryStep { Type = StepType.Dialogue, Lines = null },
                new StoryStep { Type = StepType.Fn, Fn = EndChapter4 },
            };
            r.Step = 0; r.NextStep();
        }

        /// <summary>尾声过场镜头中心: 兽尸上方, 抬到环绕轨道(CameraRig 半径 11, 中心偏 +6 z)沿途最高地面之上 —— 原先兽身 +6 米的轨道离兽尸只有 11 米、低于兽背, 镜头贴在兽皮/山坡上。</summary>
        Vector3 HuntOutroCenter()
        {
            if (Sim.Hunt == null) return new Vector3(0, 6, 0);
            var c = U.V(Sim.Hunt.Pos); float top = c.y + 8f;      // 兽尸本身高约 13 米(背脊玄甲), 轨道须高过兽背
            for (int i = 0; i < 16; i++) { float a = i * Mathf.PI / 8f, ux = c.x + Mathf.Sin(a) * 11f, uz = c.z + Mathf.Cos(a) * 11f + 6f; top = Mathf.Max(top, BeastValley.Height(ux, -uz)); }
            return new Vector3(c.x, top + 6f, c.z);
        }

        /// <summary>尾声台词: 无人阵亡 / 有人阵亡({0} = 名单) / 折损过半, 再接收尾。</summary>
        List<DialogueLine> HuntOutro()
        {
            var L = S4; var fallen = Sim.Hunt != null ? Sim.Hunt.Fallen : new List<string>();
            var outl = new List<DialogueLine>();
            void Add(string key, string arg)
            {
                var sec = L.Section(key); if (sec == null) return;
                foreach (var l in sec) outl.Add(new DialogueLine(l.Who, arg != null ? l.Text.Replace("{0}", arg) : l.Text));
            }
            if (fallen.Count == 0) Add("hunt_end_clean", null);
            else
            {
                Add("hunt_end_loss", string.Join("、", fallen.ToArray()));
                foreach (var name in fallen) Add("mourn_" + name, null);
                if (fallen.Count >= 3) Add("hunt_end_heavy", null);
            }
            Add("hunt_epilogue", null);
            if (outl.Count == 0) outl.Add(new DialogueLine("林霜", "撼山兕已伏诛。回山门复命。"));
            return outl;
        }

        void EndChapter4()
        {
            Sim.ExitHunt(); Sim.Story1 = S1; Sim.Story2 = S2; Sim.Story3 = S3; Sim.OnHuntFailed = null; _huntFail = "";
            if (Journey != null) { Journey.OnCh4End(); SaveJourney(); }
            Hud.ShowBanner("第四章 · 围猎撼山兕　完", 1);
            Sim.Mode = GameMode.Dialogue; GoMap();
        }

        void HuntRetry() { _huntFail = ""; Hud.BigMessage = ""; Sim.Story4 = S4; Sim.StartFight(Sim.HuntKind); Ctl.SetCursor(true); Rig.Snap = true; }
        void HuntGiveUp()
        {
            _huntFail = ""; Sim.ExitHunt(); Sim.Story1 = S1; Sim.Story2 = S2; Sim.Story3 = S3; Sim.OnHuntFailed = null;
            if (Journey != null && Journey.Active) GoMap(); else ToTitle();
        }

        // ------------------------------------------------------------ HUD
        static readonly string[] PlateShort = { "左肩", "右肩", "背脊", "尾根" };
        void DrawHuntHud()
        {
            if (Sim == null || Phase == Phase.Title || Phase == Phase.Map || !Sim.HuntOn || Sim.Evil4On) return;      // 邪道第四章另有 HUD(GameApp.Evil4.cs)
            var Hs = Sim.Hunt; float W = Screen.width, H = Screen.height, s = Mathf.Clamp(H / 900f, .7f, 1.5f);
            bool fight = Sim.Mode == GameMode.Fight || Sim.Mode == GameMode.Dead || Sim.Mode == GameMode.Wait;
            if (fight && !Hs.Dead && !Hud.InDialogue)
            {
                var B = Hs.Body; float t = Time.unscaledTime;
                // —— 兽身血条 + 玄甲 ——
                float bw = 620 * s, bx = (W - bw) * .5f, by = 32 * s;
                int broken = Hs.PlatesBroken; float mul = Mathf.Min(1f, HB.ARMOR_K0 + HB.ARMOR_STEP * broken) * (Hs.Act == BeastAct.Stagger ? HB.STAGGER_K : 1f) * (Hs.Formation ? HB.FORM_DMG_K : 1f);
                string state = Hs.Enraged ? (Hs.Formation ? "  · 撞阵！" : "  · 破围而逃！") : Hs.Act == BeastAct.Stagger ? (Sim.Time - Hs.WallT < HB.CHARGE_WALL_T + .5f ? "  · 撞懵了！" : "  · 失衡")
                    : Hs.Airborne ? "  · 腾空" : Hs.Act == BeastAct.Charge && Hs.Released ? "  · 冲撞！" : Hs.Formation ? "  · 困于阵中" : Hs.Phase >= 2 ? "  · 暴怒" : "";
                Hud.Text(new Rect(bx, by - 28 * s, bw * .5f, 26 * s), "撼山兕" + state, Hud.Title, Hs.Enraged ? new Color(1f, .45f, .35f) : new Color(1f, .88f, .6f), TextAnchor.MiddleLeft);
                Hud.Text(new Rect(bx + bw * .4f, by - 26 * s, bw * .6f, 24 * s), "本体受创 ×" + mul.ToString("0.0#") + (broken < 4 ? "（先碎玄甲，或趁其失衡）" : ""), Hud.Small, new Color(.85f, .88f, .9f), TextAnchor.MiddleRight);
                var bar = new Rect(bx, by, bw, 16 * s); Hud.Box(bar, new Color(0, 0, 0, .7f));
                float k = Mathf.Clamp01(B.Hp / Mathf.Max(1, B.MaxHp));
                Hud.Box(new Rect(bar.x + 2, bar.y + 2, (bar.width - 4) * k, bar.height - 4), Hs.Enraged ? new Color(.85f, .2f, .12f) : new Color(.72f, .42f, .16f));
                float ek = HB.ENRAGE_K; Hud.Box(new Rect(bar.x + bar.width * ek - 1, bar.y - 3, 2, bar.height + 6), new Color(1f, .9f, .6f, .8f));      // 破围线
                Hud.Frame(bar, new Color(.86f, .7f, .3f), 1.5f);
                float pw = (bw - 30 * s) / 4f;
                for (int i = 0; i < 4 && i < Hs.Plates.Count; i++)
                {
                    var p = Hs.Plates[i]; var r = new Rect(bx + i * (pw + 10 * s), by + 22 * s, pw, 20 * s);
                    Hud.Box(r, new Color(0, 0, 0, .6f));
                    if (!p.Broken) Hud.Box(new Rect(r.x + 2, r.y + 2, (r.width - 4) * Mathf.Clamp01(p.A.Hp / Mathf.Max(1, p.A.MaxHp)), r.height - 4), new Color(.45f, .5f, .58f));
                    Hud.Text(r, PlateShort[i] + (p.Broken ? " · 已破" : "玄甲"), Hud.Small, p.Broken ? new Color(1f, .6f, .35f) : new Color(.92f, .94f, 1f), TextAnchor.MiddleCenter);
                }

                // —— 困兽阵 ——
                float px = W - 290 * s, py = 150 * s, pwid = 270 * s;
                var panel = new Rect(px, py, pwid, 182 * s); Hud.Box(panel, new Color(.03f, .05f, .07f, .72f)); Hud.Frame(panel, new Color(.45f, .75f, .85f, .8f), 1.2f);
                string fst = Hs.FormationBroken ? "阵已破" : Hs.Formation ? "已成 · 阵壁 " + Hs.BarrierHp + "/" + HB.BARRIER_HITS : !Hs.Lured ? "先把撼山兕诱进谷心" : "插旗 " + Hs.FlagsPlanted + "/4";
                Hud.Text(new Rect(px + 10 * s, py + 6 * s, pwid - 20 * s, 26 * s), "困兽阵 · " + fst, Hud.Label, Hs.FormationBroken ? new Color(1f, .45f, .35f) : new Color(.7f, .95f, 1f));
                var P = Local;
                for (int i = 0; i < 4 && i < Hs.Flags.Count; i++)
                {
                    var f = Hs.Flags[i]; float ry = py + (38 + i * 34) * s;
                    string who = f.Planter != null ? f.Planter.Name : f.Assigned != null && !f.Assigned.Dead ? f.Assigned.Name : "无人执旗";
                    string st = f.Planted ? "已插" : f.Planter != null ? "插旗中" : who == "无人执旗" ? "（你可落地站上旗座）" : "待插";
                    if (P != null && !f.Planted && HDistXZ(P.Pos, f.Pos) < HB.PLANT_REACH + 2) st = "就在脚下";
                    Hud.Text(new Rect(px + 10 * s, ry, pwid - 20 * s, 18 * s), "旗" + "一二三四"[i] + "  " + who + "　" + st, Hud.Small, f.Planted ? new Color(.7f, 1f, .8f) : who == "无人执旗" ? new Color(1f, .75f, .5f) : new Color(.9f, .92f, .95f));
                    var pr = new Rect(px + 10 * s, ry + 19 * s, pwid - 20 * s, 7 * s); Hud.Box(pr, new Color(0, 0, 0, .6f));
                    Hud.Box(new Rect(pr.x + 1, pr.y + 1, (pr.width - 2) * (f.Planted ? 1 : Mathf.Clamp01(f.Progress)), pr.height - 2), f.Planted ? new Color(.45f, .9f, 1f) : new Color(.85f, .8f, .45f));
                }

                // —— 同门 ——
                float lx = 20 * s, ly = H * .30f;
                Hud.Text(new Rect(lx, ly, 220 * s, 22 * s), "围猎同门", Hud.Label, new Color(1f, .9f, .6f)); ly += 24 * s;
                foreach (var a in Hs.Party)
                {
                    var rr = new Rect(lx, ly, 200 * s, 18 * s);
                    Hud.Text(new Rect(rr.x, rr.y, 70 * s, rr.height), a.Name, Hud.Small, a.Dead ? new Color(.55f, .5f, .5f) : new Color(.92f, .94f, 1f));
                    var hb = new Rect(rr.x + 66 * s, rr.y + 5 * s, 130 * s, 8 * s); Hud.Box(hb, new Color(0, 0, 0, .6f));
                    if (a.Dead) Hud.Text(new Rect(hb.x, rr.y, hb.width, rr.height), "殒", Hud.Small, new Color(1f, .4f, .35f), TextAnchor.MiddleCenter);
                    else Hud.Box(new Rect(hb.x + 1, hb.y + 1, (hb.width - 2) * Mathf.Clamp01(a.Hp / Mathf.Max(1, a.MaxHp)), hb.height - 2), a.Hp < a.MaxHp * .3f ? new Color(.9f, .35f, .25f) : new Color(.4f, .8f, .5f));
                    ly += 20 * s;
                }

                // —— 预警 ——
                if (Hs.Winding)
                {
                    string w = Hs.Act == BeastAct.Stomp ? "撼山兕人立而起——离开红圈，或腾空！" : Hs.Act == BeastAct.Breath ? "撼山兕张口蓄火——闪到它侧面！" : Hs.Act == BeastAct.Tail ? "兽尾横扫——别待在它身后！"
                        : Hs.Act == BeastAct.Throw ? (Hs.Tgt == P ? "撼山兕衔石瞄准了你——横移，或以飞剑击碎！" : "撼山兕衔石掷向" + (Hs.Tgt != null ? Hs.Tgt.Name : "") + "！") : Hs.Act == BeastAct.Roar ? "撼山兕仰天长吼——" : Hs.Act == BeastAct.Ram ? "撼山兕低头撞阵！"
                        : Hs.Act == BeastAct.Charge ? (Hs.Tgt == P ? "撼山兕低头刨地，要冲撞你——横移出红色长条！" : "撼山兕要冲撞" + (Hs.Tgt != null ? Hs.Tgt.Name : "") + "——别站在它正面！")
                        : Hs.Act == BeastAct.Leap ? (Hs.LeapTgt == P ? "撼山兕伏身蓄力，要扑向你——飞得再高也躲不过，横移出红圈！" : "撼山兕要跃扑——离开地上的红圈！") : "";
                    if (w.Length > 0) Hud.Text(new Rect(0, H * .66f, W, 34 * s), w, Hud.Title, new Color(1f, .55f + .25f * Mathf.Sin(t * 14), .3f), TextAnchor.MiddleCenter);
                }
                if (Hs.Enraged)
                {
                    float d = HDistXZ(Hs.Pos, BeastValley.Lair) - HB.ESCAPE_R;
                    Hud.Text(new Rect(0, by + 72 * s, W, 30 * s), "撼山兕要逃回兽穴！距兽穴 " + Mathf.Max(0, Mathf.RoundToInt(d)) + " 米" + (Hs.Formation ? "　· 困兽阵还挡得住 " + Hs.BarrierHp + " 撞" : ""), Hud.Title, new Color(1f, .3f + .2f * Mathf.Sin(t * 8), .25f), TextAnchor.MiddleCenter);
                }
            }
            // —— 失败(兽逃回兽穴) ——
            if (_huntFail.Length > 0 || Sim.HuntFailed)
            {
                string text = _huntFail.Length > 0 ? _huntFail : Sim.HuntFailText;
                Hud.Box(new Rect(0, 0, W, H), new Color(0, 0, 0, .45f));
                var r = new Rect(W * .5f - 300 * s, H * .5f - 150 * s, 600 * s, 300 * s); Hud.Box(r, new Color(.05f, .04f, .05f, .95f)); Hud.Frame(r, new Color(.8f, .2f, .2f), 2);
                Hud.Text(new Rect(r.x, r.y + 18 * s, r.width, 70 * s), "围猎失败", Hud.Big, new Color(.95f, .3f, .25f), TextAnchor.MiddleCenter);
                var ws = Hud.Sized(Hud.Label, Mathf.RoundToInt(17 * s), true);
                string fallen = Hs.Fallen.Count > 0 ? "\n殒命：" + string.Join("、", Hs.Fallen.ToArray()) : "";
                Hud.Text(new Rect(r.x + 30 * s, r.y + 100 * s, r.width - 60 * s, 90 * s), text + fallen, ws, new Color(.92f, .9f, .85f), TextAnchor.MiddleCenter);
                float by2 = r.yMax - 76 * s, bw2 = 170 * s, bh = 50 * s;
                if (Button(new Rect(r.x + 60 * s, by2, bw2, bh), "再围一次")) HuntRetry();
                if (Button(new Rect(r.xMax - 60 * s - bw2, by2, bw2, bh), Journey != null && Journey.Active ? "回山门" : "返回")) HuntGiveUp();
            }
        }
        static float HDistXZ(Vec3 a, Vec3 b) { float dx = a.X - b.X, dz = a.Z - b.Z; return Mathf.Sqrt(dx * dx + dz * dz); }

        // ------------------------------------------------------------ 开发 / 截图(AutoShot)
        public bool HuntCamOn; public Vector3 HuntCamPos, HuntCamAt;
        /// <summary>AutoShot 指令: ch4 / hunt [god] / huntcam x y z tx ty tz | off / beastact stomp|breath|tail|throw|roar [进度0..1] / huntinfo。</summary>
        public string HuntShot(string[] a)
        {
            string c = a[0];
            if (c == "ch4") { StartChapter4Entry(); return ""; }
            if (c == "hunt") { if (Journey == null) { Journey = new JourneyState(Npcs); Journey.NewGame(); } Sim.T.God = a.Length > 1 && a[1] == "god"; Phase = Phase.Story; Sim.Story4 = S4; Sim.OnHuntFailed = t => _huntFail = t ?? ""; Sim.StartFight(Sim.HuntKind); Sim.Ready = 0; return ""; }
            if (c == "huntcam") { if (a.Length < 7) { HuntCamOn = false; return ""; } HuntCamOn = true; HuntCamPos = new Vector3(float.Parse(a[1]), float.Parse(a[2]), float.Parse(a[3])); HuntCamAt = new Vector3(float.Parse(a[4]), float.Parse(a[5]), float.Parse(a[6])); return ""; }
            var Hs = Sim.Hunt; if (Hs == null) return "no hunt | ";
            if (c == "beastact" && a[1] == "hp") { Hs.Body.Hp = Hs.Body.MaxHp * float.Parse(a[2]); return ""; }      // beastact hp 0.2: 改兽身气血比例
            if (c == "beastact" && (a[1] == "charge" || a[1] == "leap"))
            {   // beastact charge|leap [主角/同门名]: 走正常前摇与出手(看预警、腾空、冲击环)
                Actor tg = Sim.Player; if (a.Length > 2) foreach (var x in Hs.Party) if (x.Name == a[2]) tg = x;
                Sim.ForceBeastAct(a[1] == "charge" ? BeastAct.Charge : BeastAct.Leap, tg); return "";
            }
            if (c == "beastact")
            {
                var act = a[1] == "stomp" ? BeastAct.Stomp : a[1] == "breath" ? BeastAct.Breath : a[1] == "tail" ? BeastAct.Tail : a[1] == "throw" ? BeastAct.Throw : a[1] == "roar" ? BeastAct.Roar : a[1] == "stagger" ? BeastAct.Stagger : BeastAct.Idle;
                float w = a.Length > 2 ? float.Parse(a[2]) : .7f;
                Hs.Act = act; Hs.Speed = 0; Hs.ActSeq++; Hs.Released = false;
                if (w >= 1) { Hs.Wind = 1f; Hs.ActT = .98f; Hs.ActDur = act == BeastAct.Breath ? 4f : 2f; Hs.StaggerT = 3f; }      // 立即出手, 之后照常
                else { Hs.Wind = 30f; Hs.ActT = w * 30f; Hs.ActDur = 60f; Hs.StaggerT = 30f; }      // 冻结在前摇(截图看预警)
                if (act == BeastAct.Stomp) Hs.AimPos = Sim.StompCenter;
                if (act == BeastAct.Breath) Hs.AimYaw = Hs.Yaw;
                return "";
            }
            if (c == "huntinfo") return "hunt t=" + Hs.Elapsed.ToString("0") + " hp=" + Hs.Body.Hp.ToString("0") + " act=" + Hs.Act + " pos=" + Hs.Pos + " plates=" + Hs.PlatesBroken + " flags=" + Hs.FlagsPlanted + " form=" + Hs.Formation + " lured=" + Hs.Lured + " fallen=" + Hs.Fallen.Count + " y=" + (Hs.Pos.Y - Sim.Env.TerrainH(Hs.Pos.X, Hs.Pos.Z)).ToString("0.0") + " chargeHits=" + Hs.ChargeHits + " leapHits=" + Hs.LeapHits + " | ";
            return "";
        }
    }
}
