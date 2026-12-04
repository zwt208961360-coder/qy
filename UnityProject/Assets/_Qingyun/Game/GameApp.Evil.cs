using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>邪道 · 雾都线: 标题子菜单入口、三章开战、胜负横幅(重来 / 返回)、第二 / 三章解锁。</summary>
    public partial class GameApp
    {
        /// <summary>标题页当前子菜单: "" 主菜单 / "qingyun" 青云线 / "evil" 邪道 · 雾都线。</summary>
        string _titleMenu = "";
        string _evilResult = "", _evilSub = "";

        public static bool EvilUnlocked => PlayerPrefs.GetInt(Sim.EvilUnlockKey, 0) > 0;
        public static bool EvilUnlocked3 => PlayerPrefs.GetInt(Sim.EvilUnlock3Key, 0) > 0;
        static readonly string[] EvilChapterKinds = { "", "evil_ambush", "evil_temple", "evil_palace" };
        static readonly string[] EvilChapterTitles = { "", "第一章 · 山道截杀", "第二章 · 夜袭灵光寺", "第三章 · 古修洞府" };

        /// <summary>离开邪道线: 主角换回陆沉、恢复正道台词库(进入青云线/联机前调用)。</summary>
        void RestoreQingyunHero()
        {
            if (Sim == null) return;
            Sim.RestoreHero(); Sim.Story1 = S1; Sim.Story2 = S2; Sim.Story3 = S3; Sim.OnEvilFailed = null;
        }

        /// <summary>开第 ch 章(1 山道截杀 / 2 夜袭灵光寺 / 3 古修洞府)。</summary>
        public void StartEvilChapter(int ch)
        {
            if (Phase == Phase.Net) return;
            if (ch == 4) { if (EvilUnlocked4) StartEvil4Chapter(); return; }      // 第四章·断云谷夺丹(GameApp.Evil4.cs)
            if (ch == 5) { if (EvilUnlocked5) StartEvil5Chapter(); return; }      // 第五章·皇城(GameApp.Evil5.cs)
            if (ch < 1 || ch > 3) return;
            if (ch == 2 && !EvilUnlocked) return;
            if (ch == 3 && !EvilUnlocked3) return;
            Dev.Open = false; Ctl.InputBlocked = false; Hud.BigMessage = ""; Hud.TopText = ""; _evilResult = ""; _evilSub = "";
            FadeThen(() =>
            {
                Phase = Phase.Story; Sim.Sandbox = false;
                Sim.OnFightWon = OnEvilWon; Sim.OnEvilFailed = OnEvilFailed;
                Sim.StartFight(EvilChapterKinds[ch]);
                Ctl.SetCursor(true); Rig.Snap = true;
                Hud.ShowBanner(EvilChapterTitles[ch], 1);
            });
        }

        void OnEvilWon()
        {
            _evilResult = "win";
            if (Sim.FightKind == "evil_ambush")
            {
                PlayerPrefs.SetInt(Sim.EvilUnlockKey, 1); PlayerPrefs.Save();
                _evilSub = "韩松、苏芷死在山道上，信没送到青云。\n已解锁：第二章 · 夜袭灵光寺";
            }
            else if (Sim.FightKind == "evil_temple")
            {
                PlayerPrefs.SetInt(Sim.EvilUnlock3Key, 1); PlayerPrefs.Save();
                _evilSub = (Sim.Ward != null && Sim.Ward.On ? "护寺金光还亮着，里头的人已经死绝了。" : "灯塔全倒，明灯禅师圆寂。")
                    + "\n照夜尊者赶到时，寺里没剩一个喘气的。\n已解锁：第三章 · 古修洞府";
            }
            else
            {
                if (PalaceScene.Treasure != null) PalaceScene.Treasure.SetActive(false);
                _evilSub = (Sim.PalaceBossDown ? "顾长风败亡，三名正道筑基也没能拦住你。" : "顾长风与三名正道筑基一路追杀，也没能拦住你。") + "\n太虚真人的遗宝，让你带出了洞府。";
                PlayerPrefs.SetInt(Sim.EvilUnlock4Key, 1); PlayerPrefs.Save(); _evilSub += "\n已解锁：第四章 · 断云谷夺丹";
            }
        }

        void OnEvilFailed(string text)
        {
            _evilResult = "fail"; _evilSub = text;
            if (Sim.FightKind == "evil_palace" && text != null && text.Contains("遗宝") && PalaceScene.Treasure != null) PalaceScene.Treasure.SetActive(false);      // 被顾长风抢走
        }

        void EvilRetry() { _evilResult = ""; _evilSub = ""; Hud.BigMessage = ""; Sim.OnFightWon = OnEvilWon; Sim.OnEvilFailed = OnEvilFailed; Retry(); Ctl.SetCursor(true); }
        void EvilBack() { _evilResult = ""; _evilSub = ""; _titleMenu = "evil"; ToTitle(); }

        /// <summary>OnGUI 每帧调用: 只在邪道关卡里画目标状态与胜负面板。</summary>
        void DrawEvilHud()
        {
            if (Phase != Phase.Story || Sim == null || !Sim.EvilFight) return;
            float W = Screen.width, H = Screen.height, s = Mathf.Clamp(H / 900f, .7f, 1.5f);
            if (Sim.Mode == GameMode.Fight || Sim.Mode == GameMode.Dead) Hud.DrawEvilStatus(Sim, Local, s);
            if (_evilResult.Length > 0)
            {
                bool win = _evilResult == "win";
                Hud.Box(new Rect(0, 0, W, H), new Color(0, 0, 0, .45f));
                var r = new Rect(W * .5f - 300 * s, H * .5f - 150 * s, 600 * s, 300 * s); Hud.Box(r, new Color(.05f, .04f, .05f, .95f)); Hud.Frame(r, win ? new Color(.86f, .7f, .3f) : new Color(.8f, .2f, .2f), 2);
                Hud.Text(new Rect(r.x, r.y + 18 * s, r.width, 70 * s), win ? (Sim.FightKind == "evil_ambush" ? "截杀功成" : Sim.FightKind == "evil_palace" ? "夺宝功成" : "灯灭寺倾") : Sim.FightKind == "evil_temple" && Sim.TempleEscaped ? "无功而返" : "任务失败", Hud.Big, win ? new Color(1f, .85f, .45f) : new Color(.95f, .3f, .25f), TextAnchor.MiddleCenter);
                var ws = Hud.Sized(Hud.Label, Mathf.RoundToInt(17 * s), true);
                Hud.Text(new Rect(r.x + 30 * s, r.y + 100 * s, r.width - 60 * s, 90 * s), _evilSub, ws, new Color(.92f, .9f, .85f), TextAnchor.MiddleCenter);
                float by = r.yMax - 76 * s, bw = 170 * s, bh = 50 * s;
                if (win)
                {
                    int nextCh = Sim.FightKind == "evil_ambush" ? 2 : Sim.FightKind == "evil_temple" ? 3 : Sim.FightKind == "evil_palace" ? 4 : 0; bool next = nextCh > 0;
                    if (next && Button(new Rect(r.x + 50 * s, by, bw + 30 * s, bh), nextCh == 4 ? Evil4Title : EvilChapterTitles[nextCh])) { _evilResult = ""; StartEvilChapter(nextCh); }
                    if (Button(new Rect(next ? r.xMax - 50 * s - bw : r.center.x - bw * .5f, by, bw, bh), "返回邪道线")) EvilBack();
                }
                else
                {
                    if (Button(new Rect(r.x + 60 * s, by, bw, bh), "重来")) EvilRetry();
                    if (Button(new Rect(r.xMax - 60 * s - bw, by, bw, bh), "返回")) EvilBack();
                }
            }
            else if (Sim.Mode == GameMode.Dead)
            {
                float bw = 150 * s, bh = 44 * s, y = H * .4f + 140;
                if (Button(new Rect(W * .5f - bw - 12 * s, y, bw, bh), "重来")) EvilRetry();
                if (Button(new Rect(W * .5f + 12 * s, y, bw, bh), "返回")) EvilBack();
            }
        }
    }
}
