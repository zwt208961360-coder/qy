using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>邪道第二章·夜袭灵光寺 的 AutoShot 调试命令(Sim.EvilTemple.cs)。</summary>
    public partial class GameApp
    {
        /// <summary>
        /// ev2 [god]            : 走正式入口开第二章(跳过钟声前摇), god = 主角无敌
        /// ev2time &lt;秒&gt;       : 把元婴倒计时拨到剩 N 秒(0 = 立即驰援)
        /// ev2node &lt;n&gt;        : 打碎前 n 座护法灯塔(3 = 阵破)
        /// ev2pulse             : 让金光震 0.5 秒后发动
        /// ev2fail / ev2esc      : 直接看被擒 / 逃脱面板
        /// ev2info              : 输出阵 / 计时 / 守敌状态
        /// </summary>
        public string TempleShot(string[] a)
        {
            string c = a[0]; var W = Sim.Ward;
            if (c == "ev2")
            {
                StartEvilChapterNow(2); Sim.Ready = 0; if (a.Length > 1 && a[1] == "god") Sim.T.God = true;
                return "";
            }
            if (c == "ev2time") { float left = a.Length > 1 ? float.Parse(a[1]) : 0; Sim.FightT = Mathf.Max(0, TempleTune.TimeLimit - left); return ""; }
            if (c == "ev2node" && W != null) { int n = a.Length > 1 ? int.Parse(a[1]) : 1; for (int i = 0; i < n && i < W.Nodes.Count; i++) Sim.DamageStructure(W.Nodes[i], W.Nodes[i].MaxHp * 2, Local); return ""; }
            if (c == "ev2pulse" && W != null) { W.PulseIn = .5f; return ""; }
            if (c == "ev2fail") { OnEvilFailed("照夜尊者一张灯网封住山门。墨寒力竭被擒。"); return ""; }
            if (c == "ev2esc") { Sim.TempleEscaped = true; OnEvilFailed("照夜尊者赶到，墨寒带伤逃了。心灯还亮着，人也没杀完，白跑一趟。"); return ""; }
            if (c == "ev2info")
            {
                string s = "ward=" + (W == null ? "null" : W.On + " nodes=" + W.NodesLeft + " pulseIn=" + W.PulseIn.ToString("0.0")) + " left=" + Sim.TempleTimeLeft.ToString("0") + " elder=" + Sim.TempleElderPhase + " esc=" + Sim.TempleEscapeLeft.ToString("0") + " | ";
                foreach (var t in Sim.EvilTargets) if (t != null) s += t.Name + " hp=" + Mathf.RoundToInt(t.Hp) + " pos=" + t.Pos + " fb=" + t.TmFallback + " | ";
                return s;
            }
            return "";
        }

        /// <summary>不经淡入淡出直接开第二章(调试截图用)。</summary>
        void StartEvilChapterNow(int ch)
        {
            Dev.Open = false; Ctl.InputBlocked = false; Hud.BigMessage = ""; Hud.TopText = ""; _evilResult = ""; _evilSub = "";
            Phase = Phase.Story; Sim.Sandbox = false; Sim.OnFightWon = OnEvilWon; Sim.OnEvilFailed = OnEvilFailed;
            Sim.StartFight(EvilChapterKinds[ch]); Ctl.SetCursor(true); Rig.Snap = true;
        }
    }
}
