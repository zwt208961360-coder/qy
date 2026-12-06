using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 正道第五章「驰援 · 锁龙涧」: 旅程入口(第四章之后找试剑执事)、标题直入、剧情流程(飞舟过涧 → 遭伏迫降 → 五分钟破五眼 → 破阵后杀光血羽会残部 → 按阵亡名单的尾声)、
    /// 战斗 HUD(倒计时 / 阵力 / 阵震预警 / 五眼列表与分队 / 阵眼标记 / 推荐去处箭头 / 同门人数)、超时失败面板。玩法见 Core/Sim/Sim.Rescue.cs。
    /// </summary>
    public partial class GameApp
    {
        StoryLines _s5; string _rescueFail = "";
        /// <summary>RescueView 的过场镜头: 0 = 不接管, 1 = 过涧跟拍, 2 = 遭伏远景, 3 = 尾声环绕。</summary>
        public int RescueCam;
        public StoryLines S5 { get { if (_s5 == null) { try { var j = ReadData("story5_lines.json"); if (j != null) _s5 = StoryLines.Parse(j); } catch (Exception e) { Debug.LogWarning("[Qingyun] story5: " + e.Message); } if (_s5 == null) _s5 = new StoryLines(); } return _s5; } }
        public const string Chapter5Title = "第五章 · 驰援";

        static void RescueMusic() { if (!GameAudio.FightFirst.ContainsKey(Qingyun.Core.Sim.RescueKind)) GameAudio.FightFirst[Qingyun.Core.Sim.RescueKind] = "chihei_juebie"; }

        // ------------------------------------------------------------ 入口
        /// <summary>标题「第五章」: 直接按第四章之后的进度开一段旅程。</summary>
        public void StartChapter5Entry()
        {
            Dev.Open = false; Ctl.InputBlocked = false; Hud.BigMessage = "";
            Journey = new JourneyState(Npcs); Journey.NewGame(); Journey.Site = "plaza";
            foreach (var f in new[] { "exam_started", "exam_done", "ch2_done", "jindan_breakthrough", "town_story_started", "town_story_done", "hunt_started", "hunt_done", "rescue_started" }) Journey.SetFlagTrue(f);
            Journey.GongfaLevels["qingyun"] = 2; Journey.GongfaLevels["guanwei"] = 1;
            var P = Sim.Player;
            P.Gongfa = new List<GongfaLv> { new GongfaLv("qingyun", 2), new GongfaLv("guanwei", 1) };
            P.Loadout = new Loadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true, Pofog = 2, Palm = true };
            P.Realm = 2; P.Stage = 0; Sim.EnsurePools(P); Sim.ResetActor(P); Sim.ApplyRealm(P);
            FadeThen(StartChapter5);
        }

        /// <summary>旅程里: 第四章之后与试剑执事交谈 → 第五章。返回 true = 已接管这次交谈。</summary>
        bool TryBeginRescue(TownNpc n)
        {
            if (n.Def == null || n.Def.Id != "exam_deacon" || !Journey.Flag("hunt_done") || Journey.Flag("rescue_done") || Sim.Player.Realm < 2) return false;
            var lines = S5.Section("deacon_call"); if (lines == null || lines.Count == 0) lines = new List<DialogueLine> { new DialogueLine("试剑执事", "陆沉，皇城告急。今夜乘飞舟北上驰援。") };
            Sim.Mode = GameMode.Dialogue; Ctl.SetCursor(false);
            Hud.StartDialogue(lines, () => { Journey.SetFlagTrue("rescue_started"); SaveJourney(); Hud.TopText = ""; FadeThen(StartChapter5); });
            return true;
        }

        /// <summary>第五章流程: 锁龙涧 → 飞舟过涧(对白) → 遭伏迫降(对白) → 破阵 → 尾声(按阵亡名单) → 回山门地图。</summary>
        void StartChapter5()
        {
            foreach (var nn in _npcs) if (nn.View != null) nn.View.Destroy(); _npcs.Clear();
            Hud.TopText = ""; _rescueFail = ""; Phase = Phase.Story; Sim.Sandbox = false; RescueMusic();
            var r = Runner = MakeRunner(); var L = S5;
            Sim.Story5 = L; Sim.OnRescueFailed = t => { _rescueFail = t ?? ""; Ctl.SetCursor(false); };
            var P = Sim.Player; if (P.Realm < 2) { P.Realm = 2; P.Stage = 0; }
            if (P.Gongfa.FindIndex(x => x.Id == "guanwei") < 0) P.Gongfa.Add(new GongfaLv("guanwei", 1));
            Sim.Assist = true; Sim.RemoveEnemies(); Sim.ApplyRealm(P); P.Hp = P.MaxHp; P.Ling = P.MaxLing;
            r.Steps = new List<StoryStep>
            {
                new StoryStep { Type = StepType.Scene, Arg = Sim.RescueScene },
                new StoryStep { Type = StepType.Fn, Fn = () => { Sim.RescueBoard(); RescueCam = 1; SnapRescueCam(); } },
                new StoryStep { Type = StepType.Dialogue, Lines = L.Section("rescue_voyage") },
                new StoryStep { Type = StepType.Fn, Fn = () => { if (Sim.Rescue != null) Sim.Rescue.BoatU = Mathf.Max(Sim.Rescue.BoatU, .85f); Sim.RescueAmbush(); RescueCam = 2; SnapRescueCam(); } },
                new StoryStep { Type = StepType.Dialogue, Lines = L.Section("rescue_ambush") },
                new StoryStep { Type = StepType.Fn, Fn = () => { RescueCam = 0; Rig.Snap = true; } },
                new StoryStep { Type = StepType.Fight, Arg = Sim.RescueKind },
                new StoryStep { Type = StepType.Fn, Fn = () => { r.Steps[r.Step].Lines = RescueOutro(); RescueCam = 3; SnapRescueCam(); } },
                new StoryStep { Type = StepType.Dialogue, Lines = null },
                new StoryStep { Type = StepType.Fn, Fn = EndChapter5 },
            };
            r.Step = 0; r.NextStep();
        }

        void SnapRescueCam() { var v = _sceneRoot != null ? _sceneRoot.GetComponent<RescueView>() : null; if (v != null) v.SnapCam(); }

        /// <summary>尾声台词: 无人阵亡 / 有人阵亡({0} = 名单) / 折损过半, 再接收尾。</summary>
        List<DialogueLine> RescueOutro()
        {
            var L = S5; var fallen = Sim.Rescue != null ? Sim.Rescue.Fallen : new List<string>();
            var outl = new List<DialogueLine>();
            void Add(string key, string arg)
            {
                var sec = L.Section(key); if (sec == null) return;
                foreach (var l in sec) outl.Add(new DialogueLine(l.Who, arg != null ? l.Text.Replace("{0}", arg) : l.Text));
            }
            if (fallen.Count == 0) Add("rescue_end_clean", null);
            else
            {
                var named = fallen.Count > 6 ? fallen.GetRange(0, 6) : fallen;
                Add("rescue_end_loss", string.Join("、", named.ToArray()) + (fallen.Count > 6 ? "等" + fallen.Count + "人" : ""));
                foreach (var name in fallen) Add("mourn_" + name, null);
                if (fallen.Count * 2 >= Qingyun.Core.Sim.RescuePartySize) Add("rescue_end_heavy", null);
            }
            Add("rescue_epilogue", null);
            if (outl.Count == 0) outl.Add(new DialogueLine("林霜", "锁龙阵已破。修好飞舟，即刻北上。"));
            return outl;
        }

        void EndChapter5()
        {
            RescueCam = 0; Sim.ExitRescue(); Sim.Story1 = S1; Sim.Story2 = S2; Sim.Story3 = S3; Sim.OnRescueFailed = null; _rescueFail = "";
            if (Journey != null) { Journey.OnCh5End(); SaveJourney(); }
            Hud.ShowBanner(Chapter5Title + "　完", 1);
            Sim.Mode = GameMode.Dialogue; GoMap();
        }

        void RescueRetry() { _rescueFail = ""; Hud.BigMessage = ""; RescueCam = 0; Sim.Story5 = S5; Sim.StartFight(Sim.RescueKind); Ctl.SetCursor(true); Rig.Snap = true; }
        void RescueGiveUp()
        {
            _rescueFail = ""; RescueCam = 0; Sim.ExitRescue(); Sim.Story1 = S1; Sim.Story2 = S2; Sim.Story3 = S3; Sim.OnRescueFailed = null;
            if (Journey != null && Journey.Active) GoMap(); else ToTitle();
        }

        // ------------------------------------------------------------ HUD
        static string Clock(float t) { int s = Mathf.CeilToInt(Mathf.Max(0, t)); return (s / 60) + ":" + (s % 60).ToString("00"); }

        /// <summary>推荐去处: 未碎阵眼里 (守敌 − 同门) 最吃紧的; 同等时取近的。</summary>
        int RescueSuggest(RescueState R, Actor P)
        {
            int best = -1; float bs = float.MinValue;
            foreach (var e in R.Eyes)
            {
                if (e.Broken) continue;
                float need = e.KeepersAlive * 1.5f + e.BeastsAlive + e.HpK * 2f - R.SquadAlive(e.I) * .8f - (e.I == 0 && R.EyesLeft > 1 ? 1.5f : 0);
                if (P != null) need -= HDistXZ(P.Pos, e.Pos) * .01f;
                if (need > bs) { bs = need; best = e.I; }
            }
            return best;
        }

        void DrawRescueHud()
        {
            if (Sim == null || Phase == Phase.Title || Phase == Phase.Map || !Sim.RescueOn) return;
            var R = Sim.Rescue; float W = Screen.width, H = Screen.height, s = Mathf.Clamp(H / 900f, .7f, 1.5f), t = Time.unscaledTime;
            bool fight = Sim.Mode == GameMode.Fight || Sim.Mode == GameMode.Dead || Sim.Mode == GameMode.Wait;
            var P = Local;
            bool hudOn = fight && !R.Won && !Hud.InDialogue && _rescueFail.Length == 0 && !Sim.RescueFailed;
            if (hudOn && R.Collapsed) DrawRescueRoutHud(R, P, W, H, s, t);      // 破阵之后: 计时没了, 改显示血羽会残部
            if (hudOn && !R.Collapsed)
            {
                // —— 倒计时 + 阵力 ——
                float left = R.TimeLeft; bool urgent = left <= 60;
                var tc = urgent ? new Color(1f, .35f + .25f * Mathf.Sin(t * 8), .3f) : left <= 120 ? new Color(1f, .8f, .45f) : new Color(.92f, .95f, 1f);
                float cw = 360 * s, cx = (W - cw) * .5f, cy = 24 * s;
                Hud.Text(new Rect(cx, cy, cw, 50 * s), "锁龙阵合拢  " + Clock(left), Hud.Title, tc, TextAnchor.MiddleCenter);
                var pb = new Rect(cx + 20 * s, cy + 50 * s, cw - 40 * s, 14 * s); Hud.Box(pb, new Color(0, 0, 0, .65f));
                float seg = (pb.width - 4) / 5f;
                for (int i = 0; i < 5 && i < R.Eyes.Count; i++)
                {
                    var e = R.Eyes[i]; var col = U.Col(SuolongGorge.EyeColors[i]);
                    var sr = new Rect(pb.x + 2 + i * seg + 1, pb.y + 2, seg - 2, pb.height - 4);
                    Hud.Box(sr, e.Broken ? new Color(.15f, .15f, .17f, .8f) : new Color(col.r, col.g, col.b, .9f));
                }
                Hud.Frame(pb, new Color(.6f, .8f, .95f), 1.2f);
                Hud.Text(new Rect(cx, pb.yMax + 2 * s, cw, 20 * s), "阵力 " + R.EyesLeft + "/5　·　阵震每 " + Mathf.RoundToInt(RT.PULSE_T) + " 息　·　抽灵 " + (RT.DRAIN * R.Power).ToString("0.0") + "/息", Hud.Small, new Color(.8f, .88f, .95f), TextAnchor.MiddleCenter);
                if (R.PulseWarn) Hud.Text(new Rect(0, H * .66f, W, 34 * s), "锁龙阵蓄力——落地站稳，阵震减半！", Hud.Title, new Color(1f, .45f + .3f * Mathf.Sin(t * 14), .35f), TextAnchor.MiddleCenter);

                // —— 五眼列表 ——
                int sug = RescueSuggest(R, P);
                float px = W - 300 * s, py = 140 * s, pw = 284 * s, rowH = 52 * s;
                var panel = new Rect(px, py, pw, 36 * s + rowH * R.Eyes.Count); Hud.Box(panel, new Color(.03f, .05f, .07f, .74f)); Hud.Frame(panel, new Color(.45f, .75f, .85f, .8f), 1.2f);
                Hud.Text(new Rect(px + 10 * s, py + 6 * s, pw - 20 * s, 24 * s), "锁龙阵 · 阵眼", Hud.Label, new Color(.7f, .95f, 1f));
                for (int i = 0; i < R.Eyes.Count; i++)
                {
                    var e = R.Eyes[i]; float ry = py + 34 * s + i * rowH; var col = U.Col(SuolongGorge.EyeColors[i]);
                    if (i == sug) Hud.Box(new Rect(px + 3, ry - 2 * s, pw - 6, rowH - 2 * s), new Color(col.r, col.g, col.b, .14f + .08f * Mathf.Sin(t * 4)));
                    string lead = e.Lead != null ? e.Lead.Name + (e.Lead.Dead ? "(殒)" : "") : "—";
                    int sq = R.SquadAlive(e.I); float d = P != null ? HDistXZ(P.Pos, e.Pos) : 0;
                    string head = e.Name + (e.Broken ? "　已破" : "　" + lead + "队 " + sq + "人");
                    Hud.Text(new Rect(px + 10 * s, ry, pw - 70 * s, 20 * s), head, Hud.Small, e.Broken ? new Color(.55f, .6f, .6f) : sq == 0 ? new Color(1f, .5f, .4f) : col);
                    if (!e.Broken) Hud.Text(new Rect(px + pw - 70 * s, ry, 60 * s, 20 * s), Mathf.RoundToInt(d) + "米", Hud.Small, new Color(.8f, .85f, .9f), TextAnchor.MiddleRight);
                    var hb = new Rect(px + 10 * s, ry + 21 * s, pw - 20 * s, 8 * s); Hud.Box(hb, new Color(0, 0, 0, .6f));
                    if (!e.Broken) Hud.Box(new Rect(hb.x + 1, hb.y + 1, (hb.width - 2) * e.HpK, hb.height - 2), col);
                    string st = e.Broken ? "" : (e.Guarded ? "守阵邪修 " + e.KeepersAlive : "无人守阵！") + (e.BeastsAlive > 0 ? "　妖禽 " + e.BeastsAlive : "") + (e.I == 0 && R.Boss != null && !R.Boss.Dead ? "　厉枭" : "");
                    Hud.Text(new Rect(px + 10 * s, ry + 30 * s, pw - 20 * s, 18 * s), st + (i == sug ? "　← 最吃紧" : ""), Hud.Small, e.Guarded ? new Color(.85f, .82f, .78f) : new Color(.6f, 1f, .7f));
                }
                Hud.Text(new Rect(px, panel.yMax + 4 * s, pw, 40 * s), "阵眼不经打，靠近就会被守阵邪修集火；\n躲着不去破阵，厉枭会派猎手来取你。", Hud.Small, new Color(.75f, .78f, .8f), TextAnchor.UpperCenter);

                // —— 同门 ——
                Hud.Text(new Rect(20 * s, H * .30f, 260 * s, 22 * s), "驰援同门 " + R.PartyAlive + "/" + R.Party.Count + (R.Fallen.Count > 0 ? "　殒 " + R.Fallen.Count : ""), Hud.Label, new Color(1f, .9f, .6f));

                // —— 阵眼标记(世界 → 屏幕) + 推荐去处箭头 ——
                var cam = Cam;
                if (cam != null)
                    foreach (var e in R.Eyes)
                    {
                        if (e.Broken) continue;
                        var wp = U.V(e.Pos) + Vector3.up * 9f; var sp = cam.WorldToScreenPoint(wp); var col = U.Col(SuolongGorge.EyeColors[e.I]);
                        bool front = sp.z > 0; float gx = sp.x, gy = H - sp.y;
                        if (front && gx > 0 && gx < W && gy > 0 && gy < H)
                        {
                            Hud.Text(new Rect(gx - 80 * s, gy - 30 * s, 160 * s, 22 * s), e.Name + (e.Guarded ? "" : "·无人守"), Hud.Label, col, TextAnchor.MiddleCenter);
                            if (P != null) Hud.Text(new Rect(gx - 80 * s, gy - 10 * s, 160 * s, 18 * s), Mathf.RoundToInt(HDistXZ(P.Pos, e.Pos)) + "米", Hud.Small, new Color(.9f, .9f, .9f), TextAnchor.MiddleCenter);
                        }
                        else if (e.I == sug)
                        {   // 屏幕外: 贴边箭头
                            var dir = new Vector2(sp.x - W * .5f, -(sp.y - H * .5f)); if (!front) dir = -dir; if (dir.sqrMagnitude < 1) dir = Vector2.up;
                            dir.Normalize(); float k = Mathf.Min((W * .5f - 70 * s) / Mathf.Max(.001f, Mathf.Abs(dir.x)), (H * .5f - 60 * s) / Mathf.Max(.001f, Mathf.Abs(dir.y)));
                            var at = new Vector2(W * .5f, H * .5f) + dir * k;
                            string arrow = Mathf.Abs(dir.x) > Mathf.Abs(dir.y) ? (dir.x > 0 ? "▶" : "◀") : (dir.y > 0 ? "▼" : "▲");
                            Hud.Text(new Rect(at.x - 70 * s, at.y - 22 * s, 140 * s, 44 * s), arrow + " " + e.Name, Hud.Title, col, TextAnchor.MiddleCenter);
                        }
                    }
            }
            // —— 失败(超时) ——
            if (_rescueFail.Length > 0 || Sim.RescueFailed)
            {
                string text = _rescueFail.Length > 0 ? _rescueFail : Sim.RescueFailText;
                Hud.Box(new Rect(0, 0, W, H), new Color(0, 0, 0, .45f));
                var r = new Rect(W * .5f - 300 * s, H * .5f - 150 * s, 600 * s, 300 * s); Hud.Box(r, new Color(.05f, .04f, .05f, .95f)); Hud.Frame(r, new Color(.8f, .2f, .2f), 2);
                Hud.Text(new Rect(r.x, r.y + 18 * s, r.width, 70 * s), "驰援失败", Hud.Big, new Color(.95f, .3f, .25f), TextAnchor.MiddleCenter);
                var ws = Hud.Sized(Hud.Label, Mathf.RoundToInt(17 * s), true);
                string fl = "\n阵眼残存 " + R.EyesLeft + " 处" + (R.Fallen.Count > 0 ? "　殒命 " + R.Fallen.Count + " 人" : "");
                Hud.Text(new Rect(r.x + 30 * s, r.y + 100 * s, r.width - 60 * s, 90 * s), text + fl, ws, new Color(.92f, .9f, .85f), TextAnchor.MiddleCenter);
                float by2 = r.yMax - 76 * s, bw2 = 170 * s, bh = 50 * s;
                if (Button(new Rect(r.x + 60 * s, by2, bw2, bh), "再破一次")) RescueRetry();
                if (Button(new Rect(r.xMax - 60 * s - bw2, by2, bw2, bh), Journey != null && Journey.Active ? "回山门" : "返回")) RescueGiveUp();
            }
        }

        /// <summary>破阵之后的 HUD: 「锁龙阵已破」+ 血羽会残部(厉枭 / 血羽执事 / 守阵邪修 / 噬灵鹫) + 阵崩震荡剩余 + 同门人数 + 屏幕外最近敌人的箭头。</summary>
        void DrawRescueRoutHud(RescueState R, Actor P, float W, float H, float s, float t)
        {
            int elders = 0, keepers = 0, birds = 0; bool boss = R.Boss != null && !R.Boss.Dead && !R.Boss.Gone;
            foreach (var e in R.Eyes)
            {
                foreach (var k in e.Keepers) if (!k.Dead && !k.Gone && k != R.Boss) { if (k.Realm >= 2) elders++; else keepers++; }
                birds += e.BeastsAlive;
            }
            int left = Sim.RescueFoesLeft();
            float cw = 420 * s, cx = (W - cw) * .5f, cy = 24 * s;
            Hud.Text(new Rect(cx, cy, cw, 50 * s), "锁龙阵已破", Hud.Title, new Color(1f, .86f, .5f), TextAnchor.MiddleCenter);
            Hud.Text(new Rect(cx, cy + 46 * s, cw, 22 * s), "血羽会残部 " + left + "　·　杀光才算解围", Hud.Small, new Color(.92f, .9f, .85f), TextAnchor.MiddleCenter);
            if (R.ShockLeft > 0 && R.Shocked.Count > 0)
                Hud.Text(new Rect(0, H * .66f, W, 34 * s), "邪修被阵崩震住了——" + R.ShockLeft.ToString("0.0") + " 息！", Hud.Title, new Color(.8f + .2f * Mathf.Sin(t * 10), .7f, 1f), TextAnchor.MiddleCenter);

            // —— 残部列表 ——
            float px = W - 300 * s, py = 140 * s, pw = 284 * s, rowH = 24 * s;
            var rows = new List<(string, Color)>
            {
                ("厉枭　" + (boss ? "在" : "伏诛"), boss ? new Color(1f, .55f, .45f) : new Color(.55f, .6f, .6f)),
                ("血羽执事　" + elders, elders > 0 ? new Color(.95f, .75f, .7f) : new Color(.55f, .6f, .6f)),
                ("守阵邪修　" + keepers, keepers > 0 ? new Color(.85f, .82f, .78f) : new Color(.55f, .6f, .6f)),
                ("噬灵鹫　" + birds, birds > 0 ? new Color(.85f, .82f, .78f) : new Color(.55f, .6f, .6f)),
            };
            var panel = new Rect(px, py, pw, 38 * s + rowH * rows.Count); Hud.Box(panel, new Color(.06f, .03f, .04f, .74f)); Hud.Frame(panel, new Color(.85f, .45f, .45f, .8f), 1.2f);
            Hud.Text(new Rect(px + 10 * s, py + 6 * s, pw - 20 * s, 24 * s), "血羽会残部", Hud.Label, new Color(1f, .8f, .75f));
            for (int i = 0; i < rows.Count; i++) Hud.Text(new Rect(px + 14 * s, py + 34 * s + i * rowH, pw - 28 * s, 20 * s), rows[i].Item1, Hud.Small, rows[i].Item2);
            Hud.Text(new Rect(px, panel.yMax + 4 * s, pw, 40 * s), "阵已破，邪修不再守眼——\n全都扑向你和同门。", Hud.Small, new Color(.75f, .78f, .8f), TextAnchor.UpperCenter);

            // —— 同门 ——
            Hud.Text(new Rect(20 * s, H * .30f, 260 * s, 22 * s), "驰援同门 " + R.PartyAlive + "/" + R.Party.Count + (R.Fallen.Count > 0 ? "　殒 " + R.Fallen.Count : ""), Hud.Label, new Color(1f, .9f, .6f));

            // —— 最近的敌人在屏幕外: 贴边箭头 ——
            var cam = Cam; if (cam == null || P == null) return;
            Actor near = null; float nd = 1e9f;
            foreach (var a in Sim.Actors) { if (a.Team != Team.Enemy || a.Dead || a.Gone || a.Phantom || Sim.IsRescueEye(a)) continue; float d = HDistXZ(P.Pos, a.Pos); if (d < nd) { nd = d; near = a; } }
            if (near == null) return;
            var sp = cam.WorldToScreenPoint(U.V(near.Chest)); bool front = sp.z > 0; float gx = sp.x, gy = H - sp.y;
            if (front && gx > 0 && gx < W && gy > 0 && gy < H) return;
            var dir = new Vector2(sp.x - W * .5f, -(sp.y - H * .5f)); if (!front) dir = -dir; if (dir.sqrMagnitude < 1) dir = Vector2.up;
            dir.Normalize(); float kk = Mathf.Min((W * .5f - 70 * s) / Mathf.Max(.001f, Mathf.Abs(dir.x)), (H * .5f - 60 * s) / Mathf.Max(.001f, Mathf.Abs(dir.y)));
            var at = new Vector2(W * .5f, H * .5f) + dir * kk;
            string arrow = Mathf.Abs(dir.x) > Mathf.Abs(dir.y) ? (dir.x > 0 ? "▶" : "◀") : (dir.y > 0 ? "▼" : "▲");
            Hud.Text(new Rect(at.x - 80 * s, at.y - 22 * s, 160 * s, 44 * s), arrow + " " + near.Name + " " + Mathf.RoundToInt(nd) + "米", Hud.Label, new Color(1f, .6f, .5f), TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------ 开发 / 截图(AutoShot)
        /// <summary>
        /// AutoShot 指令: ch5(同标题按钮) / rescue [god](直接开战) / rsvoyage [u](飞舟过涧过场, 可定在 u) / rsambush / rscam 0..3 /
        /// rseye i [hp比例|break](改阵眼) / rskeepers i(斩尽该眼守卫) / rstime 秒(改剩余时间) / rspulse(立即阵震前摇) / rscollapse(只碎五眼) / rswin(碎眼并杀光敌方) / rsinfo。
        /// </summary>
        public string RescueShot(string[] a)
        {
            string c = a[0];
            if (c == "ch5") { RestoreQingyunHero(); StartChapter5Entry(); return ""; }
            if (c == "rescue")
            {
                if (Journey == null) { Journey = new JourneyState(Npcs); Journey.NewGame(); }
                Sim.T.God = a.Length > 1 && a[1] == "god"; Phase = Phase.Story; Sim.Story5 = S5; RescueMusic(); RescueCam = 0;
                Sim.OnRescueFailed = t => _rescueFail = t ?? ""; Sim.StartFight(Sim.RescueKind); Sim.Ready = 0; return "";
            }
            if (c == "rsvoyage")
            {
                Phase = Phase.Story; Sim.Story5 = S5; Sim.LoadScene(Sim.RescueScene); Sim.RescueBoard(); Sim.Mode = GameMode.Dialogue; RescueCam = 1; SnapRescueCam();
                if (a.Length > 1 && Sim.Rescue != null) { float u = float.Parse(a[1]); Sim.Rescue.BoatU = u; if (u > 1) { Sim.Rescue.AmbushT = Sim.Time; RescueCam = 2; } }
                return "";
            }
            if (c == "rscam") { RescueCam = a.Length > 1 ? int.Parse(a[1]) : 0; SnapRescueCam(); return ""; }
            var R = Sim.Rescue; if (R == null) return "no rescue | ";
            if (c == "rsambush") { Sim.RescueAmbush(); RescueCam = 2; return ""; }
            if (c == "rseye" && a.Length > 2)
            {
                var e = R.Eyes[int.Parse(a[1])];
                if (a[2] == "break") { foreach (var k in e.Keepers) if (!k.Dead) k.Hp = 0; e.A.Hp = 0; Sim.KillActor(e.A); foreach (var k in e.Keepers) if (!k.Dead) Sim.KillActor(k); }
                else e.A.Hp = e.A.MaxHp * float.Parse(a[2]);
                return "";
            }
            if (c == "rskeepers" && a.Length > 1) { var e = R.Eyes[int.Parse(a[1])]; foreach (var k in e.Keepers) if (!k.Dead) Sim.KillActor(k); return ""; }
            if (c == "rsbreak" && a.Length > 1)
            {   // rsbreak 名字前缀…: 打坏飞舟上名字以此开头的部件(走 Core 的 DamageStructure, 连带的塌落照常发生)
                int n = 0; for (int i = 1; i < a.Length; i++) foreach (var s in Sim.Env.Structures) if (s.Name.StartsWith(a[i]) && !s.Indestructible && s.State != StructState.Destroyed && s.Id >= RescueShipPlan.IdBase) { Sim.DamageStructure(s, s.Hp + 1, null); n++; }
                return "rsbreak " + n + " | ";
            }
            if (c == "rsship")
            {
                var S = Sim.Ship; var v = _sceneRoot != null ? _sceneRoot.GetComponent<RescueView>() : null;
                return S == null ? "no ship | " : "ship unityPos=" + U.V(S.Pos).ToString("0.0") + " yaw=" + S.Yaw.ToString("0.00") + " mounts=" + S.MountsAlive + " crew=" + S.CrewAlive + "/" + S.Crew.Count + " core=" + (S.Core != null ? S.Core.Hp.ToString("0") : "-") + " boarders=" + S.Boarders.Count + " waves=" + S.BoardWaves + " hits=" + S.BoltHits + " lost=" + S.PartsLost + " " + (v != null ? v.ShipInfo() : "") + " | ";
            }
            if (c == "rstime" && a.Length > 1) { R.Elapsed = R.Limit - float.Parse(a[1]); return ""; }
            if (c == "rspulse") { R.PulseIn = RT.PULSE_WARN - .01f; return ""; }
            if (c == "rswin") { foreach (var e in R.Eyes) if (!e.Broken) { foreach (var k in e.Keepers) if (!k.Dead) Sim.KillActor(k); Sim.KillActor(e.A); } foreach (var x in Sim.Actors.ToArray()) if (x.Team == Team.Enemy && !x.Dead && !x.Gone) Sim.KillActor(x); return ""; }      // 破阵后要杀光邪修与妖禽才胜
            if (c == "rscollapse") { foreach (var e in R.Eyes) if (!e.Broken) Sim.KillActor(e.A); return ""; }      // 只碎五眼(看破阵震荡与之后的接着打)
            if (c == "rsinfo")
            {
                string eyes = ""; foreach (var e in R.Eyes) eyes += e.Elem + (e.Broken ? "x" : Mathf.RoundToInt(e.HpK * 100) + "%k" + e.KeepersAlive + "b" + e.BeastsAlive + "s" + R.SquadAlive(e.I)) + " ";
                return "rescue t=" + R.Elapsed.ToString("0") + " left=" + R.TimeLeft.ToString("0") + " voyage=" + R.Voyage + " u=" + R.BoatU.ToString("0.00") + " eyes=" + eyes + "party=" + R.PartyAlive + "/" + R.Party.Count + " pulses=" + R.Pulses + " collapsed=" + R.Collapsed + " foes=" + Sim.RescueFoesLeft() + " shock=" + R.ShockLeft.ToString("0.0") + " won=" + R.Won +" fail=" + Sim.RescueFailed + " mode=" + Sim.Mode + " actors=" + Sim.Actors.Count + " | ";
            }
            return "";
        }
    }
}
