using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 正道第六章「酣战 · 观星楼」: 旅程入口(第五章之后找试剑执事)、标题直入、剧情流程(开场远景对白 → 率禁军攻观星楼 → 尾声绕台)、
    /// 战斗 HUD(当前目标 / 楼层进度 / 各层黑甲军/禁军余数 / 魔道小队血条 / 目标标记与屏外箭头 / 血星预警)、败北面板。玩法见 Core/Sim/Sim.Guanxing.cs。
    /// </summary>
    public partial class GameApp
    {
        StoryLines _s6;
        /// <summary>GuanxingView 的过场镜头: 0 = 不接管, 1 = 开场远景推近, 2 = 尾声绕观星台。</summary>
        public int GuanxingCam;
        public StoryLines S6 { get { if (_s6 == null) { try { var j = ReadData("story6_lines.json"); if (j != null) _s6 = StoryLines.Parse(j); } catch (Exception e) { Debug.LogWarning("[Qingyun] story6: " + e.Message); } if (_s6 == null) _s6 = new StoryLines(); } return _s6; } }
        public const string Chapter6Title = "第六章 · 酣战";

        static void GuanxingMusic() { if (!GameAudio.FightFirst.ContainsKey(Qingyun.Core.Sim.GxKind)) GameAudio.FightFirst[Qingyun.Core.Sim.GxKind] = "chihei_juebie"; }

        // ------------------------------------------------------------ 入口
        /// <summary>标题「第六章」: 直接按第五章之后的进度开一段旅程。</summary>
        public void StartChapter6Entry()
        {
            Dev.Open = false; Ctl.InputBlocked = false; Hud.BigMessage = "";
            Journey = new JourneyState(Npcs); Journey.NewGame(); Journey.Site = "plaza";
            foreach (var f in new[] { "exam_started", "exam_done", "ch2_done", "jindan_breakthrough", "town_story_started", "town_story_done", "hunt_started", "hunt_done", "rescue_started", "rescue_done", "guanxing_started" }) Journey.SetFlagTrue(f);
            Journey.GongfaLevels["qingyun"] = 4; Journey.GongfaLevels["guanwei"] = 2;
            var P = Sim.Player;
            P.Gongfa = new List<GongfaLv> { new GongfaLv("qingyun", 4), new GongfaLv("guanwei", 2) };
            P.Realm = 2; P.Stage = 3; Sim.GxSetupHero(P);
            FadeThen(StartChapter6);
        }

        /// <summary>旅程里: 第五章之后与试剑执事交谈 → 第六章。返回 true = 已接管这次交谈。</summary>
        bool TryBeginGuanxing(TownNpc n)
        {
            if (n.Def == null || n.Def.Id != "exam_deacon" || !Journey.Flag("rescue_done") || Journey.Flag("guanxing_done") || Sim.Player.Realm < 2) return false;
            var lines = S6.Section("deacon_call"); if (lines == null || lines.Count == 0) lines = new List<DialogueLine> { new DialogueLine("试剑执事", "陆沉，皇城急讯：观星楼失陷。即刻动身。") };
            Sim.Mode = GameMode.Dialogue; Ctl.SetCursor(false);
            Hud.StartDialogue(lines, () => { Journey.SetFlagTrue("guanxing_started"); SaveJourney(); Hud.TopText = ""; FadeThen(StartChapter6); });
            return true;
        }

        /// <summary>第六章流程: 观星楼 → 开场远景(对白) → 率禁军攻楼 → 尾声绕台 → 回山门地图。</summary>
        void StartChapter6()
        {
            foreach (var nn in _npcs) if (nn.View != null) nn.View.Destroy(); _npcs.Clear();
            Hud.TopText = ""; Phase = Phase.Story; Sim.Sandbox = false; GuanxingMusic();
            var r = Runner = MakeRunner(); var L = S6;
            Sim.Story6 = L;
            var P = Sim.Player; Sim.GxSetupHero(P); Sim.RemoveEnemies();
            if (Journey != null) { Journey.GongfaLevels["qingyun"] = Mathf.Max(4, Journey.GongfaLevels.TryGetValue("qingyun", out var q) ? q : 0); Journey.GongfaLevels["guanwei"] = Mathf.Max(2, Journey.GongfaLevels.TryGetValue("guanwei", out var g) ? g : 0); }
            r.Steps = new List<StoryStep>
            {
                new StoryStep { Type = StepType.Scene, Arg = GuanxingPlan.Scene },
                new StoryStep { Type = StepType.Fn, Fn = () => { var sp = GuanxingPlan.Spawn; var pp = Sim.Player; pp.Pos = new Vec3(sp.X, Sim.FloorAt(sp.X, sp.Z), sp.Z); pp.Fly = false; pp.OnGround = true; pp.Yaw = Mathf.PI; GuanxingCam = 1; SnapGuanxingCam(); } },
                new StoryStep { Type = StepType.Dialogue, Lines = L.Section("gx_intro") },
                new StoryStep { Type = StepType.Fn, Fn = () => { GuanxingCam = 0; Rig.Snap = true; } },
                new StoryStep { Type = StepType.Fight, Arg = Qingyun.Core.Sim.GxKind },
                new StoryStep { Type = StepType.Fn, Fn = () => { GuanxingCam = 2; SnapGuanxingCam(); } },
                new StoryStep { Type = StepType.Dialogue, Lines = L.Section("gx_outro") },
                new StoryStep { Type = StepType.Fn, Fn = EndChapter6 },
            };
            r.Step = 0; r.NextStep();
        }

        void SnapGuanxingCam() { var v = _sceneRoot != null ? _sceneRoot.GetComponent<GuanxingView>() : null; if (v != null) v.SnapCam(); }

        void EndChapter6()
        {
            GuanxingCam = 0; Sim.ExitGuanxing(); Sim.Story1 = S1; Sim.Story2 = S2; Sim.Story3 = S3;
            if (Journey != null) { Journey.Stage = "epilogue"; Journey.SetFlagTrue("guanxing_done"); SaveJourney(); }
            Hud.ShowBanner(Chapter6Title + "　完", 1);
            Sim.Mode = GameMode.Dialogue; GoMap();
        }

        void GuanxingRetry() { Hud.BigMessage = ""; GuanxingCam = 0; Sim.Story6 = S6; Sim.StartFight(Qingyun.Core.Sim.GxKind); Ctl.SetCursor(true); Rig.Snap = true; }
        void GuanxingGiveUp()
        {
            GuanxingCam = 0; Sim.ExitGuanxing(); Sim.Story1 = S1; Sim.Story2 = S2; Sim.Story3 = S3;
            if (Journey != null && Journey.Active) GoMap(); else ToTitle();
        }

        // ------------------------------------------------------------ HUD
        /// <summary>当前目标结构(观星门 / 楼门; 主角在楼外时), 楼内与观星台为 null。</summary>
        static Structure GxObjective(GuanxingState G)
        {
            if (G.HeroFloor != 0) return null;
            if (G.Stage == 0) return G.Gate; if (G.Stage == 1) return G.Door;
            return null;
        }

        void DrawGuanxingHud()
        {
            if (Sim == null || Phase == Phase.Title || Phase == Phase.Map || !Sim.GxOn) return;
            var G = Sim.Gx; float W = Screen.width, H = Screen.height, s = Mathf.Clamp(H / 900f, .7f, 1.5f), t = Time.unscaledTime;
            bool fight = Sim.Mode == GameMode.Fight || Sim.Mode == GameMode.Dead || Sim.Mode == GameMode.Wait;
            var P = Local;
            if (fight && !G.Won && !Hud.InDialogue)
            {
                // —— 顶部: 当前目标 ——
                int st = Mathf.Clamp(G.Stage, 0, Qingyun.Core.Sim.GxStageText.Length - 1);
                float cw = 640 * s, cx = (W - cw) * .5f, cy = 20 * s;
                Hud.Box(new Rect(cx, cy, cw, 54 * s), new Color(.04f, .03f, .03f, .62f)); Hud.Frame(new Rect(cx, cy, cw, 54 * s), new Color(.75f, .25f, .2f, .8f), 1.2f);
                Hud.Text(new Rect(cx, cy + 2 * s, cw, 28 * s), "【" + GuanxingPlan.FloorNames[Mathf.Clamp(G.HeroFloor, 0, 5)] + "】", Hud.Label, new Color(1f, .82f, .55f), TextAnchor.MiddleCenter);
                Hud.Text(new Rect(cx, cy + 26 * s, cw, 26 * s), Qingyun.Core.Sim.GxStageText[st], Hud.Label, new Color(.95f, .93f, .88f), TextAnchor.MiddleCenter);
                if (G.StarOn) Hud.Text(new Rect(0, H * .64f, W, 36 * s), "血星将落！出红圈", Hud.Title, new Color(1f, .3f + .3f * Mathf.Sin(t * 14), .25f), TextAnchor.MiddleCenter);
                DrawGxSkyBar(cx, cy + 58 * s, cw, s, t);

                // —— 右侧: 楼层进度 ——
                float px = W - 290 * s, py = 140 * s, pw = 274 * s, rowH = 24 * s;
                var panel = new Rect(px, py, pw, 40 * s + rowH * 6); Hud.Box(panel, new Color(.04f, .03f, .03f, .72f)); Hud.Frame(panel, new Color(.75f, .3f, .22f, .8f), 1.2f);
                Hud.Text(new Rect(px + 10 * s, py + 6 * s, pw - 20 * s, 24 * s), "观星楼", Hud.Label, new Color(1f, .8f, .55f));
                Hud.Text(new Rect(px + 10 * s, py + 6 * s, pw - 20 * s, 24 * s), "禁军 " + G.AlliesAlive() + "/" + G.Allies.Count, Hud.Small, new Color(1f, .85f, .4f), TextAnchor.MiddleRight);
                for (int f = 0; f <= 5; f++)
                {
                    float ry = py + 34 * s + f * rowH; bool here = G.HeroFloor == f;
                    bool cleared = f == 0 ? G.Door != null && G.Door.State == StructState.Destroyed : f <= 4 ? G.Cleared[f] : G.Won;
                    int left = G.SoldiersAlive(f), mine = G.AlliesAlive(f);
                    string txt = (cleared ? "✓ " : here ? "▶ " : "　") + GuanxingPlan.FloorNames[f] + (left > 0 ? "　黑甲 " + left : "") + (mine > 0 ? "　禁军 " + mine : "");
                    if (here) Hud.Box(new Rect(px + 3, ry - 1, pw - 6, rowH - 2), new Color(.8f, .3f, .2f, .16f + .06f * Mathf.Sin(t * 4)));
                    Hud.Text(new Rect(px + 10 * s, ry, pw - 20 * s, rowH), txt, Hud.Small, cleared ? new Color(.6f, .9f, .65f) : here ? new Color(1f, .9f, .7f) : new Color(.78f, .76f, .72f));
                }
                // —— 魔道小队 ——
                float sy = panel.yMax + 8 * s; int shown = 0;
                foreach (var q in G.Squad)
                {
                    if (q.Gone) continue;
                    var bar = new Rect(px, sy + shown * 34 * s + 16 * s, pw, 10 * s);
                    Hud.Text(new Rect(px, sy + shown * 34 * s, pw, 16 * s), q.Name + (q == G.Leader ? "（风雨楼）" : q == G.Deputy ? "（转仪）" : "") + (q.Dead ? "　殒" : ""), Hud.Small, q.Dead ? new Color(.5f, .5f, .5f) : new Color(1f, .6f, .55f));
                    Hud.Box(bar, new Color(0, 0, 0, .65f)); if (!q.Dead) Hud.Box(new Rect(bar.x + 1, bar.y + 1, (bar.width - 2) * Mathf.Clamp01(q.Hp / Mathf.Max(1, q.MaxHp)), bar.height - 2), new Color(.8f, .2f, .25f));
                    shown++;
                }
                // —— 随军: 龙虎坛高功、玄岳护法(Core/Sim/Sim.Guanxing.Escort.cs) ——
                var esc = Sim.GxEsc;
                if (esc != null)
                    foreach (var q in new[] { esc.Priest, esc.Guard })
                    {
                        if (q == null || q.Gone) continue;
                        var bar = new Rect(px, sy + shown * 34 * s + 16 * s, pw, 10 * s);
                        string tag = q == esc.Priest ? (q.FlAltarOn && Qingyun.Core.Sim.FixedSiteOf(q) == esc.Altar ? "（开坛）" : esc.PriestIn ? "（守坛）" : "（随军）") : "（护法）";
                        Hud.Text(new Rect(px, sy + shown * 34 * s, pw, 16 * s), q.Name + tag + (q.Dead ? "　殒" : ""), Hud.Small, q.Dead ? new Color(.5f, .5f, .5f) : new Color(.6f, .85f, 1f));
                        Hud.Box(bar, new Color(0, 0, 0, .65f)); if (!q.Dead) Hud.Box(new Rect(bar.x + 1, bar.y + 1, (bar.width - 2) * Mathf.Clamp01(q.Hp / Mathf.Max(1, q.MaxHp)), bar.height - 2), new Color(.3f, .6f, .95f));
                        shown++;
                    }

                // —— 目标标记(世界 → 屏幕) / 屏外箭头 ——
                var cam = Cam; var obj = GxObjective(G);
                if (cam != null && P != null)
                {
                    Vector3 wp; string label;
                    if (obj != null && obj.State != StructState.Destroyed) { float top = obj.Boxes.Count > 0 ? obj.Boxes[0].Y1 : 3; wp = new Vector3(obj.X, top + 2f, -obj.Z); label = obj.Name; }
                    else if (G.Stage >= 6 && G.Deputy != null && !G.Deputy.Dead && !G.Deputy.Gone) { wp = U.V(G.Deputy.Pos) + Vector3.up * 2.6f; label = "霍蚀（转仪）"; }
                    else { wp = Vector3.zero; label = null; }
                    // 本层已肃清: 指天井(御剑上楼; 禁军走西南角木梯)
                    if (G.HeroFloor >= 1 && G.HeroFloor <= 4 && G.Cleared[G.HeroFloor]) { wp = new Vector3(GuanxingPlan.TC.X, GuanxingPlan.FloorY(G.HeroFloor) + 4f, -GuanxingPlan.TC.Z); label = "天井（上楼）"; }
                    if (label != null)
                    {
                        var sp = cam.WorldToScreenPoint(wp); bool front = sp.z > 0; float gx = sp.x, gy = H - sp.y; var col = new Color(1f, .45f, .35f);
                        float d = Vector3.Distance(U.V(P.Pos), wp);
                        if (front && gx > 0 && gx < W && gy > 0 && gy < H)
                        {
                            Hud.Text(new Rect(gx - 90 * s, gy - 30 * s, 180 * s, 22 * s), "◆ " + label, Hud.Label, col, TextAnchor.MiddleCenter);
                            Hud.Text(new Rect(gx - 90 * s, gy - 10 * s, 180 * s, 18 * s), Mathf.RoundToInt(d) + "米", Hud.Small, new Color(.95f, .9f, .85f), TextAnchor.MiddleCenter);
                            if (obj != null && obj.MaxHp > 1 && !obj.Indestructible && label == obj.Name)
                            {
                                var hb = new Rect(gx - 50 * s, gy + 8 * s, 100 * s, 6 * s); Hud.Box(hb, new Color(0, 0, 0, .6f));
                                Hud.Box(new Rect(hb.x + 1, hb.y + 1, (hb.width - 2) * Mathf.Clamp01(obj.Hp / obj.MaxHp), hb.height - 2), col);
                            }
                        }
                        else
                        {
                            var dir = new Vector2(sp.x - W * .5f, -(sp.y - H * .5f)); if (!front) dir = -dir; if (dir.sqrMagnitude < 1) dir = Vector2.up;
                            dir.Normalize(); float k = Mathf.Min((W * .5f - 80 * s) / Mathf.Max(.001f, Mathf.Abs(dir.x)), (H * .5f - 70 * s) / Mathf.Max(.001f, Mathf.Abs(dir.y)));
                            var at = new Vector2(W * .5f, H * .5f) + dir * k;
                            string arrow = Mathf.Abs(dir.x) > Mathf.Abs(dir.y) ? (dir.x > 0 ? "▶" : "◀") : (dir.y > 0 ? "▼" : "▲");
                            Hud.Text(new Rect(at.x - 80 * s, at.y - 22 * s, 160 * s, 44 * s), arrow + " " + label, Hud.Title, col, TextAnchor.MiddleCenter);
                        }
                    }
                }
            }
            if (Sim.Mode == GameMode.Dead && !Hud.InDialogue)
            {
                float bw = 150 * s, bh = 44 * s, y = H * .4f + 140;
                if (Button(new Rect(W * .5f - bw - 12 * s, y, bw, bh), "重来")) GuanxingRetry();
                if (Button(new Rect(W * .5f + 12 * s, y, bw, bh), Journey != null && Journey.Active ? "回山门" : "返回")) GuanxingGiveUp();
            }
        }

        /// <summary>
        /// 远天斗法的交锋进度(目标栏下方): 左正道(金)、右邪道(红), 游标 = Edge; 下面一行说此刻为什么在动(霍蚀转仪 / 法坛镇星枢 / 星枢复位)。
        /// </summary>
        void DrawGxSkyBar(float cx, float y, float cw, float s, float t)
        {
            var S = Sim.GxSkyS; if (S == null) return;
            float bw = cw * .62f, bx = cx + (cw - bw) * .5f, bh = 10 * s;
            Hud.Box(new Rect(cx + (cw - bw) * .5f - 64 * s, y - 2 * s, bw + 128 * s, 34 * s), new Color(.04f, .03f, .03f, .55f));
            Hud.Text(new Rect(bx - 60 * s, y - 3 * s, 56 * s, 16 * s), "正道", Hud.Small, new Color(1f, .85f, .45f), TextAnchor.MiddleRight);
            Hud.Text(new Rect(bx + bw + 4 * s, y - 3 * s, 56 * s, 16 * s), "邪道", Hud.Small, new Color(1f, .4f, .35f), TextAnchor.MiddleLeft);
            var bar = new Rect(bx, y + 1 * s, bw, bh); Hud.Box(bar, new Color(0, 0, 0, .7f));
            float k = Mathf.Clamp01((S.Edge + 1) * .5f), mid = bar.x + bar.width * .5f, at = bar.x + bar.width * k;
            if (at >= mid) Hud.Box(new Rect(mid, bar.y + 1, at - mid, bar.height - 2), new Color(.85f, .2f, .2f, .9f)); else Hud.Box(new Rect(at, bar.y + 1, mid - at, bar.height - 2), new Color(1f, .8f, .35f, .9f));
            Hud.Box(new Rect(mid - 1, bar.y - 2 * s, 2, bar.height + 4 * s), new Color(1, 1, 1, .5f));
            Hud.Box(new Rect(at - 2 * s, bar.y - 3 * s, 4 * s, bar.height + 6 * s), new Color(1f, .95f, .85f, .95f));
            string why = S.Jamming ? (S.Pressed ? "远天斗法 · 霍蚀转仪扰乱星枢（法坛镇着，慢了一半）" : "远天斗法 · 霍蚀转仪扰乱星枢，交锋线正往邪道推") : Sim.Gx.Deputy != null && Sim.Gx.Deputy.Dead ? "远天斗法 · 星枢复位，正道元婴借大阵反扑" : "远天斗法 · 霍蚀撒了手，星枢暂歇";
            Hud.Text(new Rect(cx, y + bh + 2 * s, cw, 18 * s), why, Hud.Small, S.Jamming ? new Color(1f, .6f + .1f * Mathf.Sin(t * 3), .5f) : new Color(.85f, .85f, .8f), TextAnchor.MiddleCenter);
        }

        // ------------------------------------------------------------ 开发 / 截图(AutoShot)
        /// <summary>
        /// AutoShot 指令: ch6(同标题按钮) / gx [god](直接开战) / gxstage N(破掉 N 之前的门、清掉之前各层的黑甲兵并把主角放到该层, 6 = 观星台) /
        /// gxcam 0..2(过场镜头) / gxtp 层(把主角放到某层) / gxbreak 名字前缀(打坏名字以此开头的楼体部件, 如 院墙·南西·3) / gxstar(立刻落一颗血星) / gxwin(斩尽小队) / gxinfo。
        /// </summary>
        public string GuanxingShot(string[] a)
        {
            string c = a[0];
            if (c == "ch6") { RestoreQingyunHero(); StartChapter6Entry(); return ""; }
            if (c == "gx")
            {
                if (Journey == null) { Journey = new JourneyState(Npcs); Journey.NewGame(); }
                Sim.T.God = a.Length > 1 && a[1] == "god"; Phase = Phase.Story; Sim.Story6 = S6; GuanxingMusic(); GuanxingCam = 0;
                Sim.StartFight(Qingyun.Core.Sim.GxKind); Sim.Ready = 0; Rig.Snap = true; return "";
            }
            if (c == "gxcam") { GuanxingCam = a.Length > 1 ? int.Parse(a[1]) : 0; if (GuanxingCam > 0) Sim.Mode = GameMode.Dialogue; SnapGuanxingCam(); return ""; }
            var G = Sim.Gx; if (G == null) return "no guanxing | ";
            void Break(Structure x) { if (x != null && x.State != StructState.Destroyed) Sim.DamageStructure(x, x.Hp + 1, Sim.Player); }
            void Tp(int f)
            {
                var P = Sim.Player; float y = f <= 0 ? 0 : f >= 5 ? GuanxingPlan.SummitY : GuanxingPlan.FloorY(f);
                var at = f <= 0 ? new Vec3(0, 0, GuanxingPlan.CZ1 - 8) : f >= 5 ? new Vec3(0, y, GuanxingPlan.TC.Z + 18) : new Vec3(-14, y, GuanxingPlan.TC.Z + 14);
                P.Pos = new Vec3(at.X, y + .05f, at.Z); P.Vel = Vec3.Zero; P.Fly = false; P.OnGround = true; P.Yaw = Mathf.PI; Rig.Snap = true;
            }
            if (c == "gxstage" && a.Length > 1)
            {
                int n = int.Parse(a[1]);
                if (n >= 1) Break(G.Gate); if (n >= 2) Break(G.Door);
                for (int k = 1; k <= 4 && k <= n - 2; k++) foreach (var x in G.Soldiers) if (x.Floor == k && !x.A.Dead) Sim.KillActor(x.A);      // 之前各层的黑甲兵算已肃清
                Tp(n <= 1 ? 0 : Mathf.Min(5, n - 1)); return "";
            }
            if (c == "gxtp" && a.Length > 1) { Tp(int.Parse(a[1])); return ""; }
            if (c == "gxbreak" && a.Length > 1) { int nb = 0; foreach (var x in Sim.Env.Structures) if (x.Name != null && x.Name.StartsWith(a[1], System.StringComparison.Ordinal) && !x.Indestructible && x.State != StructState.Destroyed) { Break(x); nb++; } return "gxbreak " + nb + " | "; }
            if (c == "gxstar") { G.StarT = 0; return ""; }
            if (c == "gxwin") { foreach (var q in G.Squad) if (!q.Dead) Sim.KillActor(q); return ""; }
            if (c == "gxinfo")
            {
                string sq = ""; foreach (var q in G.Squad) sq += q.Name + (q.Dead ? "x" : Mathf.RoundToInt(q.Hp) + "") + " ";
                return "guanxing t=" + G.Elapsed.ToString("0") + " stage=" + G.Stage + " floor=" + G.HeroFloor + " max=" + G.MaxFloor + " soldiers=" + G.SoldiersAlive() + "/" + G.Soldiers.Count + " allies=" + G.AlliesAlive() + "/" + G.Allies.Count + " allyKills=" + G.AllyKills + " squad=" + sq + "shots=" + G.Shots.Count +
                    " arrows=" + G.ArrowHits + " melee=" + G.MeleeHits + " stars=" + G.StarN + " won=" + G.Won + " mode=" + Sim.Mode + " actors=" + Sim.Actors.Count + " | ";
            }
            return "";
        }
    }
}
