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
        TownInfo _town; readonly List<TownNpc> _npcs = new List<TownNpc>(); GameObject _exitMarker;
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
            bool hasSave = !string.IsNullOrEmpty(PlayerPrefs.GetString(JourneyState.SaveKey, ""));
            if (Button(new Rect(x, y, bw, bh), "从头来过")) { NewJourney(); } y += bh + g;
            if (Button(new Rect(x, y, bw, bh), "继续旅程", hasSave)) { ContinueJourney(); } y += bh + g;
            if (Button(new Rect(x, y, bw, bh), "演武场 · 木傀儡")) StartArena("puppet"); y += bh + g;
            if (Button(new Rect(x, y, bw, bh), "演武场 · 赵凌")) StartArena("zhaoling"); y += bh + g;
            if (Button(new Rect(x, y, bw, bh), "演武场 · 云海群战")) StartArena("cloudgroup"); y += bh + g;
            if (Button(new Rect(x, y, bw, bh), "联机（直连 / 3v3 房间）")) OpenNet(); y += bh + g;
            if (Button(new Rect(x, y, bw, bh), "退出")) { Application.Quit(); }
            Hud.Text(new Rect(20, H - 54 * s, W * .36f, 50), "WASD 移动  空格 跳/腾空  左键 飞剑(按住御剑)  右键 近身斩/随身剑\nQ 玉盾  Z 黑煞  E 乾坤梭  R 剑气  X 聚云  G 神识  V 视角  B 功法  F2 开发面板", Hud.Small, new Color(.75f, .78f, .8f));
        }

        // ------------------------------------------------------------ 旅程
        public void NewJourney()
        {
            Dev.Open = false; Hud.BigMessage = ""; Phase = Phase.Story; Journey = new JourneyState(Npcs); Journey.NewGame();
            Sim.Sandbox = false; Runner = MakeRunner(); Runner.StartChapter1(S1);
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
                var lines = Journey.OnCh2End(); Sim.Mode = GameMode.Dialogue;
                Hud.StartDialogue(lines, () => { SaveJourney(); GoMap(); });
            };
            return r;
        }

        // ------------------------------------------------------------ 自愿开战 / 切磋
        string _choiceKind; Action _choiceFight, _choiceSkip; object _choice;
        static string FightName(string k) { return k == "puppet" ? "试炼木傀儡" : k == "zhaoling" ? "赵凌" : "云海群战"; }
        void AskFight(string kind, Action fight, Action skip)
        {
            _choiceKind = kind; _choiceFight = fight; _choiceSkip = skip; _choice = this; Ctl.SetCursor(false);
        }
        void DrawChoice()
        {
            if (_choice == null) return; float W = Screen.width, H = Screen.height, s = Mathf.Clamp(H / 900f, .7f, 1.5f);
            Hud.Box(new Rect(0, 0, W, H), new Color(0, 0, 0, .5f));
            var r = new Rect(W * .5f - 250 * s, H * .5f - 120 * s, 500 * s, 240 * s); Hud.Box(r, new Color(.05f, .05f, .08f, .95f)); Hud.Frame(r, new Color(.86f, .7f, .3f), 2);
            Hud.Text(new Rect(r.x, r.y + 18 * s, r.width, 36 * s), _choiceKind == "cloudgroup" ? "云海之战将启" : "对手在前", Hud.Title, new Color(1f, .9f, .55f), TextAnchor.MiddleCenter);
            Hud.Text(new Rect(r.x, r.y + 62 * s, r.width, 30 * s), "对手：" + FightName(_choiceKind), Hud.Label, new Color(.9f, .93f, 1f), TextAnchor.MiddleCenter);
            if (Button(new Rect(r.x + 30 * s, r.y + 120 * s, 200 * s, 56 * s), "迎战")) { var f = _choiceFight; _choice = null; Ctl.SetCursor(true); f(); }
            if (Button(new Rect(r.xMax - 230 * s, r.y + 120 * s, 200 * s, 56 * s), "跳过战斗")) { var k = _choiceSkip; _choice = null; Ctl.SetCursor(false); k(); }
            Hud.Text(new Rect(r.x, r.yMax - 34 * s, r.width, 24 * s), "跳过后视为通过，剧情继续", Hud.Small, new Color(.75f, .78f, .8f), TextAnchor.MiddleCenter);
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

        void SaveJourney() { try { var P = Sim.Player; string j = Journey != null ? Journey.Save(P) : null; if (j != null) { PlayerPrefs.SetString(JourneyState.SaveKey, j); PlayerPrefs.Save(); } } catch (Exception e) { Debug.LogWarning("[Qingyun] save: " + e.Message); } }

        public void ContinueJourney()
        {
            var P = Sim.Player; Journey = new JourneyState(Npcs);
            if (!Journey.Continue(PlayerPrefs.GetString(JourneyState.SaveKey, ""), P)) { NewJourney(); return; }
            Sim.Sandbox = false; Sim.ResetActor(P); Sim.ApplyRealm(P); Runner = MakeRunner(); GoMap();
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
            if (Hud.FadedOut || Hud.InDialogue) return;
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
                Journey.Site = site; Journey.Visited[site] = true; Journey.Stage = "town"; Phase = Phase.Town; var P = Sim.Player;
                Sim.RemoveEnemies(); Sim.LoadScene(site); Sim.Mode = GameMode.Town; Sim.ResetActor(P); P.Fly = false; P.OnGround = true;
                P.Pos = new Vec3(_town.SpawnX, 0, _town.SpawnZ); P.Yaw = Mathf.PI; P.Input.CamYaw = 0; Ctl.Yaw = 0; Ctl.Pitch = -.14f; Rig.Snap = true;
                _exitMarker = TownBuilder.ExitMarker(_sceneRoot.transform, _town);
                LocationDef L; Npcs.Locations.TryGetValue(site, out L);
                if (L != null)
                {
                    foreach (var nd in L.Npcs) SpawnNpc(nd);
                    if (L.EnterBark != null) Ev.Bark(L.EnterBark.Who, L.EnterBark.Text);
                }
                SaveJourney(); Ctl.SetCursor(true);
            });
        }

        void SpawnNpc(NpcDef nd)
        {
            int si = Mathf.Clamp(nd.Spot, 0, _town.Spots.Count - 1); var sp = _town.Spots[si]; var pos = new Vec3(sp.x, 0, sp.y);
            var a = new Actor { Id = 900 + _npcs.Count, Name = nd.Name, Kind = "npc", Team = Team.Player, Pos = pos, Hp = 1, MaxHp = 1 };
            a.Def = new DefSet { Shield = new DefObj(), Jade = new DefObj(), Qi = new DefObj() }; a.Loadout = new Loadout { Guard = false, Jade = false, Qi = false, Swords = 0, Blink = false, Wave = false };
            a.Yaw = Mathf.Atan2(_town.SpawnX - pos.X, _town.SpawnZ - pos.Z);
            var lk = new Look { Robe = nd.LookInt("robe", 0x6a7a9a), Trim = nd.LookInt("trim", 0xddddcc), Hair = nd.LookInt("hair", 0x202020) };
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
            var n = NearestNpc(P, 3.4f); if (n != null) _prompt = "按 E 交谈：" + n.Def.Name;
            float ex = P.Pos.X - _town.ExitX, ez = P.Pos.Z - _town.ExitZ;
            if (ex * ex + ez * ez < _town.ExitR * _town.ExitR && Hud.FadeTarget < .5f) { Journey.Busy = true; GoMap(); }
        }

        void DrawTownHud()
        {
            if (_town == null) return; float W = Screen.width, H = Screen.height;
            Hud.Text(new Rect(20, 16, 300, 30), _town.Name, Hud.Title, new Color(1f, .9f, .55f));
            if (_prompt.Length > 0 && !Hud.InDialogue) Hud.Text(new Rect(0, H * .72f, W, 30), _prompt, Hud.Title, new Color(1f, .95f, .8f), TextAnchor.MiddleCenter);
            Hud.Text(new Rect(20, H - 30, 900, 24), Sim.Spar ? "切磋中：H / Y 认输收场    神通同战斗键位" : "WASD 移动  空格 跳 / 再按腾云  Shift 疾行  E 交谈  H 切磋木傀儡  Y 切磋赵凌  走入光柱离开", Hud.Small, new Color(.85f, .88f, .9f));
        }

        void OnInteract()
        {
            if (Phase != Phase.Town || Hud.InDialogue || Sim.Mode != GameMode.Town || Journey == null) return;
            var P = Sim.Player; var n = NearestNpc(P, 3.4f); if (n == null) return;
            var pick = Journey.PickTalk(n.Def); Sim.Mode = GameMode.Dialogue; Ctl.SetCursor(false);
            Hud.StartDialogue(pick.Lines, () =>
            {
                if (pick.Trigger) StartCh2(); else { Sim.Mode = GameMode.Town; SaveJourney(); }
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
