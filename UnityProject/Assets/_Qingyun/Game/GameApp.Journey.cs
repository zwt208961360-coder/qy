using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>标题菜单 / 旅程流程(第一章 → 长老对白 → 2D 地图 → 地点 → 第二章云海群战 → 尾声)。</summary>
    public partial class GameApp
    {
        TownInfo _town; readonly List<TownNpc> _npcs = new List<TownNpc>(); GameObject _exitMarker; bool _deaconWelcomePositioned;
        bool _cultivationOpen; int _cultivationTab;
        Vector2 _mapPos = new Vector2(.5f, .85f); string _mapNear = "";
        string _prompt = "";

        static readonly Dictionary<string, Vector2> MapSites = new Dictionary<string, Vector2>
        {
            ["plaza"] = new Vector2(.50f, .84f), ["hall"] = new Vector2(.27f, .58f), ["quiet"] = new Vector2(.16f, .30f),
            ["herb"] = new Vector2(.76f, .50f), ["duel"] = new Vector2(.55f, .26f), ["dock"] = new Vector2(.86f, .78f),
        };

        // ------------------------------------------------------------ 绘制小工具
        bool Button(Rect r, string text, bool enabled = true)
        {
            var e = Event.current; bool hover = r.Contains(e.mousePosition) && enabled;
            Hud.Box(r, hover ? new Color(.25f, .18f, .08f, .95f) : new Color(.06f, .06f, .08f, .85f)); Hud.Frame(r, enabled ? new Color(.86f, .7f, .3f) : new Color(.4f, .4f, .4f), hover ? 2.5f : 1.5f);
            Hud.Text(r, text, Hud.Title, enabled ? new Color(1f, .93f, .75f) : new Color(.5f, .5f, .5f), TextAnchor.MiddleCenter);
            if (hover && e.type == EventType.MouseDown && e.button == 0) { e.Use(); if (Audio != null) Audio.Play("cue", .5f); return true; }
            return false;
        }

        // ------------------------------------------------------------ 标题
        void DrawTitle()
        {
            float W = Screen.width, H = Screen.height, s = Mathf.Clamp(H / 900f, .7f, 1.5f);
            Hud.Box(new Rect(0, 0, W * .36f, H), new Color(.04f, .04f, .06f, .82f)); Hud.Box(new Rect(W * .36f, 0, 3, H), new Color(.86f, .7f, .3f, .8f));
            Hud.Text(new Rect(0, H * .08f, W * .36f, 110 * s), "青云试剑", Hud.Big, new Color(1f, .9f, .55f), TextAnchor.MiddleCenter);
            Hud.Text(new Rect(0, H * .08f + 100 * s, W * .36f, 30), "云海之上，以剑问道", Hud.Title, new Color(.85f, .9f, 1f), TextAnchor.MiddleCenter);
            float bw = W * .36f - 80, x = 40, y = H * .34f, bh = 44 * s, g = 10 * s;
            if (_titleMenu == "tower") DrawTowerMenu(x, y, bw, bh, g, s);      // 试剑塔塔门(GameApp.Tower.cs)
            else if (_titleMenu == "qingyun")
            {
                y = H * .28f; bh *= .82f; g *= .6f;      // 第一到六章全列出来, 共 12 个按钮: 收紧排布, 免得压到底部键位说明
                Hud.Text(new Rect(x, y - 40 * s, bw, 32 * s), "— 青云线 —", Hud.Title, new Color(.85f, .92f, 1f), TextAnchor.MiddleCenter);
                bool hasSave = !string.IsNullOrEmpty(PlayerPrefs.GetString(JourneyState.SaveKey, ""));
                if (Button(new Rect(x, y, bw, bh), "从头来过")) { RestoreQingyunHero(); NewJourney(); } y += bh + g;
                if (Button(new Rect(x, y, bw, bh), "继续旅程", hasSave)) { RestoreQingyunHero(); ContinueJourney(); } y += bh + g;
                if (Button(new Rect(x, y, bw, bh), "第一章 · 试剑选拔")) { RestoreQingyunHero(); StartChapter1Entry(); } y += bh + g;
                if (Button(new Rect(x, y, bw, bh), "第二章 · 云海群战")) { RestoreQingyunHero(); StartChapter2Entry(); } y += bh + g;
                if (Button(new Rect(x, y, bw, bh), "第三章 · 凡人城镇")) { RestoreQingyunHero(); StartChapter3Entry(); } y += bh + g;
                if (Button(new Rect(x, y, bw, bh), "第四章 · 围猎撼山兕")) { RestoreQingyunHero(); StartChapter4Entry(); } y += bh + g;
                if (Button(new Rect(x, y, bw, bh), Chapter5Title)) { RestoreQingyunHero(); StartChapter5Entry(); } y += bh + g;      // GameApp.Rescue.cs
                if (Button(new Rect(x, y, bw, bh), Chapter6Title)) { RestoreQingyunHero(); StartChapter6Entry(); } y += bh + g;      // GameApp.Guanxing.cs
                if (Button(new Rect(x, y, bw, bh), "演武场 · 木傀儡")) { RestoreQingyunHero(); StartArena("puppet"); } y += bh + g;
                if (Button(new Rect(x, y, bw, bh), "演武场 · 赵凌")) { RestoreQingyunHero(); StartArena("zhaoling"); } y += bh + g;
                if (Button(new Rect(x, y, bw, bh), "演武场 · 云海群战")) { RestoreQingyunHero(); StartArena("cloudgroup"); } y += bh + g;
                if (Button(new Rect(x, y, bw, bh), "返回")) _titleMenu = "";
            }
            else if (_titleMenu == "evil")
            {
                Hud.Text(new Rect(x, y - 40 * s, bw, 32 * s), "— 邪道 · 雾都线 —", Hud.Title, new Color(1f, .62f, .55f), TextAnchor.MiddleCenter);
                // 所有关卡默认全开放; 通关记录(EvilUnlocked* 键 = 前一章已通关)只用来标「已通关」
                if (Button(new Rect(x, y, bw, bh), EvilUnlocked ? "第一章 · 山道截杀（已通关）" : "第一章 · 山道截杀")) StartEvilChapter(1); y += bh + g;
                if (Button(new Rect(x, y, bw, bh), EvilUnlocked3 ? "第二章 · 夜袭灵光寺（已通关）" : "第二章 · 夜袭灵光寺")) StartEvilChapter(2); y += bh + g;
                if (Button(new Rect(x, y, bw, bh), EvilUnlocked4 ? "第三章 · 古修洞府（已通关）" : "第三章 · 古修洞府")) StartEvilChapter(3); y += bh + g;
                if (Button(new Rect(x, y, bw, bh), EvilUnlocked5 ? Evil4Title + "（已通关）" : Evil4Title)) StartEvilChapter(4); y += bh + g;      // GameApp.Evil4.cs
                if (Button(new Rect(x, y, bw, bh), Evil5Title)) StartEvilChapter(5); y += bh + g;      // GameApp.Evil5.cs
                if (Button(new Rect(x, y, bw, bh), "返回")) _titleMenu = "";
                y += bh + g * 2;
                var ws = Hud.Sized(Hud.Small, Mathf.RoundToInt(14 * s), true);
                Hud.Text(new Rect(x, y, bw, 120 * s), "你是墨寒，雾都风雨楼的杀手。\n各章都可直接挑选。", ws, new Color(.85f, .78f, .76f));
            }
            else
            {
                if (Button(new Rect(x, y, bw, bh), "青云线")) { _titleMenu = "qingyun"; RestoreQingyunHero(); } y += bh + g;
                if (Button(new Rect(x, y, bw, bh), "邪道 · 雾都线")) _titleMenu = "evil"; y += bh + g;
                if (Button(new Rect(x, y, bw, bh), "试剑塔")) _titleMenu = "tower"; y += bh + g;      // 十二层挑战(GameApp.Tower.cs)
                if (Button(new Rect(x, y, bw, bh), "联机（直连 / 3v3 房间）")) { RestoreQingyunHero(); OpenNet(); } y += bh + g;
                if (Button(new Rect(x, y, bw, bh), "神识显示凡人：" + (SenseView.Mortals ? "开" : "关"))) SenseView.Mortals = !SenseView.Mortals; y += bh + g;      // 人多时凡人进神识会卡(SenseView)
                if (Button(new Rect(x, y, bw, bh), "退出")) { Application.Quit(); }
            }
            // 键位说明改到背包里查看和修改(Backpack.cs), 标题页只留一句指引
            string keys = "进入游戏后按 " + KeyBinds.Label("bag") + " 打开背包：搭配法宝神通，查看和修改每一个按键";
            Hud.Text(new Rect(20, H - 54 * s, W * .5f, 50), keys, Hud.Small, new Color(.75f, .78f, .8f));
        }

        // ------------------------------------------------------------ 旅程
        public void NewJourney()
        {
            Dev.Open = false; Hud.BigMessage = ""; Journey = new JourneyState(Npcs); Journey.NewGame(); Journey.Stage = "await_deacon";
            Sim.Sandbox = false; Runner = MakeRunner();
            var P = Sim.Player; P.Gongfa = new List<GongfaLv> { new GongfaLv("qingyun", 1) }; P.Realm = Tuning.R_JIDI; P.Stage = 0;
            P.Loadout = new Loadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true, Pofog = 2, Palm = true };      // 主角自会破雾/破雾掌
            Sim.EnsurePools(P); Sim.ResetActor(P); Sim.ApplyRealm(P); EnterSite("plaza");
        }

        /// <summary>标题「第一章」: 新开旅程, 跳过广场报名, 直接进试剑选拔(青云心法1, 筑基初期)。</summary>
        public void StartChapter1Entry()
        {
            Dev.Open = false; Ctl.InputBlocked = false; Hud.BigMessage = ""; Hud.TopText = "";
            Journey = new JourneyState(Npcs); Journey.NewGame(); Journey.Site = "plaza"; Journey.SetFlagTrue("exam_started"); Journey.Stage = "exam";
            Sim.Sandbox = false; Runner = MakeRunner();
            var P = Sim.Player; P.Gongfa = new List<GongfaLv> { new GongfaLv("qingyun", 1) }; P.Realm = Tuning.R_JIDI; P.Stage = 0;
            P.Loadout = new Loadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true, Pofog = 2, Palm = true };      // 主角自会破雾/破雾掌
            Sim.EnsurePools(P); Sim.ResetActor(P); Sim.ApplyRealm(P);
            FadeThen(() => { foreach (var n in _npcs) if (n.View != null) n.View.Destroy(); _npcs.Clear(); Phase = Phase.Story; Runner.StartChapter1(S1); });
        }

        /// <summary>标题「第二章」: 按第一章打完、林霜调令已到的进度开旅程, 直接进云海群战(筑基后期, 青云心法2 + 观微诀1)。</summary>
        public void StartChapter2Entry()
        {
            Dev.Open = false; Ctl.InputBlocked = false; Hud.BigMessage = "";
            Journey = new JourneyState(Npcs); Journey.NewGame(); Journey.Site = "duel";
            foreach (var f in new[] { "exam_started", "exam_done", "lin_invitation_ready" }) Journey.SetFlagTrue(f);
            Journey.GongfaLevels["qingyun"] = 2; Journey.GongfaLevels["guanwei"] = 1;
            Sim.Sandbox = false; Runner = MakeRunner();
            var P = Sim.Player; P.Gongfa = new List<GongfaLv> { new GongfaLv("qingyun", 2), new GongfaLv("guanwei", 1) };
            P.Loadout = new Loadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true, Pofog = 2, Palm = true };
            P.Realm = Tuning.R_JIDI; P.Stage = 2; Sim.EnsurePools(P); Sim.ResetActor(P); Sim.ApplyRealm(P);
            StartCh2();
        }

        public void StartChapter3Entry()
        {
            Dev.Open = false; Ctl.InputBlocked = false; Hud.BigMessage = "";
            Journey = new JourneyState(Npcs); Journey.NewGame(); Journey.Stage = "town"; Journey.Site = "plaza";
            Journey.SetFlagTrue("exam_started"); Journey.SetFlagTrue("exam_done"); Journey.SetFlagTrue("ch2_done");
            Sim.Sandbox = false; Runner = MakeRunner();
            var P = Sim.Player;
            P.Gongfa = new List<GongfaLv> { new GongfaLv("qingyun", 2), new GongfaLv("guanwei", 1) }; Journey.GongfaLevels["qingyun"] = 2; Journey.GongfaLevels["guanwei"] = 1;      // 第三章起即会神识
            P.Loadout = new Loadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true, Pofog = 2, Palm = true };      // 主角自会破雾/破雾掌
            P.Realm = 2; P.Stage = 0; Sim.EnsurePools(P); Sim.ResetActor(P); Sim.ApplyRealm(P); Sim.Assist = true;
            EnterSite("plaza");
        }

        StoryRunner MakeRunner()
        {
            var r = new StoryRunner(Sim);
            r.BeforeFight = AskFight;
            r.ShowDialogue = lines => { Ctl.SetCursor(false); Hud.StartDialogue(lines, () => Runner.DialogueFinished()); };
            r.OnEnd = () =>
            {
                var lines = Journey.OnExamEnd(); Sim.Mode = GameMode.Dialogue;
                Hud.StartDialogue(lines, () => { SaveJourney(); GoMap(); });
            };
            r.OnEnd2 = () =>
            {
                var lines = Journey.OnCh2End(); var P = Sim.Player; { var qg = BagAllGongfa(P).Find(x => x.Id == "qingyun"); Journey.GongfaLevels["qingyun"] = qg.Id != null ? qg.Lv : 0; } /* 背包卸下青云心法也不丢层数 */ Sim.Mode = GameMode.Dialogue;
                lines.Add(new DialogueLine("林霜", "宗门赏了你一本《聚云诀》，闭关时自己琢磨。三十日后丹成，再去广场找试剑执事。"));
                Hud.StartDialogue(lines, () => { SaveJourney(); GoMap(); });
            };
            r.OnEnd3 = () =>
            {
                var lines = Journey.OnCh3End(); Sim.Mode = GameMode.Dialogue;
                Hud.StartDialogue(lines, () => { SaveJourney(); GoMap(); });
            };
            return r;
        }

        // ------------------------------------------------------------ 自愿开战 / 切磋
        string _choiceKind; Action _choiceFight, _choiceSkip; object _choice;
        static string FightName(string k) { return k == "puppet" ? "试炼木傀儡" : k == "zhaoling" ? "赵凌" : k == "town_blood_pit" ? "血池大阵中的五名筑基邪修" : k == Qingyun.Core.Sim.HuntKind ? "上古妖兽 · 撼山兕" : k == Qingyun.Core.Sim.RescueKind ? "锁龙阵五处阵眼 · 守阵邪修与噬灵鹫" : "云海群战"; }
        void AskFight(string kind, Action fight, Action skip)
        {
            _choiceKind = kind; _choiceFight = fight; _choiceSkip = skip; _choice = this; Ctl.SetCursor(false);
        }
        void DrawChoice()
        {
            if (_choice == null) return; float W = Screen.width, H = Screen.height, s = Mathf.Clamp(H / 900f, .7f, 1.5f);
            Hud.Box(new Rect(0, 0, W, H), new Color(0, 0, 0, .5f));
            var r = new Rect(W * .5f - 250 * s, H * .5f - 120 * s, 500 * s, 240 * s); Hud.Box(r, new Color(.05f, .05f, .08f, .95f)); Hud.Frame(r, new Color(.86f, .7f, .3f), 2);
            Hud.Text(new Rect(r.x, r.y + 18 * s, r.width, 36 * s), _choiceKind == "cloudgroup" ? "云海之战将启" : _choiceKind == "town_blood_pit" ? "凡人城镇 · 血池祭场" : _choiceKind == Qingyun.Core.Sim.HuntKind ? "断云谷 · 围猎撼山兕" : _choiceKind == Qingyun.Core.Sim.RescueKind ? "锁龙涧 · 五分钟破阵" : "对手在前", Hud.Title, new Color(1f, .9f, .55f), TextAnchor.MiddleCenter);
            Hud.Text(new Rect(r.x, r.y + 62 * s, r.width, 30 * s), "对手：" + FightName(_choiceKind), Hud.Label, new Color(.9f, .93f, 1f), TextAnchor.MiddleCenter);
            if (Button(new Rect(r.x + 30 * s, r.y + 120 * s, 200 * s, 56 * s), "迎战")) { var f = _choiceFight; _choice = null; Ctl.SetCursor(true); f(); }
            if (Button(new Rect(r.xMax - 230 * s, r.y + 120 * s, 200 * s, 56 * s), "跳过战斗")) { var k = _choiceSkip; _choice = null; Ctl.SetCursor(false); k(); }
            Hud.Text(new Rect(r.x, r.yMax - 34 * s, r.width, 24 * s), "跳过视同取胜", Hud.Small, new Color(.75f, .78f, .8f), TextAnchor.MiddleCenter);
        }

        /// <summary>在当前地点就地切磋: H 木傀儡 / Y 赵凌; 切磋中再按任一键认输收场。</summary>
        void TrySpar(string kind)
        {
            if (Phase != Phase.Town || Hud.InDialogue || _choice != null) return;
            if (Sim.Spar) { Sim.EndSpar(false); Hud.ShowBanner("切磋结束", 0); return; }
            if (Sim.Mode == GameMode.Town && Sim.StartSpar(kind)) Hud.ShowBanner("切磋 · " + FightName(kind), 1);
        }

        // 开发/截图用
        public void DebugEnterSite(string site)
        {
            Dev.Open = false; Hud.BigMessage = ""; if (Journey == null) { Journey = new JourneyState(Npcs); Journey.NewGame(); }
            Hud.FadeTarget = 0; Sim.Sandbox = false; EnterSite(site);
        }
        public void DebugSpar(string kind) { Phase = Phase.Town; Sim.Mode = GameMode.Town; Sim.StartSpar(kind); }

        /// <summary>
        /// AutoShot "flow ...": 走一遍旅程/章节流程(相当于点按钮)。new / cont / talk / npc 名字(瞬移到 NPC 身旁再交谈) / skip(跳过对白) / fight / nofight(选择框) /
        /// site 地点 / days N(闭关) / ch2 / evil N / evnext / evback / twnext / twback / e4back / hunt retry|giveup / info。每次都返回当前状态。
        /// </summary>
        public string DebugFlow(string[] a)
        {
            string c = a.Length > 1 ? a[1] : "info";
            if (c == "new") { _titleMenu = "qingyun"; RestoreQingyunHero(); NewJourney(); }
            else if (c == "cont") { RestoreQingyunHero(); ContinueJourney(); }
            else if (c == "talk") OnInteract();
            else if (c == "npc") { var n = _npcs.Find(x => x.Def != null && x.Def.Name == a[2]); if (n == null) return "no npc " + a[2] + " | "; var P = Sim.Player; P.Pos = n.A.Pos + new Vec3(1.2f, 0, 0); OnInteract(); }
            else if (c == "skip") Hud.SkipDialogue();
            else if (c == "fight") { if (_choice != null) { var f = _choiceFight; _choice = null; Ctl.SetCursor(true); f(); } }
            else if (c == "nofight") { if (_choice != null) { var k = _choiceSkip; _choice = null; k(); } }
            else if (c == "site") EnterSite(a[2]);
            else if (c == "days") AdvanceCultivationDays(int.Parse(a[2]));
            else if (c == "ch2") StartCh2();
            else if (c == "evil") StartEvilChapter(int.Parse(a[2]));
            else if (c == "arena") { RestoreQingyunHero(); StartArena(a[2]); }      // 同标题「演武场」按钮
            else if (c == "ch1e") { RestoreQingyunHero(); StartChapter1Entry(); }      // 同标题「第一章」按钮
            else if (c == "ch2e") { RestoreQingyunHero(); StartChapter2Entry(); }      // 同标题「第二章」按钮
            else if (c == "ch3e") { RestoreQingyunHero(); StartChapter3Entry(); }      // 同标题「第三章」按钮
            else if (c == "ch4e") { RestoreQingyunHero(); StartChapter4Entry(); }      // 同标题「第四章」按钮
            else if (c == "ch5e") { RestoreQingyunHero(); StartChapter5Entry(); }      // 同标题「第五章」按钮(GameApp.Rescue.cs)
            else if (c == "ch6e") { RestoreQingyunHero(); StartChapter6Entry(); }      // 同标题「第六章」按钮(GameApp.Guanxing.cs)
            else if (c == "esc") Ctl.OnEscape?.Invoke();
            else if (c == "restoreprefs")
            {   // 测试后还原存档: 旅程存档写回 a[2] 文件里的 JSON(缺省则删掉), 试剑塔进度删掉。编辑器缓存 PlayerPrefs, 直接改注册表会被覆盖, 须走 API
                string jf = a.Length > 2 ? a[2] : null;
                if (jf != null && System.IO.File.Exists(jf)) PlayerPrefs.SetString(JourneyState.SaveKey, System.IO.File.ReadAllText(jf)); else PlayerPrefs.DeleteKey(JourneyState.SaveKey);
                PlayerPrefs.DeleteKey(TowerProgress.SaveKey); _towerProg = null; PlayerPrefs.Save();
            }
            else if (c == "won") { Sim.Mode = GameMode.Wait; Sim.OnFightWon?.Invoke(); }      // 直接按胜利结算(如古修洞府须破禁制+夺宝+出洞)
            else if (c == "evnext") { int nx = Sim.FightKind == "evil_ambush" ? 2 : Sim.FightKind == "evil_temple" ? 3 : 4; _evilResult = ""; StartEvilChapter(nx); }
            else if (c == "evback") EvilBack();
            else if (c == "twnext") TowerNext();
            else if (c == "twback") TowerBack();
            else if (c == "e4back") Evil4Back();
            else if (c == "e4retry") Evil4Retry();
            else if (c == "hunt") { if (a[2] == "retry") HuntRetry(); else HuntGiveUp(); }
            else if (c == "rescue") { if (a[2] == "retry") RescueRetry(); else RescueGiveUp(); }
            else if (c == "guanxing") { if (a[2] == "retry") GuanxingRetry(); else GuanxingGiveUp(); }
            string fl = ""; if (Journey != null) foreach (var k in new[] { "exam_done", "lin_called", "ch2_done", "jindan_breakthrough", "town_story_started", "town_story_done", "hunt_started", "hunt_done", "rescue_started", "rescue_done", "guanxing_started", "guanxing_done" }) if (Journey.Flag(k)) fl += k + ",";
            return "flow " + c + ": P=" + (Local != null ? Local.Name + "/" + Local.Sect + "/r" + Local.Realm + "/swords" + Local.Loadout.Swords : "-") + " phase=" + Phase + " mode=" + Sim.Mode + " fight=" + Sim.FightKind + " dlg=" + Hud.InDialogue + " choice=" + (_choice != null ? _choiceKind : "-") + " menu=" + _titleMenu + " env=" + Sim.Env.Kind
                + " stage=" + (Journey != null ? Journey.Stage + " site=" + Journey.Site + " day=" + Journey.Day + " realm=" + Sim.Player.Realm + " flags=" + fl : "-") + " ev=" + _evilResult + " tw=" + _towerResult + " e4=" + _e4Result + " hf=" + _huntFail + " npcs=" + string.Join(",", _npcs.ConvertAll(x => x.Def != null ? x.Def.Name : "?").ToArray()) + " | ";
        }

        void SaveJourney() { try { var P = Sim.Player; var gfKeep = P.Gongfa; P.Gongfa = BagAllGongfa(P); string j; try { j = Journey != null ? Journey.Save(P) : null; } finally { P.Gongfa = gfKeep; } /* 背包卸下的心法照样存档 */ if (j != null) { PlayerPrefs.SetString(JourneyState.SaveKey, j); PlayerPrefs.Save(); } } catch (Exception e) { Debug.LogWarning("[Qingyun] save: " + e.Message); } }

        public void ContinueJourney()
        {
            var P = Sim.Player; Journey = new JourneyState(Npcs);
            if (!Journey.Continue(PlayerPrefs.GetString(JourneyState.SaveKey, ""), P)) { NewJourney(); return; }
            P.Loadout = new Loadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true, Pofog = 2, Palm = true };      // 主角自会破雾/破雾掌(存档不存法宝位)
            Sim.Sandbox = false; Sim.EnsurePools(P); Sim.ResetActor(P); Sim.ApplyRealm(P); Runner = MakeRunner();
            if (!Journey.Flag("exam_started")) { Journey.Stage = "await_deacon"; EnterSite("plaza"); }
            else if (!Journey.Flag("exam_done")) { Phase = Phase.Story; Runner.StartChapter1(S1); }
            else if (Journey.Flag("town_story_started") && !Journey.Flag("town_story_done")) { Phase = Phase.Story; Runner.StartChapter3(S3); }
            else if (Journey.Flag("hunt_started") && !Journey.Flag("hunt_done")) StartChapter4();      // 第四章 围猎撼山兕(GameApp.Hunt.cs)
            else if (Journey.Flag("rescue_started") && !Journey.Flag("rescue_done")) StartChapter5();      // 第五章 驰援(GameApp.Rescue.cs)
            else if (Journey.Flag("guanxing_started") && !Journey.Flag("guanxing_done")) StartChapter6();      // 第六章 酣战(GameApp.Guanxing.cs)
            else GoMap();
        }

        void ToggleCultivation()
        {
            if (Journey == null || !Journey.Active || (Phase != Phase.Town && Phase != Phase.Map)) return;
            _cultivationOpen = !_cultivationOpen; Ctl.InputBlocked = _cultivationOpen; Ctl.SetCursor(_cultivationOpen ? false : Phase != Phase.Map);
        }

        void DrawCultivationMenu()
        {
            if (Journey == null || Sim == null || Sim.Player == null) return;
            float s = Mathf.Clamp(Screen.height / 900f, .72f, 1.2f), w = 700 * s, h = 650 * s;
            var r = new Rect((Screen.width - w) * .5f, (Screen.height - h) * .5f, w, h);
            Hud.Box(new Rect(0, 0, Screen.width, Screen.height), new Color(0, 0, 0, .45f)); Hud.Box(r, new Color(.045f, .055f, .075f, .98f)); Hud.Frame(r, new Color(.86f, .7f, .3f), 2);
            Hud.Text(new Rect(r.x + 22 * s, r.y + 12 * s, r.width - 100 * s, 36 * s), "修行 · 第 " + Journey.Day + " 日", Hud.Title, new Color(1f, .9f, .62f));
            if (Button(new Rect(r.xMax - 76 * s, r.y + 10 * s, 58 * s, 34 * s), "关闭")) { ToggleCultivation(); return; }
            string[] tabs = { "功法装备", "闭关修行" };
            for (int i = 0; i < tabs.Length; i++) if (Button(new Rect(r.x + (22 + i * 170) * s, r.y + 54 * s, 158 * s, 38 * s), tabs[i], _cultivationTab == i)) _cultivationTab = i;
            var P = Sim.Player; float top = r.y + 104 * s, rowH = 54 * s;
            if (_cultivationTab == 0)
            {
                Hud.Text(new Rect(r.x + 22 * s, top, r.width - 44 * s, 25 * s), "已装备 " + P.Gongfa.Count + "/" + Sim.T.SLOTS.Gongfa + "（仅装备功法生效）", Hud.Label, new Color(.8f, .88f, 1f)); top += 32 * s;
                string[] ids = { "qingyun", "duanti", "guanwei", "juyun", "jiuyou", "xuesha", "wudu" };
                foreach (var id in ids)
                {
                    int lv = Journey.LevelOf(id); if (lv <= 0 || !Sim.T.GONGFA.TryGetValue(id, out var def)) continue;
                    int idx = P.Gongfa.FindIndex(g => g.Id == id); bool equipped = idx >= 0;
                    var rr = new Rect(r.x + 18 * s, top, r.width - 36 * s, rowH - 4 * s); Hud.Box(rr, new Color(.11f, .13f, .16f, .92f)); Hud.Frame(rr, equipped ? new Color(.75f, .62f, .32f) : new Color(.3f, .35f, .4f));
                    Hud.Text(new Rect(rr.x + 10 * s, rr.y + 4 * s, rr.width - 145 * s, 21 * s), def.Name + "  ·  " + lv + "层  ·  " + def.Kind, Hud.Label, new Color(1f, .92f, .75f));
                    Hud.Text(new Rect(rr.x + 10 * s, rr.y + 26 * s, rr.width - 145 * s, 20 * s), def.Desc, Hud.Small, new Color(.72f, .79f, .82f));
                    if (Button(new Rect(rr.xMax - 122 * s, rr.y + 8 * s, 110 * s, 36 * s), equipped ? "卸下" : "装备", equipped || P.Gongfa.Count < Sim.T.SLOTS.Gongfa))
                    {
                        if (equipped) P.Gongfa.RemoveAt(idx); else P.Gongfa.Add(new GongfaLv(id, lv));
                        Sim.ApplyRealm(P); Sim.Assist = Sim.GongfaLv(P, "guanwei") > 0 && Sim.Assist; SaveJourney();
                    }
                    top += rowH;
                }
                Hud.Text(new Rect(r.x + 22 * s, r.yMax - 46 * s, r.width - 44 * s, 28 * s), "秘籍须先在「闭关修行」里领悟。", Hud.Small, new Color(.8f, .82f, .8f));
            }
            else
            {
                Hud.Text(new Rect(r.x + 22 * s, top, r.width - 44 * s, 24 * s), "领悟、精进都要耗日子；到期的宗门事件照常发生。", Hud.Small, new Color(.8f, .88f, 1f)); top += 32 * s;
                foreach (var id in new List<string>(Journey.Manuals))
                {
                    if (!Sim.T.GONGFA.TryGetValue(id, out var def)) continue;
                    var rr = new Rect(r.x + 18 * s, top, r.width - 36 * s, rowH - 4 * s); Hud.Box(rr, new Color(.11f, .13f, .16f, .92f)); Hud.Frame(rr, new Color(.42f, .58f, .48f));
                    Hud.Text(new Rect(rr.x + 10 * s, rr.y + 7 * s, rr.width - 148 * s, 36 * s), "秘籍：《" + def.Name + "》", Hud.Label, new Color(.88f, 1f, .84f));
                    if (Button(new Rect(rr.xMax - 132 * s, rr.y + 7 * s, 120 * s, 36 * s), "领悟 · 5日")) LearnManual(id);
                    top += rowH;
                }
                string[] ids = { "qingyun", "duanti", "guanwei", "juyun", "jiuyou", "xuesha", "wudu" };
                foreach (var id in ids)
                {
                    int lv = Journey.LevelOf(id); if (lv <= 0 || !Sim.T.GONGFA.TryGetValue(id, out var def)) continue;
                    var rr = new Rect(r.x + 18 * s, top, r.width - 36 * s, rowH - 4 * s); Hud.Box(rr, new Color(.11f, .13f, .16f, .92f)); Hud.Frame(rr, new Color(.35f, .4f, .48f));
                    Hud.Text(new Rect(rr.x + 10 * s, rr.y + 7 * s, rr.width - 148 * s, 36 * s), def.Name + "  ·  当前 " + lv + " 层", Hud.Label, new Color(.9f, .92f, 1f));
                    if (Button(new Rect(rr.xMax - 132 * s, rr.y + 7 * s, 120 * s, 36 * s), lv < 3 ? "精进 · " + (5 + lv * 5) + "日" : "已圆满", lv < 3)) RefineGongfa(id);
                    top += rowH;
                }
                if (Journey.Manuals.Count == 0 && Journey.GongfaLevels.Count <= 1) Hud.Text(new Rect(r.x + 22 * s, top + 2 * s, r.width - 44 * s, 25 * s), "暂无秘籍可领悟。", Hud.Small, new Color(.75f, .78f, .8f));
                float by = r.yMax - 52 * s;
                Hud.Text(new Rect(r.x + 22 * s, by - 24 * s, r.width - 44 * s, 20 * s), "待触发事件：" + PendingEventsText(), Hud.Small, new Color(1f, .82f, .55f));
                if (Button(new Rect(r.x + 22 * s, by, 180 * s, 38 * s), "静修十日")) AdvanceCultivationDays(10);
                if (Button(new Rect(r.x + 214 * s, by, 180 * s, 38 * s), "闭关一月")) AdvanceCultivationDays(30);
            }
        }

        string PendingEventsText()
        {
            if (Journey.TimedEvents.Count == 0) return "无";
            var parts = new List<string>(); foreach (var e in Journey.TimedEvents) parts.Add((e.Key == "lin_invitation" ? "林霜传讯" : e.Key == "jindan_breakthrough" ? "结丹机缘" : e.Key) + "：第" + e.Value + "日");
            return string.Join("、", parts.ToArray());
        }

        void LearnManual(string id)
        {
            if (!Journey.HasManual(id) || Journey.HasLearned(id)) return;
            Journey.Manuals.Remove(id); Journey.GongfaLevels[id] = 1; AdvanceCultivationDays(5); SaveJourney();
            Hud.ShowBanner("领悟《" + Sim.T.GONGFA[id].Name + "》", 1);
        }

        void RefineGongfa(string id)
        {
            int lv = Journey.LevelOf(id); if (lv <= 0 || lv >= 3) return;
            Journey.GongfaLevels[id] = lv + 1;
            int idx = Sim.Player.Gongfa.FindIndex(g => g.Id == id); if (idx >= 0) Sim.Player.Gongfa[idx] = new GongfaLv(id, lv + 1);
            Sim.ApplyRealm(Sim.Player); AdvanceCultivationDays(5 + lv * 5); SaveJourney();
            Hud.ShowBanner(Sim.T.GONGFA[id].Name + " 精进至第" + (lv + 1) + "层", 1);
        }

        void AdvanceCultivationDays(int days)
        {
            Journey.AdvanceDays(days);
            if (Journey.Flag("jindan_breakthrough_ready") && !Journey.Flag("jindan_breakthrough"))
            {
                var p = Sim.Player; p.Realm = 2; p.Stage = 0; Sim.ApplyRealm(p); p.Hp = p.MaxHp; p.Ling = p.MaxLing; p.Qi = p.MaxQi; Journey.SetFlagTrue("jindan_breakthrough");
                Hud.ShowBanner("闭关期满，结成金丹", 2);
            }
            SaveJourney();
        }

        void GoMap()
        {
            FadeThen(() =>
            {
                Phase = Phase.Map; Sim.RemoveEnemies(); Sim.Mode = GameMode.Map; Journey.Stage = "map"; Hud.TopText = "";
                if (_sceneKind != "plaza") Sim.LoadScene("plaza");
                _cineCenter = new Vector3(0, 0, 5); foreach (var n in _npcs) if (n.View != null) n.View.Destroy(); _npcs.Clear();
                _mapPos = MapSites.ContainsKey(Journey.Site) ? MapSites[Journey.Site] : new Vector2(.5f, .85f); Ctl.SetCursor(false);
            });
        }

        void DrawMap()
        {
            float W = Screen.width, H = Screen.height; float mh = H * .86f, mw = Mathf.Min(W * .9f, mh * 1.35f); var m = new Rect((W - mw) / 2, (H - mh) / 2, mw, mh);
            Hud.Box(new Rect(0, 0, W, H), new Color(0, 0, 0, .55f)); Hud.Box(m, new Color(.9f, .86f, .72f)); Hud.Frame(m, new Color(.15f, .12f, .1f), 4);
            Hud.Text(new Rect(m.x, m.y + 8, m.width, 40), "青云宗 · 山门图", Hud.Title, new Color(.15f, .1f, .08f), TextAnchor.MiddleCenter);
            // 路径
            Func<Vector2, Vector2> sp = v => new Vector2(m.x + v.x * m.width, m.y + 50 + v.y * (m.height - 80));
            string[] order = JourneyState.Order; Vector2 prev = sp(MapSites["plaza"]);
            for (int i = 1; i < order.Length; i++) { var a = sp(MapSites[order[0]]); var b = sp(MapSites[order[i]]); DrawLine(a, b, new Color(.45f, .35f, .25f, .6f), 3); }
            DrawLine(sp(MapSites["hall"]), sp(MapSites["quiet"]), new Color(.45f, .35f, .25f, .5f), 2); DrawLine(sp(MapSites["herb"]), sp(MapSites["dock"]), new Color(.45f, .35f, .25f, .5f), 2); DrawLine(sp(MapSites["duel"]), sp(MapSites["herb"]), new Color(.45f, .35f, .25f, .5f), 2);
            _mapNear = ""; float bd = .075f;
            foreach (var k in order)
            {
                var p = sp(MapSites[k]); bool vis; Journey.Visited.TryGetValue(k, out vis);
                float d = Vector2.Distance(_mapPos, MapSites[k]); if (d < bd) { bd = d; _mapNear = k; }
                var r = new Rect(p.x - 14, p.y - 14, 28, 28); Hud.Box(r, vis ? new Color(.35f, .55f, .4f) : new Color(.7f, .3f, .22f)); Hud.Frame(r, new Color(.15f, .1f, .08f), 2);
                Hud.Text(new Rect(p.x - 70, p.y + 16, 140, 24), JourneyState.SiteNames[k], Hud.Label, new Color(.15f, .1f, .08f), TextAnchor.MiddleCenter);
            }
            var tp = sp(_mapPos); Hud.Box(new Rect(tp.x - 7, tp.y - 7, 14, 14), new Color(.1f, .3f, .7f)); Hud.Frame(new Rect(tp.x - 9, tp.y - 9, 18, 18), Color.white, 2);
            string q = Journey.QuestLine(); Hud.Text(new Rect(m.x + 14, m.yMax - 34, m.width - 28, 28), (q.Length > 0 ? "◆ " + q + "    " : "") + "WASD 移动  E / 回车 进入" + (_mapNear.Length > 0 ? "：" + JourneyState.SiteNames[_mapNear] : ""), Hud.Label, new Color(.2f, .12f, .08f));
            if (Button(new Rect(m.xMax - 150, m.y + 8, 140, 34), "回标题")) { ToTitle(); }
            // 输入
            if (Hud.FadedOut || Hud.InDialogue || _cultivationOpen) return;
            var kb = Keyboard.current; if (kb == null) return; float dt = Time.unscaledDeltaTime;
            Vector2 mv = Vector2.zero; if (kb[Key.A].isPressed || kb[Key.LeftArrow].isPressed) mv.x -= 1; if (kb[Key.D].isPressed || kb[Key.RightArrow].isPressed) mv.x += 1; if (kb[Key.W].isPressed || kb[Key.UpArrow].isPressed) mv.y -= 1; if (kb[Key.S].isPressed || kb[Key.DownArrow].isPressed) mv.y += 1;
            _mapPos += mv.normalized * dt * .25f; _mapPos.x = Mathf.Clamp(_mapPos.x, .04f, .96f); _mapPos.y = Mathf.Clamp(_mapPos.y, .06f, .94f);
            if ((kb[Key.E].wasPressedThisFrame || kb[Key.Enter].wasPressedThisFrame) && _mapNear.Length > 0) EnterSite(_mapNear);
        }

        static void DrawLine(Vector2 a, Vector2 b, Color c, float w)
        {
            var old = GUI.matrix; var d = b - a; float ang = Mathf.Atan2(d.y, d.x) * Mathf.Rad2Deg; GUIUtility.RotateAroundPivot(ang, a);
            Hud.Box(new Rect(a.x, a.y - w / 2, d.magnitude, w), c); GUI.matrix = old;
        }

        // ------------------------------------------------------------ 地点
        public void EnterSite(string site)
        {
            if (Journey == null) return;
            FadeThen(() =>
            {
                Journey.Site = site; Journey.Visited[site] = true; if (Journey.Stage != "await_deacon") Journey.Stage = "town"; Phase = Phase.Town; var P = Sim.Player;
                bool deaconPending = site == "plaza" && (Journey.Stage == "await_deacon" || (Journey.Flag("ch2_done") && P.Realm >= 2 && !Journey.Flag("town_story_started") && !Journey.Flag("town_story_done")));
                Sim.RemoveEnemies(); Sim.LoadScene(site); Sim.Mode = GameMode.Town; Sim.ResetActor(P); P.Fly = false; P.OnGround = true;
                P.Pos = deaconPending ? new Vec3(0, 0, 3.2f) : new Vec3(_town.SpawnX, 0, _town.SpawnZ); P.Yaw = deaconPending ? Mathf.PI : Mathf.PI; P.Input.CamYaw = deaconPending ? Mathf.PI : 0; Ctl.Yaw = deaconPending ? Mathf.PI : 0; Ctl.Pitch = -.14f; Rig.Snap = true;
                _deaconWelcomePositioned = deaconPending;
                _exitMarker = TownBuilder.ExitMarker(_sceneRoot.transform, _town);
                LocationDef L; Npcs.Locations.TryGetValue(site, out L);
                if (L != null)
                {
                    // BuildScene 已按地点生成 NPC，避免重复实例。
                    if (L.EnterBark != null) Ev.Bark(L.EnterBark.Who, L.EnterBark.Text);
                }
                SaveJourney(); Ctl.SetCursor(true);
            });
        }

        void SpawnExamDeaconFallback()
        {
            var d = new NpcDef { Id = "exam_deacon", Name = "试剑执事", Spot = 6 };
            d.Talk.Add(new TalkEntry { Id = "enroll", Lines = new List<DialogueLine> { new DialogueLine("试剑执事", "陆沉……册上有你。两关：先打木傀儡，再跟赵凌过几手。"), new DialogueLine("试剑执事", "两关都过了，内门才报得上你的名字。这就开始？"), new DialogueLine("陆沉", "开始吧。") } });
            d.After.Add(new DialogueLine("试剑执事", "已经开始了，别在这儿站着。"));
            d.Bark = new DialogueLine("试剑执事", "试剑报名的，到这边来。");
            SpawnNpc(d);
        }

        void SpawnNpc(NpcDef nd)
        {
            int si = Mathf.Clamp(nd.Spot, 0, _town.Spots.Count - 1); var sp = _town.Spots[si]; var pos = new Vec3(sp.x, 0, sp.y);
            var a = new Actor { Id = 900 + _npcs.Count, Name = nd.Name, Kind = "npc", Team = Team.Player, Pos = pos, Hp = 1, MaxHp = 1 };
            a.Def = new DefSet { Shield = new DefObj(), Jade = new DefObj(), Qi = new DefObj() }; a.Loadout = new Loadout { Guard = false, Jade = false, Qi = false, Swords = 0, Blink = false, Wave = false };
            a.Yaw = Mathf.Atan2(_town.SpawnX - pos.X, _town.SpawnZ - pos.Z);
            var lk = new Look
            {
                Robe = nd.LookInt("robe", 0x6a7a9a), Trim = nd.LookInt("trim", 0xddddcc), Hair = nd.LookInt("hair", 0x202020),
                Headband = nd.LookInt("headband"), Outer = nd.LookInt("outer"), Belt = nd.LookInt("belt"),
                Female = nd.LookBool("female"), LongHair = nd.LookBool("longHair"), Beard = nd.LookBool("beard"),
                Heavy = nd.LookBool("heavy"), Elder = nd.LookBool("elder"), Hunch = nd.LookBool("hunch"),
                Scale = nd.LookFloat("scale", 1f), HairStyle = nd.LookStr("hairStyle")
            };
            var v = new ActorView(a, _sceneRoot.transform, lk) { ShowHp = false };
            _npcs.Add(new TownNpc { Def = nd, A = a, View = v, Pos = pos });
        }

        void UpdateNpc(TownNpc n, float dt, Actor P)
        {
            if (n.View == null) return;
            if (P != null && Phase == Phase.Town) { float dx = P.Pos.X - n.A.Pos.X, dz = P.Pos.Z - n.A.Pos.Z; if (dx * dx + dz * dz < 36) n.A.Yaw = MathUtil.AngLerp(n.A.Yaw, Mathf.Atan2(dx, dz), 1 - Mathf.Exp(-dt * 4)); }
            n.View.Update(Sim, dt, Cam, P, false);
        }

        TownNpc NearestNpc(Actor P, float range)
        {
            TownNpc best = null; float bd = range * range;
            foreach (var n in _npcs) { float dx = P.Pos.X - n.A.Pos.X, dz = P.Pos.Z - n.A.Pos.Z, d = dx * dx + dz * dz; if (d < bd) { bd = d; best = n; } }
            return best;
        }

        void TownUpdate(float dt)
        {
            var P = Sim.Player; if (P == null || _town == null) return;
            _prompt = ""; Hud.TopText = Journey != null ? Journey.QuestLine() : "";
            if (Sim.Mode != GameMode.Town || Hud.InDialogue) return;
            bool deaconPending = Journey.Site == "plaza" && (Journey.Stage == "await_deacon" || (Journey.Flag("ch2_done") && P.Realm >= 2 && !Journey.Flag("town_story_started") && !Journey.Flag("town_story_done")));
            if (deaconPending && !_deaconWelcomePositioned)
            {
                P.Pos = new Vec3(0, 0, 3.2f); P.Yaw = Mathf.PI; P.Input.CamYaw = Mathf.PI; Ctl.Yaw = Mathf.PI; Rig.Snap = true; _deaconWelcomePositioned = true;
            }
            var n = NearestNpc(P, 3.4f); if (n != null) _prompt = KeyBinds.Label("interact") + " 交谈：" + n.Def.Name;
            else if (deaconPending) _prompt = "试剑执事在广场中央";
            float ex = P.Pos.X - _town.ExitX, ez = P.Pos.Z - _town.ExitZ;
            if (Journey.Stage != "await_deacon" && ex * ex + ez * ez < _town.ExitR * _town.ExitR && Hud.FadeTarget < .5f) { Journey.Busy = true; GoMap(); }
        }

        void DrawTownHud()
        {
            if (_town == null) return; float W = Screen.width, H = Screen.height;
            Hud.Text(new Rect(20, 16, 300, 30), _town.Name, Hud.Title, new Color(1f, .9f, .55f));
            if (_prompt.Length > 0 && !Hud.InDialogue) Hud.Text(new Rect(0, H * .72f, W, 30), _prompt, Hud.Title, new Color(1f, .95f, .8f), TextAnchor.MiddleCenter);
            // 原底部常驻按键说明行已删(键位在背包里看/改); 只保留切磋中的状态提示
            if (Sim.Spar) Hud.Text(new Rect(20, H - 30, 1000, 24), "切磋中 · " + KeyBinds.Label("spar1") + " / " + KeyBinds.Label("spar2") + " 认输", Hud.Small, new Color(.85f, .88f, .9f));
        }

        void OnInteract()
        {
            if (Phase != Phase.Town || Hud.InDialogue || Sim.Mode != GameMode.Town || Journey == null) return;
            var P = Sim.Player; var n = NearestNpc(P, 3.4f); if (n == null) return;
            if (TryBeginHunt(n)) return;      // 第四章 围猎撼山兕(GameApp.Hunt.cs)
            if (TryBeginRescue(n)) return;    // 第五章 驰援(GameApp.Rescue.cs)
            if (TryBeginGuanxing(n)) return;  // 第六章 酣战(GameApp.Guanxing.cs)
            bool beginsExam = n.Def.Id == "exam_deacon" && Journey.Stage == "await_deacon";
            bool beginsTownStory = n.Def.Id == "exam_deacon" && Journey.Flag("ch2_done") && P.Realm >= 2 && !Journey.Flag("town_story_started");
            bool townLocked = n.Def.Id == "exam_deacon" && Journey.Flag("ch2_done") && P.Realm < 2 && !Journey.Flag("town_story_done");
            var pick = Journey.PickTalk(n.Def); Sim.Mode = GameMode.Dialogue; Ctl.SetCursor(false);
            var talkLines = townLocked ? new List<DialogueLine> { new DialogueLine("试剑执事", "山下那桩事凶险，你这修为去了是送命。结了丹再来找我。") } : beginsTownStory ? new List<DialogueLine> { new DialogueLine("试剑执事", "结丹了？正好。山下城镇有邪修摆血祭，已经死了人。你这就下山。") } : pick.Lines;
            Hud.StartDialogue(talkLines, () =>
            {
                if (beginsExam)
                {
                    Journey.SetFlagTrue("exam_started"); Journey.Stage = "exam"; SaveJourney(); Hud.TopText = "";
                    FadeThen(() => { Phase = Phase.Story; Runner.StartChapter1(S1); });
                }
                else if (beginsTownStory) { Journey.SetFlagTrue("town_story_started"); SaveJourney(); FadeThen(() => { Phase = Phase.Story; Hud.TopText = ""; Runner.StartChapter3(S3); }); }      // TopText: 城镇里每帧写任务行, 进剧情后清掉(否则第三章战斗全程挂着"结丹后回山门…")
                else if (pick.Trigger) StartCh2(); else { Sim.Mode = GameMode.Town; SaveJourney(); }
            });
        }

        void StartCh2()
        {
            Journey.OnLinCalled(); Phase = Phase.Story; Hud.TopText = "";
            FadeThen(() =>
            {
                foreach (var n in _npcs) if (n.View != null) n.View.Destroy(); _npcs.Clear();
                Runner = MakeRunner(); Runner.StartChapter2(S2);
            });
        }
    }
}
