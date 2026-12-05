using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 试剑塔(玩法见 Core/Sim/Sim.Tower.cs, 设定 Docs/SETTINGS_试剑塔.md): 标题子菜单(塔门: 选门派 + 十二层)、开层、
    /// 战斗 HUD(层名 / 目标 / 计时 / 护法血条 / 塔主三相血条)、通关与失败面板、进度存档(PlayerPrefs, TowerProgress.SaveKey)。
    /// </summary>
    public partial class GameApp
    {
        string _towerSect = "qingyun", _towerResult = "", _towerSub = "";
        TowerProgress _towerProg;
        TowerProgress TowerProg { get { if (_towerProg == null) _towerProg = TowerProgress.Load(PlayerPrefs.GetString(TowerProgress.SaveKey, "")); return _towerProg; } }
        static readonly string[] TowerRealmLabel = { "", "筑基", "结丹", "元婴" };

        /// <summary>塔门左下角键位提示, 按所选门派(Sects.LoadoutOf + Control.cs 键位 + Sim.XSkillName)。</summary>
        static string TowerKeys(string sect)
        {
            switch (sect)
            {
                case "xindeng": return "WASD 移动  空格 跳  F 腾云/落云  Shift 遁  左键 金刚杵  右键 法力团\nQ 玉盾  X 禅定  1 拈花指  2 五行掌诀  6 镇心印  7 狮子吼  8 金刚定  G 神识  V 视角";
                case "wudu": return "WASD 移动  空格 跳  F 腾云/落云  Shift 遁  左键 控水珠  右键 法力团  Z 黑煞\nE 人剑合一  X 聚云  1 五行妙诀  2 五行掌诀  4 汲血  5 羽灯  G 神识  V 视角";
                case "fengyu": return "WASD 移动  空格 跳  F 腾云/落云  Shift 遁  左键 控水珠  右键 法力团  Z 黑煞\nE 飘摇  R 幽冥刺(按住蓄力)  X 蛰伏  1 五行妙诀  2 五行掌诀  4 汲血  5 羽灯  G 神识  V 视角";
                default: return "WASD 移动  空格 跳  F 腾云/落云  Shift 遁  左键 飞剑(按住御剑)  右键 近身斩/随身剑\nQ 玉盾  E 人剑合一  R 剑气  X 调息  1 五行妙诀  2 五行掌诀  G 神识  V 视角";
            }
        }

        // ------------------------------------------------------------ 塔门(标题子菜单)
        /// <summary>DrawTitle 里 _titleMenu == "tower" 时调用: 左栏选门派 / 返回, 右侧十二层。</summary>
        void DrawTowerMenu(float x, float y, float bw, float bh, float g, float s)
        {
            float W = Screen.width, H = Screen.height; var P = TowerProg;
            Hud.Text(new Rect(x, y - 40 * s, bw, 32 * s), "— 试剑塔 —", Hud.Title, new Color(1f, .88f, .6f), TextAnchor.MiddleCenter);
            var ws = Hud.Sized(Hud.Small, Mathf.RoundToInt(14 * s), true);
            Hud.Text(new Rect(x, y, bw, 24 * s), "入塔门派", ws, new Color(.85f, .85f, .8f));
            y += 28 * s;
            float hw = (bw - g) * .5f;
            for (int i = 0; i < Sects.Ids.Length; i++)
            {
                string id = Sects.Ids[i]; bool on = _towerSect == id; int best = P.SectBest(id);
                var r = new Rect(x + (i % 2) * (hw + g), y + (i / 2) * (bh + g), hw, bh);
                if (Button(r, (on ? "【" + Sects.Names[i] + "】" : Sects.Names[i]) + (best > 0 ? "  " + best + "层" : ""))) _towerSect = id;
                if (on) Hud.Frame(r, new Color(1f, .85f, .4f), 2);
            }
            y += 2 * (bh + g) + g;
            Hud.Text(new Rect(x, y, bw, 90 * s), "以" + Sects.Name(_towerSect) + "弟子「" + Sim.TowerHeroName(_towerSect) + "」入塔。\n塔中都是幻身，死了重来便是。十二层任选一层挑战。\n最高：第 " + P.Highest + " 层", ws, new Color(.85f, .82f, .76f));
            y += 96 * s;
            if (Button(new Rect(x, y, bw, bh), "返回")) _titleMenu = "";

            // —— 右侧: 十二层 ——
            float gx = W * .36f + 40 * s, gw = W - gx - 40 * s, gy = H * .1f, cols = 3, rows = 4, cg = 14 * s;
            float cw = (gw - cg * (cols - 1)) / cols, ch = Mathf.Min(150 * s, (H * .84f - cg * (rows - 1)) / rows);
            Hud.Box(new Rect(gx - 16 * s, gy - 52 * s, gw + 32 * s, ch * rows + cg * (rows - 1) + 70 * s), new Color(.03f, .03f, .05f, .7f));
            Hud.Text(new Rect(gx, gy - 46 * s, gw, 36 * s), "试剑塔 · 十二层", Hud.Title, new Color(1f, .9f, .6f), TextAnchor.MiddleLeft);
            var cs = Hud.Sized(Hud.Small, Mathf.RoundToInt(13 * s), true);
            for (int n = 1; n <= Sim.TowerFloorCount; n++)
            {
                var F = Sim.TowerFloors[n]; int i = n - 1;
                var r = new Rect(gx + (i % 3) * (cw + cg), gy + (i / 3) * (ch + cg), cw, ch);
                bool open = P.Unlocked(n), clear = P.ClearedFloor(n); float best = P.BestOf(n);      // 全层默认开放; clear 只标已通关
                if (Button(r, "", open)) StartTowerFloor(n);
                Hud.Frame(r, clear ? new Color(.86f, .7f, .3f, .9f) : open ? new Color(.6f, .7f, .85f, .7f) : new Color(.3f, .3f, .3f, .6f), clear ? 2 : 1);
                Hud.Text(new Rect(r.x + 12 * s, r.y + 8 * s, r.width - 24 * s, 30 * s), "第" + Sim.TowerNum(n) + "层 · " + F.Name, Hud.Title, open ? new Color(1f, .9f, .62f) : new Color(.55f, .55f, .55f), TextAnchor.MiddleLeft);
                Hud.Text(new Rect(r.x + 12 * s, r.y + 8 * s, r.width - 24 * s, 30 * s), TowerRealmLabel[F.PRealm] + (best >= 0 ? "  " + best.ToString("0.0") + "秒" : ""), cs, clear ? new Color(.95f, .85f, .5f) : new Color(.7f, .72f, .75f), TextAnchor.MiddleRight);
                Hud.Text(new Rect(r.x + 12 * s, r.y + 42 * s, r.width - 24 * s, r.height - 50 * s), open ? F.Goal : "（通过第" + Sim.TowerNum(n - 1) + "层后开放）", cs, open ? new Color(.86f, .88f, .9f) : new Color(.5f, .5f, .5f));
            }
        }

        // ------------------------------------------------------------ 开层 / 结算
        public void StartTowerFloor(int n)
        {
            if (Phase == Phase.Net || n < 1 || n > Sim.TowerFloorCount) return;
            Dev.Open = false; Ctl.InputBlocked = false; Hud.BigMessage = ""; Hud.TopText = ""; _towerResult = ""; _towerSub = "";
            FadeThen(() => { BeginTowerFloor(n); Hud.ShowBanner(Sim.TowerFloors[n].Title, 1); });
        }

        void BeginTowerFloor(int n)
        {
            Phase = Phase.Story; Sim.Sandbox = false; _towerResult = ""; _towerSub = "";
            Sim.Story1 = S1; Sim.Story2 = S2; Sim.Story3 = S3;
            Sim.OnFightWon = OnTowerWon; Sim.OnTowerFailed = OnTowerFailed; Sim.OnEvilFailed = null;
            Sim.TowerSect = _towerSect;
            Sim.StartFight(Sim.TowerPrefix + n);
            foreach (var nn in _npcs) if (nn.View != null) nn.View.Destroy(); _npcs.Clear();      // 塔中无闲人: 场景里的常驻 NPC 撤掉
            Ctl.SetCursor(true); Rig.Snap = true;
        }

        void OnTowerWon()
        {
            var F = Sim.TowerCur; if (F == null) return;
            float t = Sim.TowerClearT > 0 ? Sim.TowerClearT : Sim.FightT;
            float old = TowerProg.BestOf(F.N); bool rec = TowerProg.Clear(F.N, t, _towerSect);
            PlayerPrefs.SetString(TowerProgress.SaveKey, TowerProg.Save()); PlayerPrefs.Save();
            _towerResult = "win";
            _towerSub = "用时 " + t.ToString("0.0") + " 秒" + (rec ? (old >= 0 ? "　·　新纪录（原 " + old.ToString("0.0") + " 秒）" : "　·　首次通关") : "　·　最快 " + old.ToString("0.0") + " 秒")
                + (F.N < Sim.TowerFloorCount ? "\n可接着挑战第" + Sim.TowerNum(F.N + 1) + "层。" : "\n十二层全过了。再往上，没有层了。");
            Ctl.SetCursor(false);
        }

        void OnTowerFailed(string text) { _towerResult = "fail"; _towerSub = text ?? ""; Ctl.SetCursor(false); }

        void TowerRetry() { _towerResult = ""; _towerSub = ""; Hud.BigMessage = ""; BeginTowerFloor(Sim.TowerCur != null ? Sim.TowerCur.N : 1); }
        void TowerNext() { int n = Sim.TowerCur != null ? Sim.TowerCur.N + 1 : 1; _towerResult = ""; StartTowerFloor(n); }
        void TowerBack()
        {
            _towerResult = ""; _towerSub = ""; Sim.OnTowerFailed = null; Sim.OnFightWon = null;
            Sim.ExitTower(); Sim.Story1 = S1; Sim.Story2 = S2; Sim.Story3 = S3;
            _titleMenu = "tower"; ToTitle();
        }

        // ------------------------------------------------------------ HUD
        /// <summary>OnGUI 每帧调用: 只在试剑塔层里画目标 / 计时 / 血条与结算面板。</summary>
        void DrawTowerHud()
        {
            if (Sim == null || Phase != Phase.Story || Sim.TowerCur == null || !Sim.TowerOn) return;
            var F = Sim.TowerCur; float W = Screen.width, H = Screen.height, s = Mathf.Clamp(H / 900f, .7f, 1.5f);
            bool fight = Sim.Mode == GameMode.Fight || Sim.Mode == GameMode.Dead;
            if (fight && !Hud.InDialogue)
            {
                float pw = 560 * s, px = (W - pw) * .5f, py = 10 * s;
                Hud.Box(new Rect(px, py, pw, 62 * s), new Color(.03f, .03f, .05f, .6f));
                Hud.Text(new Rect(px + 14 * s, py + 4 * s, pw - 28 * s, 28 * s), F.Title, Hud.Title, new Color(1f, .88f, .55f), TextAnchor.MiddleLeft);
                string clock; Color cc = new Color(.9f, .92f, .95f);
                float left = Sim.TowerLeft;
                if (F.Kind == TowerGoal.TimeAttack) { clock = "限时 " + Mathf.CeilToInt(left) + " 秒"; if (left < 15) cc = new Color(1f, .35f, .3f); }
                else if (F.Kind == TowerGoal.Survive || F.Kind == TowerGoal.Protect) { clock = "还需撑 " + Mathf.CeilToInt(left) + " 秒"; cc = new Color(.6f, .95f, .7f); }
                else clock = "用时 " + Sim.FightT.ToString("0") + " 秒";
                Hud.Text(new Rect(px + 14 * s, py + 4 * s, pw - 28 * s, 28 * s), clock + "　余敌 " + Sim.TowerFoesAlive, Hud.Title, cc, TextAnchor.MiddleRight);
                Hud.Text(new Rect(px + 14 * s, py + 34 * s, pw - 28 * s, 24 * s), F.Goal, Hud.Sized(Hud.Small, Mathf.RoundToInt(13 * s), false), new Color(.82f, .85f, .88f), TextAnchor.MiddleLeft);
                float by = Mathf.Max(py + 70 * s, 70 * s + 34 + 22 * s);      // 护法/塔主血条放到 Hud 提示行(y = 70*s, 高 30)之下, 否则"守护周牧…/最后一相…"提示压在血条标签上
                if (Sim.TowerWard != null) { TowerBar(new Rect(px, by, pw, 14 * s), "周牧 · 冲关中", Sim.TowerWard.Hp / Mathf.Max(1, Sim.TowerWard.MaxHp), new Color(.35f, .7f, .95f), s); by += 34 * s; }
                var B = Sim.TowerBoss;
                if (B != null && !B.Dead)
                {
                    string ph = Sim.TowerBossPhase == 1 ? "一相 · 剑" : Sim.TowerBossPhase == 2 ? "二相 · 雾" : "三相 · 风雨";
                    var col = Sim.TowerBossPhase == 1 ? new Color(.55f, .75f, 1f) : Sim.TowerBossPhase == 2 ? new Color(.6f, .4f, .85f) : new Color(.8f, .2f, .22f);
                    var br = new Rect(px, by, pw, 16 * s); TowerBar(br, "千面塔主（元婴）　" + ph, B.Hp / Mathf.Max(1, B.MaxHp), col, s);
                    foreach (var k in new[] { TowerTune.BossPhase2, TowerTune.BossPhase3 }) Hud.Box(new Rect(br.x + br.width * k - 1, br.y, 2, br.height), new Color(1, 1, 1, .7f));
                }
            }
            if (_towerResult.Length > 0)
            {
                bool win = _towerResult == "win";
                Hud.Box(new Rect(0, 0, W, H), new Color(0, 0, 0, .45f));
                var r = new Rect(W * .5f - 300 * s, H * .5f - 150 * s, 600 * s, 300 * s); Hud.Box(r, new Color(.05f, .04f, .05f, .95f)); Hud.Frame(r, win ? new Color(.86f, .7f, .3f) : new Color(.8f, .2f, .2f), 2);
                Hud.Text(new Rect(r.x, r.y + 18 * s, r.width, 70 * s), win ? "第" + Sim.TowerNum(F.N) + "层 · 破" : "败于第" + Sim.TowerNum(F.N) + "层", Hud.Big, win ? new Color(1f, .85f, .45f) : new Color(.95f, .3f, .25f), TextAnchor.MiddleCenter);
                Hud.Text(new Rect(r.x + 30 * s, r.y + 100 * s, r.width - 60 * s, 90 * s), _towerSub, Hud.Sized(Hud.Label, Mathf.RoundToInt(17 * s), true), new Color(.92f, .9f, .85f), TextAnchor.MiddleCenter);
                float by = r.yMax - 76 * s, bw = 170 * s, bh = 50 * s;
                bool next = win && F.N < Sim.TowerFloorCount;
                if (win)
                {
                    if (next && Button(new Rect(r.x + 50 * s, by, bw + 30 * s, bh), "上第" + Sim.TowerNum(F.N + 1) + "层")) TowerNext();
                    if (Button(new Rect(next ? r.xMax - 50 * s - bw : r.center.x - bw * .5f, by, bw, bh), "返回塔门")) TowerBack();
                }
                else
                {
                    if (Button(new Rect(r.x + 60 * s, by, bw, bh), "重来")) TowerRetry();
                    if (Button(new Rect(r.xMax - 60 * s - bw, by, bw, bh), "返回塔门")) TowerBack();
                }
            }
            else if (Sim.Mode == GameMode.Dead)
            {
                float bw = 150 * s, bh = 44 * s, y = H * .4f + 140;
                if (Button(new Rect(W * .5f - bw - 12 * s, y, bw, bh), "重来")) TowerRetry();
                if (Button(new Rect(W * .5f + 12 * s, y, bw, bh), "返回塔门")) TowerBack();
            }
        }

        void TowerBar(Rect bar, string label, float k, Color col, float s)
        {
            Hud.Text(new Rect(bar.x, bar.y - 20 * s, bar.width, 20 * s), label, Hud.Sized(Hud.Small, Mathf.RoundToInt(13 * s), false), new Color(.95f, .92f, .85f), TextAnchor.MiddleLeft);
            Hud.Box(bar, new Color(0, 0, 0, .7f)); Hud.Box(new Rect(bar.x + 2, bar.y + 2, (bar.width - 4) * Mathf.Clamp01(k), bar.height - 4), col);
        }

        // ------------------------------------------------------------ AutoShot
        /// <summary>
        /// AutoShot: "tower menu [sect]" 塔门 / "tower N [sect]" 直接开第 N 层(无淡入) / "tower win" 结算(余敌全灭) / "tower god" 主角无敌 /
        /// "tower phase K" 塔主打到第 K 相 / "tower unlock" 全部开放(只改内存, 不存档)。
        /// </summary>
        public string TowerShot(string[] a)
        {
            string arg = a.Length > 1 ? a[1] : "menu";
            if (arg == "menu") { if (a.Length > 2) _towerSect = a[2]; if (Phase != Phase.Title) ToTitle(); _titleMenu = "tower"; return "tower menu | "; }
            if (arg == "unlock") { TowerProg.Highest = Sim.TowerFloorCount; return "tower unlock | "; }
            if (arg == "god") { Sim.T.God = true; return "god | "; }
            if (arg == "win") { foreach (var A in Sim.Actors) if (A.Team == Team.Enemy && !A.Dead && !A.Phantom) Sim.KillActor(A); return "tower win | "; }
            if (arg == "phase") { var B = Sim.TowerBoss; if (B != null) { int k = int.Parse(a[2]); B.Hp = B.MaxHp * (k >= 3 ? TowerTune.BossPhase3 - .02f : TowerTune.BossPhase2 - .02f); } return "phase | "; }
            if (int.TryParse(arg, out int n))
            {
                if (a.Length > 2) _towerSect = a[2];
                Dev.Open = false; Hud.BigMessage = ""; BeginTowerFloor(n); Hud.ShowBanner(Sim.TowerFloors[n].Title, 1);
                return "tower " + n + " " + _towerSect + " foes=" + Sim.TowerFoesAlive + " env=" + Sim.Env.Kind + " | ";
            }
            return "tower ? | ";
        }
    }
}
