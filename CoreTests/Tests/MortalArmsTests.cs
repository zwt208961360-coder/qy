using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 凡人兵器(Sim.MortalArms.cs; 策划 2026-12-06): 兵器是独立物件带耐久、盾挡修士的飞剑各关通用并扣耐久、刀枪弓用坏后的换手、
    /// 凡人的刀打修士走伤害钩子(禅定罩 / 护体罡气照常挡)、追踪的飞剑把盾当障碍绕去打侧面。皇城的凡人兵与皇城测试共用串行组。
    /// </summary>
    [Collection("Evil5Serial")]
    public class MortalArmsTests
    {
        readonly ITestOutputHelper _out;
        public MortalArmsTests(ITestOutputHelper o) { _out = o; }
        const float Dt = 1f / 60, Z0 = 125f;

        // ---------- 皇城的空地(同 BodyCollisionTests) ----------
        static Sim City(int seed = 5)
        {
            var sim = Evil5BalanceTests.Make(seed); sim.StartFight(Sim.Evil5Kind); sim.Ready = 0; sim.Evil5.NextShockT = 1e9f;
            foreach (var a in sim.Actors) a.Gone = true;
            return sim;
        }
        static void Put(Sim sim, Actor a, float x, float z, float yaw = 0)
        {
            a.Gone = false; a.Dead = false; a.Pos = new Vec3(x, sim.FloorAt(x, z), z); a.Vel = Vec3.Zero; a.Kb = Vec3.Zero; a.Fly = false; a.OnGround = true; a.Yaw = yaw; a.Stagger = 0; a.Invuln = 0; a.Hp = a.MaxHp; sim.UpdateBoxes(a);
            var u = sim.MortalOf(a); if (u != null) u.S.Act = GxAct.Idle;
            sim.BodyGridInvalidate();
        }
        static List<MortalUnit> Units(Sim sim, bool def, GuanxingPlan.Role r) => sim.Evil5Mortals.M.Units.Where(u => u.Def == def && u.S.Role == r && u.Group != 7).ToList();

        // ================= 数值: 同一种兵器各关一致 =================
        [Fact]
        public void Same_weapon_kind_has_the_same_numbers_in_every_level()
        {
            var seen = new Dictionary<ArmKind, ArmDef>(); Sim cur = null;
            void Check(string lv, IEnumerable<Actor> men)
            {
                int n = 0;
                foreach (var A in men)
                    foreach (var a in new[] { A.MainArm, A.OffArm, A.SideArm })
                    {
                        if (a == null) continue; n++;
                        Assert.Same(MortalArms.Of(a.Kind), a.Def);      // 同一张表里的同一个对象
                        if (seen.TryGetValue(a.Kind, out var d)) Assert.Same(d, a.Def); else seen[a.Kind] = a.Def;
                        Assert.Equal(a.Def.Dur, a.Dur); Assert.Same(A, a.Holder); Assert.Contains(a, cur.Arms);
                    }
                _out.WriteLine($"{lv}: {n} arms");
                Assert.True(n > 0, lv + " 没有发兵器");
            }
            var gx = GuanxingTests.NewSim(3); gx.StartFight(Sim.GxKind); cur = gx;
            Check("观星楼", gx.Gx.Soldiers.Select(s => s.A).Concat(gx.Gx.Allies.Select(s => s.A)));
            var city = Evil5BalanceTests.Make(3); city.StartFight(Sim.Evil5Kind); cur = city;
            Check("皇城", city.Evil5Mortals.M.Units.Select(u => u.A));
            // 兵种 → 兵器(两关一样)
            foreach (var s in gx.Gx.Soldiers)
            {
                var A = s.A;
                switch (s.Role)
                {
                    case GuanxingPlan.Role.Shield: Assert.Equal(ArmKind.Saber, A.MainArm.Kind); Assert.Equal(ArmKind.Shield, A.OffArm.Kind); break;
                    case GuanxingPlan.Role.Spear: Assert.Equal(ArmKind.Spear, A.MainArm.Kind); Assert.Equal(ArmKind.Knife, A.SideArm.Kind); break;
                    case GuanxingPlan.Role.Cavalry: Assert.Equal(ArmKind.Lance, A.MainArm.Kind); Assert.Equal(ArmKind.Saber, A.SideArm.Kind); break;
                    default: Assert.Equal(ArmKind.Bow, A.MainArm.Kind); Assert.Equal(ArmKind.Knife, A.SideArm.Kind); break;
                }
            }
            // 旧名字转到兵器表上
            Assert.Equal(MortalArms.Bow.Dmg, GxTune.ArrowDmg); Assert.Equal(MortalArms.Spear.Dmg, GxTune.SpearDmg); Assert.Equal(MortalArms.Saber.Dmg, GxTune.ShieldDmg);
            Assert.Equal(MortalArms.Knife.Dmg, GxTune.SwordDmg); Assert.Equal(MortalArms.Lance.Dmg, GxTune.CavDmg); Assert.Equal(MortalArms.Shield.Dur, GxTune.ShieldGuard);
            Assert.Equal(MortalArms.Shield.BlockK, GxTune.ShieldBlockK); Assert.Equal(MortalArms.Shield.BreakDmg, GxTune.ShieldBreakDmg);
        }

        // ================= 盾挡修士的剑: 扣耐久, 碎了不再挡 =================
        [Fact]
        public void Shield_loses_durability_when_blocking_and_stops_blocking_once_broken()
        {
            var sim = City(); var sh = Units(sim, true, GuanxingPlan.Role.Shield)[0]; var A = sh.A;
            Put(sim, A, 0, Z0);      // 面朝 +Z
            var shield = A.OffArm; Assert.NotNull(shield); float dur0 = shield.Dur;
            Vec3 front = A.Pos + new Vec3(0, 1, 6);
            float hp = A.Hp; sim.HurtActor(A, 20, front);
            _out.WriteLine($"frontal 20: hp -{hp - A.Hp:0.0}, shield {dur0} → {shield.Dur}");
            Assert.Equal(20 * MortalArms.Shield.BlockK, hp - A.Hp, 2);
            Assert.Equal(dur0 - 20, shield.Dur, 2);
            A.Invuln = 0; sim.HurtActor(A, 20, front); A.Invuln = 0; A.Stagger = 0;
            Assert.False(shield.Broken); Assert.Equal(dur0 - 40, shield.Dur, 2);
            sim.HurtActor(A, 20, front);      // 55 − 60 < 0: 盾碎
            Assert.True(shield.Broken); Assert.Null(A.OffArm); Assert.Null(shield.Holder);
            Assert.Equal(1, sim.ArmsBroken[(int)ArmKind.Shield]);
            Assert.Equal(0, sh.S.Guard);
            Assert.Equal(ArmKind.Saber, A.MainArm.Kind);      // 成了只拿腰刀的步卒
            Assert.False(sim.ShieldPlateOf(A, out _, out _, out _));
            A.Invuln = 0; A.Stagger = 0; hp = A.Hp; sim.HurtActor(A, 10, front);
            Assert.Equal(10, hp - A.Hp, 2);      // 碎了: 正面也不挡

            // 一击 ≥ BreakDmg: 直接碎, 漏一半
            var B = Units(sim, true, GuanxingPlan.Role.Shield)[1].A; Put(sim, B, 4, Z0); hp = B.Hp;
            sim.HurtActor(B, 40, B.Pos + new Vec3(0, 1, 6));
            Assert.Null(B.OffArm); Assert.Equal(20, hp - B.Hp, 2);
        }

        /// <summary>真的飞剑: 太近绕不开, 正面撞在盾上 → 盾扣耐久(不是人挨整下); 盾碎之后再撞就打在人身上。各关同一条(空场里给一个人挂盾)。</summary>
        [Fact]
        public void Flying_sword_too_close_to_go_around_hits_the_shield_and_wears_it()
        {
            var (sim, p, e) = Field(new Vec3(0, 0, 3.2f)); var shield = e.OffArm; float dur0 = shield.Dur, hp0 = e.Hp + e.Qi;
            var w = Fire(sim, p, e); Track(sim, w, e, 3);
            _out.WriteLine(LastPath); _out.WriteLine($"plate blocks {sim.FlyPlateBlocks}, detours {sim.ShieldDetours}, shield {dur0:0.0} → {shield.Dur:0.0}, hp+qi -{hp0 - e.Hp - e.Qi:0.00}");
            Assert.Equal(1, sim.FlyPlateBlocks); Assert.True(shield.Dur < dur0, "盾扣了耐久");
            float full = w.Dmg;      // 出手时的伤害(未除受击者 pow)
            Assert.True(hp0 - e.Hp - e.Qi < full * .5f, "人只挨了漏过盾的一点");
            // 盾碎后: 再来一剑, 打在人身上
            sim.ArmBreak(e, shield, e.Chest, true); Assert.Null(e.OffArm);
            e.Invuln = 0; float q1 = e.QiHitT; int pb = sim.FlyPlateBlocks;
            w = Fire(sim, p, e); Track(sim, w, e, 3);
            Assert.Equal(pb, sim.FlyPlateBlocks); Assert.NotEqual(q1, e.QiHitT);
        }

        // ================= 追踪的飞剑把盾当障碍 =================
        [Fact]
        public void Homing_sword_goes_around_the_shield_to_the_side_or_back()
        {
            var (sim, p, e) = Field(new Vec3(0, 0, 16)); float q0 = e.QiHitT; float dur0 = e.OffArm.Dur;
            var w = Fire(sim, p, e); var hitAt = Track(sim, w, e, 4);
            var face = new Vec3(MathF.Sin(e.Yaw), 0, MathF.Cos(e.Yaw)); var rel = hitAt - e.Pos; rel.Y = 0; float cos = face.Dot(rel.Normalized());
            float deg = MathF.Acos(MathUtil.Clamp(cos, -1, 1)) * 180 / MathF.PI;
            _out.WriteLine(LastPath); _out.WriteLine($"own shield: detours {sim.ShieldDetours}, plate {sim.FlyPlateBlocks}, hit {e.QiHitT != q0}, from {deg:0}° off his facing (cone {MathF.Acos(MortalArms.Shield.Cone) * 180 / MathF.PI:0}°), shield {dur0} → {e.OffArm?.Dur}");
            Assert.True(sim.ShieldDetours >= 1, "该绕");
            Assert.Equal(0, sim.FlyPlateBlocks);
            Assert.NotEqual(q0, e.QiHitT);      // 打中了人
            Assert.True(cos < MortalArms.Shield.Cone, "从盾的正面锥外(侧面 / 背面)打中: " + deg);
            Assert.Equal(dur0, e.OffArm.Dur);

            // 中间隔着别人的一面盾: 从旁边绕过去打后面的人
            var (sim2, p2, tgt) = Field(new Vec3(0, 0, 18), shield: false);
            var wall = H.Foe(sim2, 0, 10, .1f, Bare()); wall.OffArm = sim2.NewArm(MortalArms.Shield, wall); Pin(sim2, wall, new Vec3(0, 0, 10), MathF.PI);
            float qt = tgt.QiHitT, qw = wall.QiHitT; float wd = wall.OffArm.Dur;
            w = Fire(sim2, p2, tgt); Track(sim2, w, tgt, 4, wall);
            _out.WriteLine($"shield between: detours {sim2.ShieldDetours}, plate {sim2.FlyPlateBlocks}, target hit {tgt.QiHitT != qt}, blocker {wd} → {wall.OffArm?.Dur}");
            Assert.True(sim2.ShieldDetours >= 1); Assert.Equal(0, sim2.FlyPlateBlocks);
            Assert.NotEqual(qt, tgt.QiHitT); Assert.Equal(qw, wall.QiHitT);

            // 玩家手动御剑不绕(不走追踪)
            Assert.Equal(0, ManualDetours());
            int ManualDetours()
            {
                var (s3, p3, e3) = Field(new Vec3(0, 0, 16)); p3.Lock = null; p3.SwordCd = 0;
                Assert.True(s3.FireSword(p3, e3.Chest, null, null));      // 不锁人: 没有追踪目标
                for (int i = 0; i < 90; i++) { Pin(s3, e3, new Vec3(0, 0, 16), MathF.PI); s3.Step(Dt); }
                return s3.ShieldDetours;
            }
        }

        // ================= 刀枪弓用坏了 =================
        [Fact]
        public void Broken_spear_draws_the_side_knife_then_fists()
        {
            var sim = City(); var M = sim.Evil5Mortals.M;
            var sp = Units(sim, false, GuanxingPlan.Role.Spear)[0]; var A = sp.A; var foe = Units(sim, true, GuanxingPlan.Role.Spear)[0].A;
            Put(sim, A, 0, Z0 + 2f, MathF.PI); Put(sim, foe, 0, Z0);
            var spear = A.MainArm; spear.Dur = 1;
            float hp = foe.Hp; Assert.True(sim.MortalWeaponStrike(M, sp, foe, Sim.ArmDmg(Sim.ArmMelee(A))));
            _out.WriteLine($"spear hit {hp - foe.Hp:0.0}, now main {A.MainArm?.Def.Name}, side {A.SideArm?.Def.Name}");
            Assert.Equal(MortalArms.Spear.Dmg, hp - foe.Hp, 2);
            Assert.True(spear.Broken); Assert.Equal(ArmKind.Knife, A.MainArm.Kind); Assert.Null(A.SideArm);
            Assert.Equal(MortalArms.Knife.Dmg, Sim.ArmDmg(Sim.ArmMelee(A))); Assert.Equal(MortalArms.Knife.Reach, Sim.ArmReach(Sim.ArmMelee(A)));
            // 短刀也砍断 → 拳脚
            Put(sim, A, 0, Z0 + 1.4f, MathF.PI); Put(sim, foe, 0, Z0); A.MainArm.Dur = 1; hp = foe.Hp;
            Assert.True(sim.MortalWeaponStrike(M, sp, foe, Sim.ArmDmg(Sim.ArmMelee(A))));
            Assert.Equal(MortalArms.Knife.Dmg, hp - foe.Hp, 2);
            Assert.Null(A.MainArm); Assert.Null(Sim.ArmMelee(A));
            Assert.Equal(MortalArms.FistDmg, Sim.ArmDmg(null)); Assert.Equal(MortalArms.FistReach, Sim.ArmReach(null));
            Put(sim, A, 0, Z0 + 1.1f, MathF.PI); Put(sim, foe, 0, Z0); hp = foe.Hp; int ws = sim.WsBodyHits;
            Assert.True(sim.MortalWeaponStrike(M, sp, foe, Sim.ArmDmg(null)));
            Assert.Equal(ws + 1, sim.WsBodyHits); Assert.Equal(MortalArms.FistDmg, hp - foe.Hp, 2);      // 拳头够得着贴身的
            Assert.Equal(2, sim.Arms.Count(a => a.Broken));
        }

        [Fact]
        public void Blade_wears_more_on_a_shield_and_shield_soldier_without_shield_keeps_the_saber()
        {
            var sim = City(); var M = sim.Evil5Mortals.M;
            var sw = Units(sim, false, GuanxingPlan.Role.Shield)[0]; var A = sw.A; var foe = Units(sim, true, GuanxingPlan.Role.Shield)[0].A;
            Put(sim, A, 0, Z0 + 1.6f, MathF.PI); Put(sim, foe, 0, Z0);      // 盾对盾
            float d0 = A.MainArm.Dur, s0 = foe.OffArm.Dur;
            sim.MortalWeaponStrike(M, sw, foe, MortalArms.Saber.Dmg);
            _out.WriteLine($"saber on shield: saber {d0} → {A.MainArm.Dur}, shield {s0} → {foe.OffArm?.Dur}");
            Assert.Equal(d0 - MortalArms.Saber.WearPlate, A.MainArm.Dur, 2); Assert.Equal(s0 - MortalArms.Saber.Dmg, foe.OffArm.Dur, 2);
            // 腰刀断了: 盾兵没有备用 → 拳脚(盾还在手上)
            A.MainArm.Dur = .5f; sim.MortalWeaponStrike(M, sw, foe, MortalArms.Saber.Dmg);
            Assert.Null(A.MainArm); Assert.NotNull(A.OffArm); Assert.Equal(MortalArms.FistDmg, Sim.ArmDmg(Sim.ArmMelee(A)));
        }

        /// <summary>弓按射出的箭数掉耐久, 断了改拔短刀近战(观星楼门外, 同 GuanxingTests.Archers_shoot_and_hurt_the_hero)。</summary>
        [Fact]
        public void Broken_bow_switches_to_the_knife()
        {
            var sim = GuanxingTests.NewSim(5); sim.StartFight(Sim.GxKind); sim.Ready = 0;
            var P = sim.Player; P.Pos = new Vec3(0, 0, 80);
            foreach (var a in sim.Gx.Allies) a.A.Gone = true;
            foreach (var c in sim.Gx.Cadre) if (c.Team == Team.Player) c.Gone = true;
            var archers = sim.Gx.Soldiers.Where(s => s.A.MainArm?.Kind == ArmKind.Bow).ToList();
            foreach (var s in archers) s.A.MainArm.Dur = 2;
            for (int i = 0; i < 60 * 12; i++) { P.Pos = new Vec3(0, 0, 80); P.Vel = Vec3.Zero; sim.Step(Dt); }
            var broke = archers.Where(s => s.A.MainArm == null || s.A.MainArm.Kind != ArmKind.Bow).ToList();
            _out.WriteLine($"arrows {sim.Gx.M.Arrows}, bows broken {sim.ArmsBroken[(int)ArmKind.Bow]} ({broke.Count} archers now {string.Join(",", broke.Select(s => s.A.MainArm?.Def.Name ?? "拳").Distinct())})");
            Assert.True(sim.ArmsBroken[(int)ArmKind.Bow] > 0, "弓该射断");
            Assert.Equal(sim.ArmsBroken[(int)ArmKind.Bow], broke.Count);
            foreach (var s in broke)
            {   // 弓断后拔短刀; 合入观星楼随军高功 / 护法后门外也有人近身, 短刀可能接着砍断(→ 拳脚)或人倒下(兵器掉地), 那两种手里是空的
                Assert.False(Sim.ArmShoots(s.A));
                if (s.A.MainArm != null) Assert.Equal(ArmKind.Knife, s.A.MainArm.Kind);
                else Assert.True(s.A.Dead || sim.ArmsBroken[(int)ArmKind.Knife] > 0, "弓断后手里空了, 但人没倒、也没有刀断");
            }
            int shotsLeft = archers.Except(broke).Count(s => s.A.MainArm.Dur < 2);
            Assert.True(broke.Count + shotsLeft > 0);
        }

        // ================= 凡人的刀打修士: 走伤害钩子 =================
        [Fact]
        public void Mortal_blade_on_cultivator_is_stopped_by_chanding_and_gang_qi()
        {
            var sim = City(); var M = sim.Evil5Mortals.M; var P = sim.Player;
            var sp = Units(sim, true, GuanxingPlan.Role.Spear)[0]; var A = sp.A;
            Put(sim, P, 0, Z0); Put(sim, A, 0, Z0 + 2f, MathF.PI); P.ShieldUp = false;
            // 不挡时照常: 先扣护体真气
            float hp = P.Hp, qi = P.Qi; Assert.True(sim.MortalWeaponStrike(M, sp, P, MortalArms.Spear.Dmg));
            Assert.True(hp + qi - P.Hp - P.Qi > MortalArms.Spear.Dmg * .5f, "没挡: 掉了血/真气");
            Assert.Equal(0, P.Invuln);      // 凡人的刀箭不给受击无敌
            // 禅定罩
            var b = sim.Bubbles[0]; b.On = true; b.Owner = P; b.Team = P.Team; b.C = P.Chest; b.R = 3; b.Hp = b.MaxHp = 100; b.Life = b.Max = 10;
            P.Stagger = 0; hp = P.Hp; qi = P.Qi; float bh = b.Hp;
            sim.MortalWeaponStrike(M, sp, P, MortalArms.Spear.Dmg);
            _out.WriteLine($"chanding: bubble {bh} → {b.Hp}, hp {hp} → {P.Hp}, qi {qi} → {P.Qi}");
            Assert.True(b.Hp < bh, "禅定罩吃下了这一枪");
            Assert.Equal(hp, P.Hp, 3); Assert.Equal(qi, P.Qi, 3);
            sim.ClearBubbles();
            // 护体罡气
            P.Loadout.Gang = true; P.Ling = P.MaxLing; P.GangCd = 0; P.Stagger = 0; Assert.True(sim.SetGang(P, true));
            P.Invuln = 0; hp = P.Hp; qi = P.Qi; float l0 = P.Ling;
            sim.MortalWeaponStrike(M, sp, P, MortalArms.Spear.Dmg);
            _out.WriteLine($"gang: ling {l0:0.0} → {P.Ling:0.0}, hp {hp} → {P.Hp}, qi {qi} → {P.Qi}");
            Assert.Equal(hp, P.Hp, 3); Assert.Equal(qi, P.Qi, 3); Assert.True(P.Ling < l0, "罡气以法力代受");
        }

        // ================= 盾兵挡修士的剑: 观星楼和皇城都挡 =================
        [Fact]
        public void Shield_soldiers_block_cultivator_swords_in_guanxing_and_the_city()
        {
            var gx = GuanxingTests.NewSim(4); gx.StartFight(Sim.GxKind); gx.Ready = 0;
            Check("观星楼", gx, gx.Gx.Soldiers.First(x => x.Role == GuanxingPlan.Role.Shield && x.Floor == 0).A);
            var city = City(); var A = Units(city, true, GuanxingPlan.Role.Shield)[0].A; Put(city, A, 0, Z0);
            Check("皇城", city, A);
            void Check(string lv, Sim sim, Actor S)
            {
                S.Yaw = 0; S.Stagger = 0; S.Invuln = 0; float hp = S.Hp, d0 = S.OffArm.Dur;
                sim.HurtActor(S, 15, S.Pos + new Vec3(0, 1, 5));
                float front = hp - S.Hp; S.Invuln = 0; S.Stagger = 0; hp = S.Hp;
                sim.HurtActor(S, 10, S.Pos + new Vec3(0, 1, -5));
                float back = hp - S.Hp;
                _out.WriteLine($"{lv}: front 15 → -{front:0.00} (shield {d0} → {S.OffArm.Dur}), back 10 → -{back:0.00}");
                Assert.True(front < 3f, lv + " 正面挡"); Assert.Equal(d0 - 15, S.OffArm.Dur, 2);
                Assert.True(back > 9f, lv + " 背后不挡");
            }
        }

        // ---------- 空场: 主角在原点, 一个面朝主角、挂着盾的靶子 ----------
        static Loadout Bare() => new Loadout { Swords = 0, Jade = false, Blink = false, Wave = false, Guard = false, Qi = false, Mist = false, Palm = false, Pofog = 0 };
        static (Sim sim, Actor p, Actor e) Field(Vec3 at, bool shield = true)
        {
            var (sim, p, _) = H.World(1); p.Pos = Vec3.Zero; p.Hp = p.MaxHp = 9999; p.Ling = p.MaxLing = 9999; sim.Assist = true; sim.UpdateBoxes(p); p.Input.CamPos = p.Chest;
            var e = H.Foe(sim, at.X, at.Z, .1f, Bare()); e.Ai.DefP = 0; e.Hp = e.MaxHp = 1e5f;
            if (shield) e.OffArm = sim.NewArm(MortalArms.Shield, e);
            Pin(sim, e, at, MathF.PI);      // 面朝主角(−Z)
            return (sim, p, e);
        }
        static void Pin(Sim sim, Actor e, Vec3 at, float yaw)
        {
            if (e.Dead || e.Gone) return;
            e.Pos = at; e.Vel = Vec3.Zero; e.Mv = Vec3.Zero; e.Ling = 0; e.Yaw = yaw; e.Stagger = 0; e.Fly = false; e.OnGround = true; e.Vy = 0; sim.UpdateBoxes(e);
        }
        static Weapon Fire(Sim sim, Actor p, Actor e)
        {
            p.Lock = e; p.SwordCd = 0; p.Stagger = 0;
            var before = p.Swords.Where(x => x.State == WState.Fly).ToList();
            Assert.True(sim.FireSword(p, e.Chest, e, null));
            return p.Swords.First(x => x.State == WState.Fly && !before.Contains(x));
        }
        /// <summary>上一次 Track 的剑路(每 4 帧: 位置 / 剩余追踪 / 是否在绕 / 绕行点), 打在测试输出里方便看。</summary>
        static string LastPath;
        /// <summary>跟到剑不再飞; 返回剑最后所在的位置(命中处)。</summary>
        static Vec3 Track(Sim sim, Weapon w, Actor e, float maxT, Actor also = null)
        {
            var at = e.Pos; var at2 = also?.Pos ?? Vec3.Zero; Vec3 last = w.Pos; float t = 0;
            var sb = new System.Text.StringBuilder(); int f = 0;
            while (t < maxT && w.State == WState.Fly) { Pin(sim, e, at, MathF.PI); if (also != null) Pin(sim, also, at2, MathF.PI); last = w.Pos; sim.Step(Dt); t += Dt; if (f++ % 4 == 0) sb.Append($" ({w.Pos.X:0.0},{w.Pos.Z:0.0} h{w.HomeT:0.0} b{(w.ShBl ? 1 : 0)} p{w.ShP.X:0.0},{w.ShP.Z:0.0})"); }
            LastPath = sb + $"\nt={t:0.00} state={w.State} life={w.Life:0.0} pos={w.Pos} e={e.Chest} mode={sim.Mode}";
            return last;
        }
    }
}
