using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 人物身体互挡(Sim.Bodies.cs)与武器的体(Sim.WeaponShapes.cs), 策划 2026-12-06 定。借皇城的凡人兵做靶子(外城南的空地), 与皇城测试共用串行组。
    /// </summary>
    [Collection("Evil5Serial")]
    public class BodyCollisionTests
    {
        readonly ITestOutputHelper _out;
        public BodyCollisionTests(ITestOutputHelper o) { _out = o; }

        const float Z0 = 125f;      // 外城南的空地(护城河以南、援军出现处以北)

        static Sim Start(int seed = 5)
        {
            var sim = Evil5BalanceTests.Make(seed); sim.StartFight(Sim.Evil5Kind); sim.Ready = 0; sim.Evil5.NextShockT = 1e9f;
            foreach (var a in sim.Actors) a.Gone = true;      // 清场, 只留测试摆的人
            return sim;
        }
        static void Put(Sim sim, Actor a, float x, float z, float yaw = 0)
        {
            a.Gone = false; a.Dead = false; a.Pos = new Vec3(x, sim.FloorAt(x, z), z); a.Vel = Vec3.Zero; a.Kb = Vec3.Zero; a.Fly = false; a.OnGround = true; a.Yaw = yaw; a.Stagger = 0; a.Invuln = 0; a.Hp = a.MaxHp; sim.UpdateBoxes(a);
            var u = sim.MortalOf(a); if (u != null) { u.S.Act = GxAct.Idle; if (u.S.Role == GuanxingPlan.Role.Shield) u.S.Guard = GxTune.ShieldGuard; }
            if (a.MainArm != null) a.MainArm.Dur = a.MainArm.Def.Dur;      // 每次摆位兵器都是新的(这里量的是几何, 不让几百次出手把枪用断; 耐久见 MortalArmsTests)
            sim.BodyGridInvalidate();
        }
        static List<MortalUnit> Units(Sim sim, bool def, GuanxingPlan.Role r) => sim.Evil5Mortals.M.Units.Where(u => u.Def == def && u.S.Role == r && u.Group != 7).ToList();

        // ================= 第一步: 身体 =================
        [Fact] public void Everyone_is_pushed_apart_softly()      // 策划 12-06: 所有人之间都软推(原: 敌我一帧推开)
        {
            var sim = Start(); var M = sim.Evil5Mortals.M;
            var foeA = Units(sim, false, GuanxingPlan.Role.Spear)[0].A; var foeB = Units(sim, true, GuanxingPlan.Role.Spear)[0].A;
            Put(sim, foeA, 0, Z0); Put(sim, foeB, .3f, Z0);
            sim.StepBodies(1 / 60f);
            float d = Sim.FlatDist(foeA.Pos, foeB.Pos); _out.WriteLine($"foes after one frame {d:0.000} (want ≥ {foeA.HbR + foeB.HbR - .01f:0.00})");
            // 叠进 .54 米(超过软推底线 SoftMaxOverlap × 半径和): 超出底线的部分当帧推开, 剩下的 .25 米按软推慢慢消
            float floor = (foeA.HbR + foeB.HbR) * (1 - sim.T.BODY.SoftMaxOverlap);
            Assert.True(d >= floor - .01f && d < foeA.HbR + foeB.HbR - .05f, "敌我一帧只推到软推底线(软推): " + d);
            for (int i = 0; i < 60; i++) sim.StepBodies(1 / 60f);
            Assert.True(Sim.FlatDist(foeA.Pos, foeB.Pos) >= foeA.HbR + foeB.HbR - .05f, "一秒后应当基本分开");

            var al = Units(sim, false, GuanxingPlan.Role.Spear); var a1 = al[1].A; var a2 = al[2].A;
            Put(sim, a1, 6, Z0); Put(sim, a2, 6.3f, Z0);
            sim.StepBodies(1 / 60f); float d1 = Sim.FlatDist(a1.Pos, a2.Pos);
            for (int i = 0; i < 60; i++) sim.StepBodies(1 / 60f);
            float d60 = Sim.FlatDist(a1.Pos, a2.Pos); _out.WriteLine($"allies: one frame {d1:0.000}, one second {d60:0.000}");
            Assert.True(d1 >= floor - .01f && d1 < a1.HbR + a2.HbR - .05f, "队友一帧只推到软推底线: " + d1);
            Assert.True(d60 > .8f, "队友一秒后基本分开: " + d60);
        }

        /// <summary>软推下两个相向走的敌人不会互相穿过去: 可以挤着擦肩, 不能穿心而过(SoftMaxOverlap 兜底)。</summary>
        [Fact] public void Foes_walking_head_on_do_not_pass_through_each_other()
        {
            var sim = Start(); float dt = 1 / 60f;
            var a = Units(sim, false, GuanxingPlan.Role.Spear)[0].A; var b = Units(sim, true, GuanxingPlan.Role.Spear)[0].A;
            Put(sim, a, -3f, Z0, MathF.PI / 2); Put(sim, b, 3f, Z0 + .05f, -MathF.PI / 2);      // 几乎正对着走(错开 5 厘米)
            float R = a.HbR + b.HbR, minD = 99, side = 0; int cross = -1;
            for (int i = 0; i < 180; i++)
            {
                sim.MoveActor(a, new Vec3(1, 0, 0), false, dt); sim.MoveActor(b, new Vec3(-1, 0, 0), false, dt);
                sim.UpdateBoxes(a); sim.UpdateBoxes(b); sim.BodyGridInvalidate(); sim.StepBodies(dt);
                minD = MathF.Min(minD, Sim.FlatDist(a.Pos, b.Pos));
                if (cross < 0 && a.Pos.X >= b.Pos.X) { cross = i; side = MathF.Abs(a.Pos.Z - b.Pos.Z); }      // 交错的那一刻两人横向错开多少
            }
            _out.WriteLine($"head-on: closest {minD:0.000} m (radius sum {R:0.00}, soft floor {R * (1 - sim.T.BODY.SoftMaxOverlap):0.00}); squeezed past at frame {cross}, side-by-side {side:0.000} m");
            // 穿心 = 中心距小于软推底线; 交错时两人必须横向让开至少底线那么宽(是从旁边挤过去的, 不是从身体里穿过去的)
            Assert.True(minD >= R * (1 - sim.T.BODY.SoftMaxOverlap) - .02f, "叠得比软推底线还深(穿心): " + minD);
            Assert.True(cross < 0 || side >= R * (1 - sim.T.BODY.SoftMaxOverlap) - .02f, "交错时没有横向让开: " + side);
            // 错开半个身位: 可以挤着擦肩走过去
            Put(sim, a, -3f, Z0 + 3, MathF.PI / 2); Put(sim, b, 3f, Z0 + 3 + .45f, -MathF.PI / 2);
            for (int i = 0; i < 240; i++)
            {
                sim.MoveActor(a, new Vec3(1, 0, 0), false, dt); sim.MoveActor(b, new Vec3(-1, 0, 0), false, dt);
                sim.UpdateBoxes(a); sim.UpdateBoxes(b); sim.BodyGridInvalidate(); sim.StepBodies(dt);
            }
            _out.WriteLine($"offset .45: a {a.Pos}, b {b.Pos}");
            Assert.True(a.Pos.X > b.Pos.X, "错开半个身位应当能挤着擦肩过去");
        }

        [Fact] public void Cultivator_cannot_bulldoze_mortals()      // 策划 12-06: 修士不能直接撞开凡人(同质量, 各让一半)
        {
            var sim = Start(); var P = sim.Player;
            var m = Units(sim, true, GuanxingPlan.Role.Spear)[0].A;      // 禁军(敌方)凡人
            Put(sim, P, 0, Z0); Put(sim, m, .4f, Z0);
            var p0 = P.Pos; var m0 = m.Pos; sim.StepBodies(1 / 60f);
            float dp = Sim.FlatDist(P.Pos, p0), dm = Sim.FlatDist(m.Pos, m0); _out.WriteLine($"cultivator moved {dp:0.000}, mortal moved {dm:0.000}");
            Assert.True(dp > 0 && dm < dp * 1.5f && dp < dm * 1.5f, "修士与凡人各让一半");
            // 飞在头顶的不挡
            Put(sim, m, .2f, Z0); P.Pos.Y += 2.5f; P.Fly = true; sim.UpdateBoxes(P); var q0 = m.Pos; sim.BodyGridInvalidate(); sim.StepBodies(1 / 60f);
            Assert.True(Sim.FlatDist(m.Pos, q0) < 1e-4f, "高度不重叠不挡");
        }

        // ================= 第二步: 武器的体 =================
        /// <summary>两面盾之间留缝: 对准缝刺的枪刺中后排, 对准盾面刺的被挡(盾耐久扣了, 后排没事)。</summary>
        [Fact] public void Spear_slips_through_the_gap_between_two_shields_but_not_through_a_shield()
        {
            var sim = Start(); var M = sim.Evil5Mortals.M;
            var sh = Units(sim, true, GuanxingPlan.Role.Shield); var rear = Units(sim, true, GuanxingPlan.Role.Spear); var sp = Units(sim, false, GuanxingPlan.Role.Spear);
            // 禁军面朝南(+Z, Yaw 0); 黑甲枪兵在南边面朝北
            Put(sim, sh[0].A, -.8f, Z0); Put(sim, sh[1].A, .8f, Z0);
            Put(sim, rear[0].A, 0, Z0 - 1.0f); Put(sim, rear[1].A, .8f, Z0 - 1.0f);
            Put(sim, sp[0].A, 0, Z0 + 2.2f, MathF.PI); Put(sim, sp[1].A, .8f, Z0 + 2.2f, MathF.PI);
            float hpGap = rear[0].A.Hp, hpBehind = rear[1].A.Hp, guard = sh[1].S.Guard;
            int slips = sim.WsGapSlips;
            Assert.True(sim.MortalWeaponStrike(M, sp[0], rear[0].A, GxTune.SpearDmg));
            Assert.True(sim.MortalWeaponStrike(M, sp[1], rear[1].A, GxTune.SpearDmg));
            _out.WriteLine($"gap target hp {hpGap}->{rear[0].A.Hp}, behind-shield target hp {hpBehind}->{rear[1].A.Hp}, shield guard {guard}->{sh[1].S.Guard}, slips {sim.WsGapSlips - slips}");
            Assert.True(rear[0].A.Hp < hpGap, "对准缝的枪应当刺中后排");
            Assert.Equal(hpBehind, rear[1].A.Hp);
            Assert.True(sh[1].S.Guard < guard, "对准盾面的枪应当扎在盾上");
            Assert.True(sim.WsGapSlips > slips, "应记一次穿缝");

            // 箭同理: 从缝里过去的射中后排, 射向盾面的被挡
            Put(sim, rear[0].A, 0, Z0 - 1.0f); Put(sim, rear[1].A, .8f, Z0 - 1.0f); Put(sim, sh[1].A, .8f, Z0);
            float g2 = sh[1].S.Guard;
            Assert.True(sim.MortalShotHit(M, new GxShot { Pos = new Vec3(0, rear[0].A.Chest.Y, Z0 + 1.5f), Vel = new Vec3(0, 0, -46), Dmg = GxTune.ArrowDmg, Src = sp[0].A, Team = Team.Player }, new Vec3(0, rear[0].A.Chest.Y, Z0 - 1.5f)));
            Assert.True(sim.MortalShotHit(M, new GxShot { Pos = new Vec3(.8f, rear[1].A.Chest.Y, Z0 + 1.5f), Vel = new Vec3(0, 0, -46), Dmg = GxTune.ArrowDmg, Src = sp[0].A, Team = Team.Player }, new Vec3(.8f, rear[1].A.Chest.Y, Z0 - 1.5f)));
            Assert.True(rear[0].A.Hp < rear[0].A.MaxHp, "从缝里过去的箭射中后排");
            Assert.Equal(rear[1].A.MaxHp, rear[1].A.Hp);
            Assert.True(sh[1].S.Guard < g2, "射向盾面的箭被挡");
            // 从盾的上方过去(高过盾板)的箭照常射中后排的头
            float top = sh[1].A.Pos.Y + WeaponShapes.Shield.CenterUp + WeaponShapes.Shield.Height * .5f + .08f;
            Assert.True(sim.MortalShotHit(M, new GxShot { Pos = new Vec3(.8f, top, Z0 + 1.5f), Vel = new Vec3(0, 0, -46), Dmg = GxTune.ArrowDmg, Src = sp[0].A, Team = Team.Player }, new Vec3(.8f, top, Z0 - 1.5f)));
            Assert.True(sh[1].A.Hp < sh[1].A.MaxHp || rear[1].A.Hp < rear[1].A.MaxHp, "高过盾板的箭射中人");
        }

        /// <summary>默认间距(Tuning.BODY.ShieldRowSp)的盾墙: 从正面随机刺向阵中的人, 多数扎在盾上, 少数穿缝(实测比例写进设定文档)。</summary>
        [Fact] public void Default_shield_row_blocks_most_spears_from_the_front()
        {
            var sim = Start(); var M = sim.Evil5Mortals.M; var rng = new Random(3);
            var sh = Units(sim, true, GuanxingPlan.Role.Shield).Take(9).ToList(); var rear = Units(sim, true, GuanxingPlan.Role.Spear).Take(9).ToList();
            var atk = Units(sim, false, GuanxingPlan.Role.Spear)[0]; float sp = sim.T.BODY.ShieldRowSp;
            int blocked = 0, hit = 0, slip = 0, rearHit = 0, miss = 0, n = 400;
            for (int k = 0; k < n; k++)
            {
                for (int i = 0; i < 9; i++) { Put(sim, sh[i].A, (i - 4) * sp, Z0); Put(sim, rear[i].A, (i - 4) * sp, Z0 - 1.1f); }
                float ax = (float)(rng.NextDouble() * 6 - 3); Put(sim, atk.A, ax, Z0 + 1.9f + (float)rng.NextDouble() * .5f, MathF.PI);
                var pool = sh.Concat(rear).Where(u => u.A.Chest.DistanceTo(atk.A.Chest) < 3.4f).ToList(); if (pool.Count == 0) { k--; continue; }
                var tg = pool[rng.Next(pool.Count)].A;
                int b0 = sim.WsPlateBlocks, h0 = sim.WsBodyHits, s0 = sim.WsGapSlips, m0 = sim.WsMisses;
                var hp = rear.Select(u => u.A.Hp).ToArray();
                sim.MortalWeaponStrike(M, atk, tg, GxTune.SpearDmg);
                blocked += sim.WsPlateBlocks - b0; hit += sim.WsBodyHits - h0; slip += sim.WsGapSlips - s0; miss += sim.WsMisses - m0;
                for (int i = 0; i < 9; i++) if (rear[i].A.Hp < hp[i]) rearHit++;
            }
            string msg = $"shield row spacing {sp} m, plate width {WeaponShapes.Shield.Width} m: {n} spear thrusts → blocked {blocked} ({blocked * 100f / n:0}%), body hits {hit} ({hit * 100f / n:0}%; slipped past a shield edge {slip}, reached the rear rank {rearHit}), missed {miss}";
            _out.WriteLine(msg); System.IO.File.WriteAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "shield_row_spears.txt"), msg);
            Assert.True(blocked > n * .5f, msg);
            Assert.True(slip > n * .03f, msg);

            // 箭(30 米外平射, 按弓手的散布)射向盾墙: 只记比例
            int ab = 0, ah = 0, an = 300; var arch = Units(sim, false, GuanxingPlan.Role.Spear)[1].A;
            for (int k = 0; k < an; k++)
            {
                for (int i = 0; i < 9; i++) { Put(sim, sh[i].A, (i - 4) * sp, Z0); Put(sim, rear[i].A, (i - 4) * sp, Z0 - 1.1f); }
                var tg = (k % 2 == 0 ? sh : rear)[rng.Next(9)].A; float spr = GxTune.ArrowSpread;
                var from = new Vec3((float)(rng.NextDouble() * 8 - 4), tg.Chest.Y + .35f, Z0 + 30f);
                var aim = tg.Chest + new Vec3((float)(rng.NextDouble() * 2 - 1) * spr, (float)(rng.NextDouble() * 2 - 1) * spr * .6f, 0);
                var v = (aim - from).Normalized() * GxTune.ArrowSpeed; var s = new GxShot { Pos = from, Vel = v, Dmg = GxTune.ArrowDmg, Src = arch, Team = Team.Player };
                int b0 = sim.WsPlateBlocks, h0 = sim.WsBodyHits;
                for (int f = 0; f < 60 && !sim.MortalShotHit(M, s, s.Pos + s.Vel / 60f); f++) s.Pos += s.Vel / 60f;
                ab += sim.WsPlateBlocks - b0; ah += sim.WsBodyHits - h0;
            }
            string am = $"arrows at the row (half aimed at shield bearers, half at the rear rank): {an} → blocked {ab} ({ab * 100f / an:0}%), hit {ah} ({ah * 100f / an:0}%), flew past {an - ab - ah}";
            _out.WriteLine(am); System.IO.File.AppendAllText(System.IO.Path.Combine(System.IO.Path.GetTempPath(), "shield_row_spears.txt"), "\n" + am);
            Assert.True(ab > 0 && ah > 0, am);
        }

        /// <summary>修士近身斩砍在凡人盾上: 盾耐久扣、持盾者只吃盾后的一点; 盾后面的人这一斩砍不到。</summary>
        [Fact] public void Cultivator_slash_is_stopped_by_a_mortal_shield()
        {
            var sim = Start(); var P = sim.Player;
            var sh = Units(sim, true, GuanxingPlan.Role.Shield)[0]; var behind = Units(sim, true, GuanxingPlan.Role.Spear)[0].A;
            Put(sim, sh.A, 0, Z0); Put(sim, behind, 0, Z0 - 1.0f); Put(sim, P, 0, Z0 + 1.3f, MathF.PI);
            P.Loadout.Guard = true; P.SlashTgt = sh.A; P.SlashDir = (sh.A.Chest - P.Chest).Normalized();
            float g0 = sh.S.Guard, hp0 = sh.A.Hp, hb = behind.Hp; int b0 = sim.WsPlateBlocks;
            int hits = sim.MeleeResolve(P);
            _out.WriteLine($"hits {hits}, guard {g0}->{sh.S.Guard}, holder hp {hp0}->{sh.A.Hp}, behind hp {hb}->{behind.Hp}");
            Assert.True(sim.WsPlateBlocks > b0, "近身斩应当砍在盾上");
            Assert.True(sh.S.Guard < g0);
            Assert.Equal(hb, behind.Hp);
            // 从侧后方(挥剑从他背后那一侧扫过来, 盾板朝着别处)砍: 照常砍中
            Put(sim, sh.A, 0, Z0); Put(sim, P, -1.3f, Z0, MathF.PI / 2); P.SlashTgt = sh.A; float hp1 = sh.A.Hp;
            sim.MeleeResolve(P);
            Assert.True(sh.A.Hp < hp1 - 1, "侧面砍中持盾者");
        }
    }
}
