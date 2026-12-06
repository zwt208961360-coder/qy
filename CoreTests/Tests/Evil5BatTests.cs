using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using Xunit;
using Xunit.Abstractions;

namespace Qingyun.Core.Tests
{
    /// <summary>皇城 · 雾都母舰的血蝠群(Sim.Evil5.Bats.cs): 大阵在时不出蝠; 破阵后从母舰出舰、只扑正道修士(穿过凡人兵)、能被打掉、同时在场有上限、散了及时清掉; 步进耗时不明显变差。</summary>
    [Collection("Evil5Serial")]
    public class Evil5BatTests
    {
        readonly ITestOutputHelper _out;
        public Evil5BatTests(ITestOutputHelper o) { _out = o; }

        static Sim Start(int seed = 11) { var sim = Evil5BalanceTests.Make(seed); sim.StartFight(Sim.Evil5Kind); sim.Ready = 0; return sim; }
        static void RunFight(Sim sim, float sec) { float t1 = sim.FightT + sec; for (int i = 0; i < 30 * 60 * 10 && sim.FightT < t1; i++) sim.Step(1 / 30f); }
        static void BreakEyes(Sim sim) { foreach (var e in sim.Evil5.Eyes) sim.DamageStructure(e, e.Hp + 10, sim.Player); RunFight(sim, .1f); }
        static IEnumerable<Actor> Swarms(Sim sim) => sim.Actors.Where(a => a.Kind == E5Bat.Kind && !a.Gone);

        [Fact] public void Ship_hangs_above_the_dome_out_of_reach()
        {
            Assert.True(E5Bat.SHIP.Y > CityPlan.DomeH + 20, "ship below dome top");
            Assert.True(E5Bat.SHIP.Y > E5Sky.HIT_H * 2, "ship within reach");
            Assert.True(CityPlan.InDome(new Vec3(E5Bat.SHIP.X, 0, E5Bat.SHIP.Z)), "ship not over the imperial city");      // 浮在皇城上(水平投影在罩内)
        }

        [Fact] public void No_bats_while_the_dome_stands()
        {
            var sim = Start(); sim.T.God = true; RunFight(sim, 30);
            Assert.True(sim.Evil5.DomeOn);
            Assert.Equal(0, sim.E5Bats.Launched); Assert.Empty(Swarms(sim));
        }

        [Fact] public void Dome_fall_releases_swarms_from_the_ship_with_the_xuefu_bat_spec()
        {
            var sim = Start(); sim.T.God = true; BreakEyes(sim);
            Assert.False(sim.Evil5.DomeOn);
            var sw = Swarms(sim).ToList(); Assert.Equal(E5Bat.FIRST_N, sw.Count); Assert.Equal(E5Bat.FIRST_N, sim.E5Bats.Launched);
            var F = sim.T.FABAO["xuefu"]; float blood = sim.T.REALMS[E5Bat.REALM].Hp * F.Pay / F.Count;
            Assert.Equal(blood, sim.E5BatBlood, 3); Assert.Equal(blood * F.Dmg / sim.T.REALMS[E5Bat.REALM].Dk, sim.E5BatDmg, 3);
            foreach (var a in sw)
            {
                Assert.True(a.Pos.DistanceTo(E5Bat.SHIP) < 15, "swarm not from the ship: " + a.Pos);
                Assert.Equal(Team.Player, a.Team); Assert.Equal(E5Bat.REALM, a.Realm); Assert.Equal(0, a.MaxQi);
                Assert.Equal(E5Bat.BATS * blood, a.MaxHp, 3);
            }
            // 扑下来: 盯的都是正道修士, 咬到了人
            int bad = 0;
            for (int i = 0; i < 30 * 25; i++) { sim.Step(1 / 30f); foreach (var s in sim.E5Bats.Swarms) if (!s.Done && s.Tgt != null && !Sim.E5BatFoe(s.Tgt)) bad++; }
            Assert.Equal(0, bad);
            _out.WriteLine($"25s after dome fall: launched {sim.E5Bats.Launched}, out {sim.E5Bats.BatsOut}, bites {sim.E5Bats.Bites} ({sim.E5Bats.BiteDmg:0} dmg), blocked {sim.E5Bats.Blocked}, shot {sim.E5Bats.BatsShot}, killed {sim.E5Bats.Killed}");
            Assert.True(sim.E5Bats.BatsOut > 0, "no bats released");
            Assert.True(sim.E5Bats.Bites + sim.E5Bats.Blocked > 0, "bats never reached a cultivator");      // 咬中或被举盾挡下(挡也耗对方法力)
        }

        static Weapon FireBat(Sim sim, Actor owner, Vec3 from, Vec3 to)
        {
            var d = (to - from).Normalized();
            var w = new Weapon { Owner = owner, Team = owner.Team, Kind = WeaponKind.Sword, State = WState.Fly, Pos = from, Dir = d, Speed = 40, Life = 200, R = .3f, Hl = .3f, Dmg = sim.E5BatDmg, Bat = true, Name = Sim.XuefuName, MaxDur = float.PositiveInfinity, Dur = 1 };
            sim.Weapons.Add(w); owner.Bats.Add(w); return w;
        }

        [Fact] public void Ship_bats_pass_mortal_soldiers_and_bite_cultivators()
        {
            var sim = Start(); sim.T.God = true; BreakEyes(sim);
            var owner = Swarms(sim).First();
            // 凡人兵: 穿过去, 不掉血
            var m = sim.Actors.First(a => a.Team == Team.Enemy && Sim.IsMortalSoldier(a) && !a.Dead);
            var p = new Vec3(-118, 0, 196); m.Pos = new Vec3(p.X, sim.FloorAt(p.X, p.Z), p.Z); m.Vel = Vec3.Zero; sim.UpdateBoxes(m); m.ShieldUp = false;
            float hp0 = m.Hp; var w = FireBat(sim, owner, m.Chest + new Vec3(4, 0, 0), m.Chest - new Vec3(4, 0, 0));
            for (int i = 0; i < 9; i++) { sim.Step(1 / 60f); m.Pos = new Vec3(p.X, sim.FloorAt(p.X, p.Z), p.Z); sim.UpdateBoxes(m); }
            Assert.Equal(hp0, m.Hp); Assert.True(w.Hit.Contains(m), "bat never reached the soldier");
            // 正道修士: 咬中(掉血或被举盾挡下)
            var c = sim.Actors.First(a => Sim.E5BatFoe(a) && a.Realm == 1);
            var q = new Vec3(118, 0, 196); c.Pos = new Vec3(q.X, sim.FloorAt(q.X, q.Z) + 6, q.Z); c.Vel = Vec3.Zero; c.Fly = true; c.OnGround = false; c.Invuln = 0; sim.UpdateBoxes(c);
            float pool0 = c.Hp + c.Qi; int blk0 = c.NBlock; int bites0 = sim.E5Bats.Bites;
            FireBat(sim, owner, c.Chest + new Vec3(4, 0, 0), c.Chest - new Vec3(4, 0, 0));
            for (int i = 0; i < 9; i++) sim.Step(1 / 60f);
            Assert.True(c.Hp + c.Qi < pool0 - .5f || c.NBlock > blk0, "bat did not engage the cultivator");
        }

        [Fact] public void Swarms_are_shot_down_by_bats_lost_and_cleared()
        {
            var sim = Start(); sim.T.God = true; BreakEyes(sim);
            var s = sim.E5Bats.Swarms[0]; var A = s.A; float blood = sim.E5BatBlood;
            int n0 = s.Left; Assert.Equal(E5Bat.BATS, n0);
            Assert.False(sim.HurtActor(A, blood * 3, A.Chest));      // 伤害由血蝠群自己结算(不走护体真气 / 无敌)
            sim.HurtActor(A, blood * 2, A.Chest);                    // 没有受击无敌: 紧接着再挨一下也算
            Assert.Equal(n0 - 5, s.Left); Assert.Equal(5, sim.E5Bats.BatsShot); Assert.Equal(0f, A.Invuln);
            sim.HurtActor(A, 999, A.Chest);
            Assert.True(s.Done && A.Gone && A.Dead); Assert.Equal(1, sim.E5Bats.Killed);
            RunFight(sim, 3f);
            Assert.DoesNotContain(A, sim.Actors);      // 散了(放出去的蝙蝠也飞完了)就从场上清掉
            // 正道修士的 AI 自己会打蝠群(同一套选目标): 一阵之后有蝙蝠被打死
            RunFight(sim, 40f);
            _out.WriteLine($"40s: launched {sim.E5Bats.Launched} killed {sim.E5Bats.Killed} spent {sim.E5Bats.Spent} shotBats {sim.E5Bats.BatsShot} out {sim.E5Bats.BatsOut} bites {sim.E5Bats.Bites}");
            Assert.True(sim.E5Bats.BatsShot > 5, "defenders never shot at the swarms");
        }

        [Fact] public void Live_swarms_are_capped_and_release_stops()
        {
            var sim = Start(23); sim.T.God = true; BreakEyes(sim);
            var B = sim.E5Bats; float t0 = B.StartT; int maxAlive = 0, stale = 0; var doneAt = new Dictionary<Actor, float>();
            int maxLaunch = E5Bat.FIRST_N + E5Bat.WAVE_N * (int)(E5Bat.RELEASE_T / E5Bat.GAP);
            for (int i = 0; i < 30 * 200 && sim.Mode == GameMode.Fight && !sim.EvilFailed; i++)
            {
                sim.Step(1 / 30f);
                maxAlive = Math.Max(maxAlive, B.Alive);
                Assert.True(sim.Actors.Count(a => a.Kind == E5Bat.Kind && !a.Gone) <= E5Bat.LIVE_CAP);
                foreach (var s in B.Swarms) if (s.Done && !doneAt.ContainsKey(s.A)) doneAt[s.A] = sim.Time;
                foreach (var kv in doneAt) if (sim.Time - kv.Value > 6f && sim.Actors.Contains(kv.Key)) stale++;
                if (sim.Time - t0 > E5Bat.RELEASE_T + 1) Assert.True(B.Launched <= maxLaunch, "launched after release window");
            }
            _out.WriteLine($"fight t={sim.FightT:0} launched {B.Launched} (max {maxLaunch}) maxAlive {maxAlive} killed {B.Killed} spent {B.Spent} expired {B.Expired} bites {B.Bites} dmg {B.BiteDmg:0}");
            Assert.True(maxAlive <= E5Bat.LIVE_CAP); Assert.True(maxAlive >= E5Bat.FIRST_N);
            Assert.True(B.Launched <= maxLaunch); Assert.True(B.Launched > E5Bat.FIRST_N, "no later waves");
            Assert.Equal(0, stale);
        }

        // ================= 第二批起直扑阵法核心(策划 2026-12-06) =================
        static void RunUntil(Sim sim, Func<bool> done, float maxSec) { float t1 = sim.FightT + maxSec; for (int i = 0; i < 30 * 60 * 20 && sim.FightT < t1 && !done() && sim.Mode == GameMode.Fight; i++) sim.Step(1 / 30f); }

        [Fact] public void Later_waves_dive_at_the_core_through_the_standing_hall_and_one_unopposed_batch_breaks_it()
        {
            int gm = E5Bat.GUARD_MAX; E5Bat.GUARD_MAX = 0;      // 没人拦(正道不回防)
            try
            {
                var sim = Start(); sim.T.God = true; var E = sim.Evil5; var B = sim.E5Bats; bool won = false; sim.OnFightWon = () => won = true;
                B.TroopsOff = true;      // 只看血蝠(兵马另测)
                foreach (var g in E.CoreGuard) sim.KillActor(g);      // 殿中守坛小队也不在
                int k = 0;
                foreach (var a in sim.Actors.Where(x => x.Team == Team.Enemy && x.Realm > 0 && !Sim.IsMortalSoldier(x)).ToList())
                {   // 没有正道修士拦路: 都挪到外城东南角定住(杀光会直接判胜)
                    float x = 60 + (k % 8) * 6, z = 200 + (k / 8) * 6; k++;
                    a.Pos = new Vec3(x, sim.FloorAt(x, z), z); a.Fly = false; a.OnGround = true; a.Vel = Vec3.Zero; a.RootT = 1e6f; sim.UpdateBoxes(a);
                }
                BreakEyes(sim);
                Assert.All(B.Swarms, s => Assert.False(s.ToCore));      // 第一批: 扑人
                RunUntil(sim, () => B.CoreLaunched > 0, E5Bat.GAP + 2);
                var core = B.Swarms.Where(s => s.ToCore).ToList(); Assert.Equal(E5Bat.WAVE_N, core.Count);      // 第二批: 扑核心
                B.NextT = 1e9f;      // 只看这一批
                float hp0 = E.Core.Hp; bool hallUp = true;
                RunUntil(sim, () => { hallUp &= !E.HallDown; return core.All(s => s.Done) || E.CoreDown; }, 45);
                _out.WriteLine($"one batch unopposed ({E5Bat.WAVE_N} swarms = {E5Bat.WAVE_N * E5Bat.BATS} bats): core {hp0:0} -> {E.Core.Hp:0}, bats in {B.CoreBats} (x {sim.E5BatCoreBite:0} = {B.CoreBats * sim.E5BatCoreBite:0}), hall down {E.HallDown}, won {won | E.Won}");
                Assert.True(hallUp, "hall fell before the core");      // 殿立着, 蝙蝠从门窗钻进去
                Assert.Equal(sim.E5BatDmg * Sim.StructDmgK, sim.E5BatCoreBite, 3);      // 一只啃多少 = 一只血蝠打建筑的通用算法(筑基拆建筑倍率 1)
                Assert.True(E.CoreDown && (won | E.Won), "one unopposed batch did not break the core");      // 第二批 15 群 375 只, 没人拦一批就够(老版 5 群要两批)
                Assert.InRange(B.CoreBats * sim.E5BatCoreBite, hp0, hp0 + E5Bat.BATS * sim.E5BatCoreBite);      // 按只数算: 最后一口多出不到一群
            }
            finally { E5Bat.GUARD_MAX = gm; }
        }

        [Fact] public void Defenders_send_the_nearest_free_cultivators_to_intercept_then_go_back()
        {
            var sim = Start(5013); sim.T.God = true; var E = sim.Evil5; var B = sim.E5Bats;
            B.TroopsOff = true;      // 只看为血蝠群回防(兵马队也会被派人拦, 拦法相同; 兵马在场 30 秒, 会把「拦完回岗」拖过这里的时限)
            foreach (var g in E.CoreGuard) sim.KillActor(g);      // 只验外面派人回防: 殿中守坛小队在的话, 钻进殿的蝠群 7 秒内就被打光, 远处派来的人还在路上(小队另有 Core_guard_squad_… 测)
            BreakEyes(sim);
            RunUntil(sim, () => B.CoreLaunched > 0, E5Bat.GAP + 2); B.NextT = 1e9f;
            RunFight(sim, 1.5f);
            var hunters = E.Defenders.Where(d => d.E5Hunt != null).ToList();
            int coreAlive = B.Swarms.Count(s => s.ToCore && !s.Done);
            _out.WriteLine($"core swarms {coreAlive}, hunters {hunters.Count}: " + string.Join(", ", hunters.Select(h => h.Name + "@" + h.Pos)));
            Assert.InRange(hunters.Count, 1, Math.Min(E5Bat.GUARD_MAX, E5Bat.GUARD_PER * Math.Max(1, coreAlive)));
            Assert.All(hunters, h => { Assert.True(h.Realm > 0 && !Sim.IsMortalSoldier(h)); Assert.Equal(E5Bat.Kind, h.Ai.Prefer); });
            var p0 = hunters.ToDictionary(h => h, h => h.Pos); float closest = 1e9f, t0 = sim.FightT;
            var door = hunters.ToDictionary(h => h, h => Sim.E5CoreEntry(h.E5Hunt.Door, E.HallDown));
            var d0 = hunters.ToDictionary(h => h, h => Sim.FlatDist(h.Pos, door[h])); var dMin = hunters.ToDictionary(h => h, h => d0[h]);
            RunUntil(sim, () =>
            {
                E.Core.Hp = E.Core.MaxHp;      // WAVE_N 15 以后一拨 375 只钻进去就够毁核心(收场后回防的人停在原地), 这里只看派人和回岗, 核心回满
                foreach (var h in hunters) if (h.E5Hunt != null && !h.E5Hunt.Done) { closest = Math.Min(closest, Sim.FlatDist(h.Pos, h.E5Hunt.A.Pos)); dMin[h] = Math.Min(dMin[h], Sim.FlatDist(h.Pos, door[h])); }
                return B.Swarms.All(s => !s.ToCore || s.Done);
            }, 50);
            _out.WriteLine($"in {sim.FightT - t0:0.0}s hunters closed on their door: {string.Join(" ", hunters.Select(h => $"{d0[h]:0}->{dMin[h]:0}m"))}; closest to a swarm {closest:0.0}m; core killed {B.CoreKilled}/{B.CoreLaunched}, bats in {B.CoreBats}, core {sim.CoreIntegrity:P0}, sent {B.GuardSent}");
            int closing = hunters.Count(h => dMin[h] < d0[h] * .6f || dMin[h] < 15f);
            Assert.True(closing * 2 > hunters.Count, $"only {closing}/{hunters.Count} hunters headed for the hall");      // 多数往殿那边赶(蝠群扑得快, 远处派来的人未必赶得上; 路上被缠住的可能慢下来)
            var at = hunters.Where(h => !h.Dead).ToDictionary(h => h, h => h.Pos);
            RunFight(sim, 1.2f);
            Assert.All(at.Keys, h => { Assert.Null(h.E5Hunt); Assert.NotEqual(E5Bat.Kind, h.Ai.Prefer); });      // 拦完 / 散了: 不再回防, 目标偏好还原
            RunFight(sim, 25f);
            int back = at.Keys.Count(h => h.Dead || Sim.FlatDist(h.Pos, p0[h]) < Sim.FlatDist(at[h], p0[h]) - 5f || Sim.FlatDist(h.Pos, p0[h]) < 25f);
            _out.WriteLine($"went back: {back}/{at.Count}: " + string.Join("; ", at.Keys.Select(h => $"{h.Name} role{h.SiegeRole} post {p0[h]} released@{at[h]} now {h.Pos} dead={h.Dead} tgt={h.Target?.Name}")));
            Assert.True(back >= (at.Count + 1) / 2, "hunters stayed at the hall");      // 回原岗位(多数人往回走了)
        }

        [Fact] public void Core_guard_squad_stays_in_the_hall_and_thins_the_swarms_that_get_in()
        {   // 策划 2026-12-06:「安排一个十人龙虎坛修士小队在殿中专门保护阵法核心」
            var sim = Start(5052); sim.T.God = true; var E = sim.Evil5; var B = sim.E5Bats; var sq = E.CoreGuard;
            Assert.Equal(E5.SQUAD_N, sq.Count);
            Assert.Equal(1, sq.Count(g => g.Realm == 2)); Assert.Equal(E5.SQUAD_N - 1, sq.Count(g => g.Realm == Tuning.R_JIDI));      // 结丹队正 + 筑基队员
            Assert.All(sq, g => { Assert.Equal("longhu", g.Sect); Assert.True(g.Loadout.Zhaojiang && g.Loadout.Wulei, "kit"); Assert.Equal(7, g.SiegeRole); Assert.True(Sim.InHall(g.Pos), "not in hall " + g.Pos); });
            BreakEyes(sim);
            int outside = 0, samples = 0;
            RunUntil(sim, () =>
            {
                foreach (var g in sq) if (!g.Dead && !g.Gone) { samples++; if (!Sim.InHall(g.Pos, 0)) outside++; }
                return B.CoreLaunched >= E5Bat.WAVE_N * 3 && B.Swarms.All(s => !s.ToCore || s.Done);
            }, 60);
            _out.WriteLine($"core swarms {B.CoreLaunched}, got in {B.CoreIn}, bats shot inside {B.InShot}, killed inside {B.InKilled}, bats reached core {B.CoreBats}, core {sim.CoreIntegrity:P0}, squad alive {sq.Count(g => !g.Dead)}, samples outside the hall {outside}/{samples}");
            Assert.Equal(0, outside);      // 不出殿
            Assert.True(B.CoreIn > 0, "no swarm got into the hall");
            Assert.True(B.InShot > 0, "squad never hit a swarm inside the hall");      // 专打钻进殿来的血蝠群
        }

        [Fact] public void Core_guard_squad_opens_the_altar_in_the_hall_when_a_foe_gets_in()
        {   // 策划 2026-12-06:「龙虎坛等符箓派都得设定为摆固定法坛才能召唤强兵马……平时出门得用法扇之类」: 殿里摆一座临时坛(香火 1), 高功坛位就是坛前
            var sim = Start(5052); sim.T.God = true; sim.E5Bats.Off = true; var E = sim.Evil5; var sq = E.CoreGuard;
            var site = Assert.Single(sim.FuluSites);
            Assert.Equal(Team.Enemy, site.Team); Assert.False(site.Yin); Assert.Equal(E5.SQUAD_XIANG, site.Xiang); Assert.Equal("法坛·承天殿", site.S.Name);
            Assert.True(Sim.InHall(site.Center), "altar not in hall " + site.Center);
            Assert.True(site.Pos.DistanceTo(Sim.CoreGuardPost(0)) < 1f, "stand point is not the lead's post");
            BreakEyes(sim);
            var foe = sim.Actors.First(a => a.Team == Team.Player && !a.IsPlayer && a.SiegeRole != 0 && Sim.FuluFoe(a));
            var at = new Vec3(8, 0, CityPlan.HallZ + CityPlan.HallHD - 4);
            Actor opener = null; float hp0 = foe.MaxHp;
            for (int i = 0; i < 30 * 30 && opener == null; i++)
            {
                foe.Pos = new Vec3(at.X, sim.FloorAt(at.X, at.Z), at.Z); foe.Fly = false; foe.Stagger = 99; foe.Hp = hp0; sim.UpdateBoxes(foe);      // 钉一名攻方修士在殿门里(不还手、不死)
                sim.Step(1 / 30f);
                opener = sq.FirstOrDefault(g => g.FlSite == site && g.FlAltarOn);
            }
            _out.WriteLine($"opener {opener?.Name}, altar user {site.User?.Name}, t={sim.FightT:F1}, squad fans {sq.Count(g => g.FlAltarOn && g.FlSite == null)}, foe {foe.Name} r{foe.Realm} {foe.Pos}");            Assert.NotNull(opener);      // 殿里有敌方修士 → 守坛小队有人走到坛前开坛
            Assert.True(Sim.InHall(opener.Pos, 0));
        }

        [Fact] public void Other_defenders_do_not_leave_their_posts_for_the_hall_altar()
        {   // 别的守方(城墙、回防)照常用法扇, 不离岗去殿里的坛
            var sim = Start(5052); var site = Assert.Single(sim.FuluSites);
            Assert.All(sim.Actors.Where(a => a.Team == Team.Enemy && a.SiegeRole != 7 && a.Loadout != null && a.Loadout.Zhaojiang), a => Assert.True(sim.FlSiteOffLimits(a)));
            Assert.All(sim.Evil5.CoreGuard, a => Assert.False(sim.FlSiteOffLimits(a)));
        }

        [Fact] public void Core_damage_tilts_the_sky_further_and_its_fall_sends_the_defending_yuanying_fleeing_east()
        {
            var sim = Start(); sim.T.God = true; var E = sim.Evil5; BreakEyes(sim); RunFight(sim, 8f);
            Assert.InRange(E.SkyTilt, .9f, 1.02f);
            sim.CoreBatDamage((int)(E.Core.MaxHp * .5f / sim.E5BatCoreBite), null); RunFight(sim, 8f);
            Assert.True(E.SkyTilt > 1f + E5Sky.CORE_TILT * .4f, "tilt " + E.SkyTilt);      // 核心掉一半: 交锋线再往守方推
            Assert.False(E.CoreDown); Assert.Equal(-1f, E.SkyFleeT);
            var d0 = new[] { sim.Evil5SkyPos(3, sim.Time), sim.Evil5SkyPos(4, sim.Time) }; var a0 = sim.Evil5SkyPos(0, sim.Time);
            bool won = false; sim.OnFightWon = () => won = true;
            sim.CoreBatDamage(9999, null);
            Assert.True(E.CoreDown && E.Won); Assert.True(E.SkyFleeT >= 0);
            float t1 = sim.Time + 2f;
            for (int i = 0; i < 3; i++)
            {
                var p = sim.Evil5SkyPos(3 + (i % 2), t1);
                Assert.True(p.X > d0[i % 2].X + 500, "defending yuanying not fleeing east: " + p);
                Assert.True(p.Y > d0[i % 2].Y + 30, "not climbing away");
            }
            Assert.True(Math.Abs(sim.Evil5SkyPos(0, t1).X - a0.X) < 80, "attackers should stay");
            for (int i = 0; i < 90; i++) sim.Step(1 / 30f);
            Assert.True(won, "core break did not end the fight in a win");
        }

        /// <summary>步进耗时: 同一局(种子 77, 同 Sim_step_time_through_the_whole_fight 的流程)关蝠 / 开蝠各跑一遍, 开蝠不明显变慢。</summary>
        [Fact] public void Swarms_do_not_slow_the_step_much()
        {
            // full: 测上限 —— 每步把在场群补满到 LIVE_CAP(500 只), 核心耐久每步回满(免得被啃碎提前收场)
            double Run(bool on, bool full, out int peak, out int launched, out double fullAvg)
            {
                var sim = Evil5BalanceTests.Make(77); sim.StartFight(Sim.Evil5Kind); sim.Ready = 0; sim.T.God = true; var E = sim.Evil5; var B = sim.E5Bats; B.Off = !on;
                var sw = new Stopwatch(); float dt = 1 / 60f; double tot = 0, ftot = 0; int n = 0, fn = 0; peak = 0;
                for (float t = 0; t < 120; t += dt)
                {
                    if (t > 30 && E.Phase == 0) foreach (var e in E.Eyes) sim.DamageStructure(e, e.Hp + 10, sim.Player);
                    if (t > 50 && E.Phase == 1) sim.DamageStructure(E.Door, E.Door.Hp + 10, sim.Player);
                    if (t > 60 && E.Phase == 2 && !E.Retreat) E.HoldT = E5.HOLD_T;
                    if (full && B.Started) { E.Core.Hp = E.Core.MaxHp; if (B.Alive < E5Bat.LIVE_CAP && sim.Time - B.StartT < E5Bat.RELEASE_T) B.NextT = sim.Time - B.StartT; }
                    sw.Restart(); sim.Step(dt); sw.Stop(); if (t > 31) { tot += sw.Elapsed.TotalMilliseconds; n++; }
                    if (B.Alive >= E5Bat.LIVE_CAP) { ftot += sw.Elapsed.TotalMilliseconds; fn++; }
                    peak = Math.Max(peak, B.Alive);
                }
                launched = B.Launched; fullAvg = fn > 0 ? ftot / fn : double.NaN; return tot / Math.Max(1, n);
            }
            Run(false, false, out _, out _, out _);      // 预热(JIT)
            double off = Run(false, false, out _, out _, out _), on = Run(true, false, out int pk, out int ln, out _);
            double full = Run(true, true, out int fpk, out int fln, out double atCap);
            string msg = $"step after dome fall: bats off {off:0.00}ms, on {on:0.00}ms (swarms launched {ln}, peak alive {pk}); held at cap {E5Bat.LIVE_CAP} swarms = {E5Bat.LIVE_CAP * E5Bat.BATS} bats: avg {full:0.00}ms, steps at cap {atCap:0.00}ms (launched {fln}, peak {fpk})";
            _out.WriteLine(msg); File.WriteAllText(Path.Combine(Path.GetTempPath(), "evil5_bats_perf.txt"), msg);
            Assert.True(ln > 0 && pk > 0); Assert.Equal(E5Bat.LIVE_CAP, fpk);
            Assert.True(on < off * 1.25 + .5, msg);
            Assert.True(atCap < off + 1.0, msg);      // 满载 500 只: 每步多出不到 1 ms
        }
    }
}
