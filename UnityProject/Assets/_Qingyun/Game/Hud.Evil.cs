using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>邪道线关卡 HUD: 顶部目标提示 + 每个目标的状态(山道截杀: 离墨寒/离终点距离与 逃跑中/已毙/已逃)。</summary>
    public partial class Hud
    {
        public void DrawEvilStatus(Sim sim, Actor P, float s)
        {
            if (sim == null || P == null) return; EnsureStyles();
            float W0 = Screen.width, y = 12 * s, lh = 24 * s;
            bool ambush = sim.FightKind == "evil_ambush";
            string goal = ambush ? "目标：截杀韩松、苏芷，一个也不能放走（离你 110 米或逃到终点即跑掉）" : "目标：诛灭明灯禅师与三名青云弟子（打碎大殿心灯可破其心灯诀）";
            var r = new Rect(W0 * .5f - 330 * s, y - 4 * s, 660 * s, lh + 6 * s + (ambush ? 2 : 5) * lh + 8 * s);
            Box(r, new Color(.05f, .04f, .05f, .62f)); Frame(r, new Color(.62f, .2f, .2f, .9f), 1.2f);
            Text(new Rect(r.x, y, r.width, lh), goal, _lbl, new Color(1f, .82f, .7f), TextAnchor.MiddleCenter); y += lh + 4 * s;
            foreach (var a in sim.EvilTargets)
            {
                if (a == null) continue;
                string st; Color c;
                if (a.Dead) { st = "已毙"; c = new Color(.6f, .6f, .6f); }
                else if (a.Escaped) { st = "已逃"; c = new Color(1f, .3f, .25f); }
                else if (ambush && !sim.EvilAlarm) { st = "未察觉"; c = new Color(.8f, .9f, 1f); }
                else { st = ambush ? "逃跑中" : "交战中"; c = ambush ? new Color(1f, .78f, .35f) : new Color(1f, .6f, .5f); }
                string line = a.Name + "  [" + st + "]";
                if (!a.Dead && !a.Escaped)
                {
                    float pd = Sim.FlatDist(a.Pos, P.Pos); line += "   离你 " + Mathf.RoundToInt(pd) + " 米";
                    if (ambush)
                    {
                        int route = a.Ai != null && a.Ai.FleeRoute > 0 ? a.Ai.FleeRoute : 1;
                        line += "   离" + Sim.EvilEndName(route) + " " + Mathf.RoundToInt(Sim.FlatDist(a.Pos, Sim.EvilEnd(route))) + " 米";
                        if (sim.EvilAlarm && pd > 80) c = Color.Lerp(c, new Color(1f, .25f, .2f), Mathf.Clamp01((pd - 80) / 30f));
                    }
                    else line += "   气血 " + Mathf.RoundToInt(a.MaxHp > 0 ? a.Hp / a.MaxHp * 100 : 0) + "%";
                }
                Text(new Rect(r.x, y, r.width, lh), line, _lbl, c, TextAnchor.MiddleCenter); y += lh;
            }
            if (!ambush && sim.EvilLamp != null)
            {
                var L = sim.EvilLamp; bool broken = L.State == StructState.Destroyed;
                Text(new Rect(r.x, y, r.width, lh), "心灯  " + (broken ? "[已灭]" : "[常明]  耐久 " + Mathf.RoundToInt(L.MaxHp > 0 ? L.Hp / L.MaxHp * 100 : 0) + "%"), _lbl, broken ? new Color(.6f, .6f, .6f) : new Color(1f, .9f, .5f), TextAnchor.MiddleCenter);
            }
        }
    }
}
