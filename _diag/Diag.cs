using System;
using System.Collections.Generic;
using System.Globalization;
using Qingyun.Core;

// 离线诊断: 第三章废城, 逐笔统计邪修在雾中的法力收支
public static class Diag
{
    class Ev : SimEvents { }
    static string F(float v) => v.ToString("0.0", CultureInfo.InvariantCulture);

    class Acc
    {
        public float dash, shield, blood, merge, regen, cast, other, qi;
        public int nBeam, nSword, nBlood, nMist, nCloud, nBlink;
        public float minLing = 1e9f, inMist;
        public float prevLing, prevQi;
        public float prevBeamCd, prevSwordCd, prevBloodCd, prevMistCd, prevBlinkCd;
        public bool prevFly;
    }

    public static void Main(string[] args)
    {
        int seed = args.Length > 0 ? int.Parse(args[0]) : 1;
        float seconds = args.Length > 1 ? float.Parse(args[1], CultureInfo.InvariantCulture) : 60f;
        bool detail = args.Length > 2 && args[2] == "detail";

        var sim = new Sim(null, null, new Ev(), new Rng(seed));
        var P = sim.CreatePlayer();
        sim.EnvFactory = k => Sim.DefaultEnv(k);
        sim.StartFight("town_blood_pit");
        sim.T.God = true; sim.Ready = 0;

        var raiders = new List<Actor>();
        var acc = new Dictionary<Actor, Acc>();
        foreach (var a in sim.Actors) if (a.Kind == "town_raider") { raiders.Add(a); acc[a] = new Acc { prevLing = a.Ling, prevQi = a.Qi, prevFly = a.Fly }; }

        float step = 1f / 60f, nextReport = 0f;
        var watch = raiders[0];

        for (float t = 0; t < seconds; t += step)
        {
            P.Hp = P.MaxHp; P.Ling = P.MaxLing; P.Qi = P.MaxQi;
            // 记录施法前状态, 用于识别本帧发生了哪些动作
            foreach (var a in raiders)
            {
                var c = acc[a];
                c.prevLing = a.Ling; c.prevQi = a.Qi;
                c.prevBeamCd = a.BeamCd; c.prevSwordCd = a.SwordCd; c.prevBloodCd = a.BloodCd;
                c.prevMistCd = a.MistCd; c.prevBlinkCd = a.BlinkCd; c.prevFly = a.Fly;
            }
            sim.Step(step);
            foreach (var a in raiders)
            {
                if (a.Dead) continue;
                var c = acc[a];
                if (a.Ling < c.minLing) c.minLing = a.Ling;
                if (a.InMist != null && a.InMist.Team == a.Team) c.inMist += step;
                // 动作识别: 冷却被重置为正值 => 该动作本帧发生
                if (a.BeamCd > c.prevBeamCd + .5f) c.nBeam++;
                if (a.SwordCd > c.prevSwordCd + .05f) c.nSword++;
                if (a.BloodCd > c.prevBloodCd + 1f) c.nBlood++;
                if (a.MistCd > c.prevMistCd + 1f) c.nMist++;
                if (a.BlinkCd > c.prevBlinkCd + 1f) c.nBlink++;
                if (a.Fly && !c.prevFly) c.nCloud++;
                // 分项持续开销
                if (a.Dashing) c.dash += 5 * step;
                if (a.ShieldUp) c.shield += sim.T.FabOf(a.DefKind).Hold * Sim.CostK(a.Def.Get(a.DefKind).Q) * step;
                if (a.BloodT > 0) c.blood += Sim.BloodUpkeep * step;
                if (a.MergeT > 0) c.merge += Sim.MergeDrain * a.MergeK * step;
                if (a.QiConv > 0 && a.Qi > c.prevQi) c.qi += (a.Qi - c.prevQi) * sim.T.MISC.QI_RATIO;
                if (!a.Dashing && a.ManaLock <= 0)
                    c.regen += a.MaxLing * .04f * (a.Fly && !sim.AirOnly ? .5f : 1) * (a.ShieldUp ? .5f : 1)
                        * (a.Evil && a.InMist != null && a.InMist.Team == a.Team ? 2.2f : 1f) * step;
            }
            if (detail && t >= nextReport && t < 60f)
            {
                nextReport += 1f;
                var a = watch;
                Console.WriteLine("t=" + F(t) + " " + a.Name + " Ling=" + F(a.Ling) + " (" + F(a.Ling / a.MaxLing * 100) + "%)"
                    + " mist=" + (a.InMist != null ? (a.InMist.Team == a.Team ? "own" : "foe") : "none")
                    + " fly=" + a.Fly + " dash=" + a.Dashing + " shield=" + a.ShieldUp
                    + " beamCd=" + F(a.BeamCd) + " swordCd=" + F(a.SwordCd) + " bloodT=" + F(a.BloodT)
                    + " target=" + (a.Target != null ? a.Target.Name : "-")
                    + " dist=" + (a.Target != null ? F(a.Chest.DistanceTo(a.Target.Chest)) : "-"));
            }
        }

        Console.WriteLine("\n=== 法力收支汇总 (" + F(seconds) + "s, seed=" + seed + ") ===");
        foreach (var a in raiders)
        {
            var c = acc[a];
            float known = c.dash + c.shield + c.blood + c.merge + c.qi;
            Console.WriteLine(a.Name + " 最低=" + F(c.minLing / a.MaxLing * 100) + "% 己雾=" + F(c.inMist) + "s");
            Console.WriteLine("   动作次数: 破雾=" + c.nBeam + " 飞剑/珠=" + c.nSword + " 汲血=" + c.nBlood + " 聚云=" + c.nMist + " 血遁=" + c.nBlink + " 腾云=" + c.nCloud);
            Console.WriteLine("   持续耗: 遁=" + F(c.dash) + " 举盾=" + F(c.shield) + " 汲血维持=" + F(c.blood) + " 合剑=" + F(c.merge) + " 转真气=" + F(c.qi));
            Console.WriteLine("   估算回复=" + F(c.regen) + " (未计上限截断)");
            float castEst = c.nBeam * sim.T.Pofog.Cost + c.nSword * sim.T.Orb.Cost + c.nBlood * Sim.BloodCost + c.nBlink * 0f;
            Console.WriteLine("   估算施法耗(基础价, 未计耐久系数)=" + F(castEst) + "  合计估算耗=" + F(castEst + known));
        }
    }
}