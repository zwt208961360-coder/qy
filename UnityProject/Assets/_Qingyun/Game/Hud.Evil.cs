using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>邪道线关卡 HUD: 顶部目标提示 + 每个目标的状态(山道截杀: 离墨寒/离终点距离与 逃跑中/已毙/已逃)。</summary>
    public partial class Hud
    {
        int _sealHp = -1; string _sealTxt = "";

        static string PalaceGoal(Sim sim, Actor P)
        {
            if (sim.PalaceSeized)
            {
                int left = sim.PalacePursuersAlive; var gb = sim.PalaceBoss; if (gb != null && !gb.Dead && !gb.Gone) left++;      // 抢先夺宝时顾长风也在追
                return "目标：携宝杀出洞府   离洞口 " + Mathf.Max(0, Mathf.RoundToInt(Sim.FlatDist(P.Pos, PalacePlan.BossExit) - Sim.PalaceExitR)) + " 米" + (left > 0 ? "   追兵 " + left + " 人" : "   追兵已清");
            }
            if (sim.PalaceBossHolds && !sim.PalaceBossDown) return "目标：截杀携宝遁走的顾长风，夺回古修遗宝（别让他飞出洞口）";
            if (sim.PalaceBossHolds) return "目标：到顾长风尸身旁取走古修遗宝";
            if (sim.Seal != null && sim.Seal.On) return sim.PalaceBossDown ? "目标：击破正殿禁制，夺取祭台上的古修遗宝" : "目标：抢在顾长风之前破禁夺宝（禁制未破，谁也进不了正殿）";
            return sim.PalaceBossDown ? "目标：前往太虚正殿祭台，夺取古修遗宝" : "目标：禁制已破——抢在顾长风之前夺取祭台上的古修遗宝";
        }

        /// <summary>正殿禁制耐久条(金色; 破后灰色"已破")。</summary>
        void DrawSealBar(Sim sim, Rect br, float s)
        {
            var S = sim.Seal; if (S == null) return;
            Color frame = new Color(.85f, .66f, .25f, .95f);
            Box(br, new Color(0, 0, 0, .6f));
            if (S.On)
            {
                float k = S.MaxHp > 0 ? Mathf.Clamp01(S.Hp / S.MaxHp) : 0;
                var fill = Color.Lerp(new Color(.9f, .66f, .18f), new Color(1f, .95f, .7f), Mathf.Clamp01(S.HitFlash));
                Box(new Rect(br.x + 2, br.y + 2, (br.width - 4) * k, br.height - 4), fill);
                int hp = Mathf.CeilToInt(S.Hp); if (hp != _sealHp) { _sealHp = hp; _sealTxt = "正殿禁制  " + hp + " / " + Mathf.CeilToInt(S.MaxHp); }
                Frame(br, frame, 1);
                Text(br, _sealTxt, _small, Color.white, TextAnchor.MiddleCenter);
            }
            else
            {
                Box(new Rect(br.x + 2, br.y + 2, br.width - 4, br.height - 4), new Color(.32f, .32f, .32f, .8f)); Frame(br, new Color(.5f, .5f, .5f), 1);
                Text(br, "正殿禁制  [已破]", _small, new Color(.85f, .85f, .85f), TextAnchor.MiddleCenter);
            }
        }

        public void DrawEvilStatus(Sim sim, Actor P, float s)
        {
            if (sim == null || P == null) return; EnsureStyles();
            float W0 = Screen.width, y = 12 * s, lh = 24 * s;
            bool ambush = sim.FightKind == "evil_ambush", palace = sim.FightKind == "evil_palace";
            string goal = ambush ? "目标：截杀韩松、苏芷，一个也不能放走（离你 110 米或逃到终点即跑掉）"
                : palace ? PalaceGoal(sim, P)
                : "目标：诛灭明灯禅师与三名青云弟子（打碎大殿心灯可破其心灯诀）";
            var r = new Rect(W0 * .5f - 330 * s, y - 4 * s, 660 * s, lh + 6 * s + (ambush ? 2 : palace ? 2 + sim.EvilTargets.Count : 5) * lh + 8 * s);
            Box(r, new Color(.05f, .04f, .05f, .62f)); Frame(r, new Color(.62f, .2f, .2f, .9f), 1.2f);
            Text(new Rect(r.x, y, r.width, lh), goal, _lbl, new Color(1f, .82f, .7f), TextAnchor.MiddleCenter); y += lh + 4 * s;
            foreach (var a in sim.EvilTargets)
            {
                if (a == null) continue;
                string st; Color c;
                if (a.Dead) { st = "已毙"; c = new Color(.6f, .6f, .6f); }
                else if (a.Escaped) { st = "已逃"; c = new Color(1f, .3f, .25f); }
                else if (ambush && !sim.EvilAlarm) { st = "未察觉"; c = new Color(.8f, .9f, 1f); }
                else if (palace && a == sim.PalaceBoss && a.Gone) { st = "遁走"; c = new Color(.7f, .7f, .7f); }
                else if (palace && a.Gone) { st = "已甩开"; c = new Color(.7f, .7f, .7f); }
                else if (palace && (a != sim.PalaceBoss || sim.PalaceSeized)) { st = a == sim.PalaceBoss ? "追杀你！" : "追兵·堵截中"; c = new Color(1f, .5f, .4f); }
                else if (palace && a == sim.PalaceBoss && !sim.PalaceBossEngaged)
                {
                    int ph = sim.PalaceBossPhase;
                    st = ph == 0 ? "轰击禁制中" : ph == 1 ? "入殿夺宝！" : "携宝遁走！";
                    c = ph == 0 ? new Color(1f, .78f, .45f) : new Color(1f, .35f, .25f);
                }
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
            if (palace)
            {
                PalaceSealFx.Get();      // 确保禁制特效层 / 携宝显示已建立
                var tp = sim.PalaceTreasureAt; float td = Sim.FlatDist(P.Pos, tp);
                var B = sim.PalaceBoss; bool held = sim.PalaceBossHolds && B != null && !sim.PalaceSeized, bossUp = B != null && !B.Dead && !B.Gone;
                string ts; Color tc = new Color(1f, .86f, .45f);
                if (sim.PalaceSeized)
                {
                    ts = "古修遗宝  [已到手]   洞口在宫门之外";
                    if (PalaceScene.Treasure != null && PalaceScene.Treasure.activeSelf) PalaceScene.Treasure.SetActive(false);      // 携宝: 祭台上的遗宝收起
                }
                else if (held && bossUp) { ts = "古修遗宝  [在顾长风手中！]   离你 " + Mathf.RoundToInt(td) + " 米   离洞口 " + Mathf.RoundToInt(Sim.FlatDist(B.Pos, PalacePlan.BossExit)) + " 米"; tc = new Color(1f, .3f, .22f, .7f + .3f * Mathf.Abs(Mathf.Sin(Time.unscaledTime * 5f))); }
                else if (held) ts = "古修遗宝  [顾长风尸身旁]   离你 " + Mathf.RoundToInt(td) + " 米";
                else if (sim.PalaceBossRushing) { ts = "古修遗宝  [祭台]   顾长风正奔向祭台！"; tc = new Color(1f, .35f, .25f); }
                else ts = "古修遗宝  [祭台]   离你 " + Mathf.RoundToInt(td) + " 米";
                Text(new Rect(r.x, y, r.width, lh), ts, _lbl, tc, TextAnchor.MiddleCenter); y += lh;
                DrawSealBar(sim, new Rect(r.x + 90 * s, y + 2 * s, r.width - 180 * s, lh - 4 * s), s);
            }
            if (!ambush && !palace && sim.EvilLamp != null)
            {
                var L = sim.EvilLamp; bool broken = L.State == StructState.Destroyed;
                Text(new Rect(r.x, y, r.width, lh), "心灯  " + (broken ? "[已灭]" : "[常明]  耐久 " + Mathf.RoundToInt(L.MaxHp > 0 ? L.Hp / L.MaxHp * 100 : 0) + "%"), _lbl, broken ? new Color(.6f, .6f, .6f) : new Color(1f, .9f, .5f), TextAnchor.MiddleCenter);
            }
        }
    }
}
