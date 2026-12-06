using System.Linq;
using Xunit;
using Qingyun.Core;
namespace Qingyun.Core.Tests
{
    /// <summary>战术遁法(AiBrain.Blink.cs): 截击逃敌 / 扑向法力枯竭之敌 / 横闪蓄力重招 / 法力不足不遁。</summary>
    public class AiBlinkTests
    {
        static (Sim sim, Actor me, Actor foe) Setup(float foeZ = 40)
        {
            var (sim, p, _) = H.World(5); p.Pos = new Vec3(80, 0, -60);
            var me = sim.CreateActor(new ActorSpec { Kind = "disciple", Name = "弟子", Team = Team.Player, Realm = 1, HbR = .5f, X = 0, Z = 20, Loadout = Sects.LoadoutOf("qingyun"), Ai = new AiState { Skill = .8f, Want = 10 } });
            Sects.Apply(me, "qingyun"); sim.EnsurePools(me);
            var foe = H.Foe(sim, 0, foeZ); foe.Hp = foe.MaxHp = 9999;
            foe.Ai.Tactic = 3; foe.Ai.TacticT = 999;      // 不出手, 只当靶子
            return (sim, me, foe);
        }

        /// <summary>跑 secs 秒; 每帧钉住敌人(位置按 vel 推进)并调用 pin; 返回期间观察到的遁法用途位掩码(1&lt;&lt;mode)。</summary>
        static int Run(Sim sim, Actor me, Actor foe, float secs, Vec3 vel, System.Action pin = null)
        {
            var at = foe.Pos; int seen = 0; float dt = 1f / 60;
            for (int k = 0; k < (int)(secs * 60); k++)
            {
                at += vel * dt; foe.Pos = at; foe.Vel = vel; sim.UpdateBoxes(foe);
                pin?.Invoke();
                sim.Step(dt);
                if (me.MergeT > 0 && me.Ai.TbMode != 0) seen |= 1 << me.Ai.TbMode;
            }
            return seen;
        }

        [Fact]
        public void Blinks_to_intercept_fast_fleeing_target()
        {
            var (sim, me, foe) = Setup();
            float d0 = Sim.FlatDist(me.Pos, foe.Pos);
            int seen = Run(sim, me, foe, 2.5f, new Vec3(0, 0, 9f));
            Assert.True((seen & (1 << 1)) != 0, $"no intercept blink seen={seen} ling={me.Ling}");
            Assert.True(Sim.FlatDist(me.Pos, foe.Pos) < d0, $"d0={d0} d={Sim.FlatDist(me.Pos, foe.Pos)}");
        }

        [Fact]
        public void Blinks_in_on_dry_target()
        {
            var (sim, me, foe) = Setup();
            int seen = Run(sim, me, foe, 2.5f, Vec3.Zero, () => { foe.Dry = true; foe.Ling = 0; });
            Assert.True((seen & (1 << 2)) != 0, $"no brawl blink seen={seen}");
            Assert.True(Sim.FlatDist(me.Pos, foe.Pos) < 8f, "d=" + Sim.FlatDist(me.Pos, foe.Pos));
        }

        [Fact]
        public void Dodges_sideways_from_charging_attacker()
        {
            var (sim, me, foe) = Setup();
            float x0 = me.Pos.X;
            int seen = Run(sim, me, foe, 1.5f, Vec3.Zero, () =>
            {
                foe.SkillChargeHeld = foe.SkillChargeArmed = foe.SkillChargePaid = true; foe.SkillChargeT = 1f;
                foe.AimDir = (me.Chest - foe.Chest).Normalized();
            });
            Assert.True((seen & (1 << 3)) != 0, $"no dodge blink seen={seen}");
            Assert.True(System.MathF.Abs(me.Pos.X - x0) > 3f, $"lateral x0={x0} x={me.Pos.X}");
        }

        [Fact]
        public void No_blink_when_low_mana()
        {
            var (sim, me, foe) = Setup();
            bool merged = false;
            Run(sim, me, foe, 2.5f, new Vec3(0, 0, 9f), () => { me.Ling = Sim.MergeCost + 5; if (me.MergeT > 0) merged = true; });
            Assert.False(merged, "should keep mana reserve");
            Assert.Equal(0, me.Ai.TbMode);
        }

        // ———— 2026-12-06 遁术是关键时刻保命或抢节奏的, 不是常规走位(策划: 正道弟子乱用遁术, 接战时法力很少) ————

        /// <summary>截击要留法力: 法力 55%(遁完约剩 21%, 低于三成)时不截击; 原先只要高于 22 + 15% 就遁。</summary>
        [Fact]
        public void No_intercept_when_blink_would_leave_too_little_mana()
        {
            var (sim, me, foe) = Setup();
            Run(sim, me, foe, 2.5f, new Vec3(0, 0, 9f), () => { me.Ling = me.MaxLing * .55f; });
            Assert.Equal(0, me.Ai.BlinkN.Sum());
        }

        /// <summary>没在交手(40 米内没有敌方修士, 例如换位、赶路)时, 远处有人快速走开也不截击(原先 14~60 米都截)。</summary>
        [Fact]
        public void No_intercept_when_not_engaged()
        {
            var (sim, me, foe) = Setup(foeZ: 72);
            Run(sim, me, foe, 2.5f, new Vec3(0, 0, 9f));
            Assert.Equal(0, me.Ai.BlinkN.Sum());
            // 对照: 同样距离, 对方是在逃(逃跑 AI) → 追他本身就是交手, 照样截击
            var (sim2, me2, foe2) = Setup(foeZ: 72); foe2.Ai.Flee = true;
            Run(sim2, me2, foe2, 2.5f, new Vec3(0, 0, 9f));
            Assert.True(me2.Ai.BlinkN[AiBrain.BkIntercept] > 0, "control: fleeing foe at same range should be intercepted");
        }

        static (Sim sim, Actor me, Actor foe) Duel(Loadout mine, Loadout his)
        {
            var (sim, p, _) = H.World(11); p.Pos = new Vec3(80, 0, -60);
            sim.T.WX.On = false;      // 不附五行: 附了五行的飞剑一下能到气血的 28%, 按规则算重招(会遁), 这里要的是普通飞剑
            var me = sim.CreateActor(new ActorSpec { Kind = "disciple", Name = "弟子", Team = Team.Player, Realm = 1, HbR = .5f, X = 0, Z = 20, Loadout = mine, Ai = new AiState { Skill = .9f, Want = 18, DefP = 1 } });
            Sects.Apply(me, "qingyun"); me.Loadout = mine; sim.EnsurePools(me); me.Ling = me.MaxLing;
            var foe = H.Foe(sim, 0, 38, .2f, his); foe.Hp = foe.MaxHp = 9999; foe.Ling = foe.MaxLing = 9999;      // 技巧低于 Ctrl.AiSkill: 不御剑(御剑伤害 ×CTRL_DMG_K, 一下到气血 28% 算重招)
            foe.Ai.Tactic = 3; foe.Ai.TacticT = 999;      // 自己不出手, 由测试按节奏发招
            return (sim, me, foe);
        }

        static void Shoot(Sim sim, Actor me, Actor foe, float secs, float gap, bool wave)
        {
            float dt = 1f / 60, t = gap;
            for (int k = 0; k < (int)(secs * 60); k++)
            {
                foe.Pos = new Vec3(0, 0, 38); foe.Vel = Vec3.Zero; sim.UpdateBoxes(foe);
                me.Hp = me.MaxHp;      // 不让测到半路被打死
                t -= dt;
                if (t <= 0)
                {
                    t = gap; foe.SwordCd = 0; foe.WaveCd = 0; foe.CastT = 0; foe.Ling = foe.MaxLing;
                    if (wave) sim.FireWave(foe, me.Chest, me, false); else sim.FireSword(foe, me.Chest, null, null, false);
                }
                sim.Step(dt);
            }
        }

        /// <summary>普通飞剑(伤害远小于气血的 28%)一把接一把来: 能挡就挡, 没得挡也硬吃, 不为它遁(原先没举盾时 55% 遁)。</summary>
        [Fact]
        public void No_dodge_blink_from_plain_swords()
        {
            var plain = new Loadout { Swords = 3, Guard = false, Jade = false, Qi = false, Blink = false, Wave = false, Mist = false, Palm = false, Pofog = 0 };
            // 有随身剑 / 玉盾
            var (sim, me, foe) = Duel(Sects.LoadoutOf("qingyun"), plain);
            Shoot(sim, me, foe, 12f, .5f, false);
            Assert.Equal(0, me.Ai.BlinkN[AiBrain.BkDefend]);
            Assert.True(me.NBlock > 0, "should block with shield, blocks=" + me.NBlock);
            // 没有任何防御法宝
            var bare = new Loadout { Swords = 3, Guard = false, Jade = false, Qi = false, Blink = true, Wave = false, Mist = false, Palm = false, Pofog = 0 };
            var (sim2, me2, foe2) = Duel(bare, plain);
            Shoot(sim2, me2, foe2, 12f, .5f, false);
            Assert.Equal(0, me2.Ai.BlinkN[AiBrain.BkDefend]);
        }

        /// <summary>剑气(重招)对着来、手上没有挡得住的防御法宝: 人剑合一遁开(保命, 不受进攻性遁术的法力底线限制)。</summary>
        [Fact]
        public void Dodge_blinks_from_heavy_wave_when_cannot_block()
        {
            var bare = new Loadout { Swords = 3, Guard = false, Jade = false, Qi = false, Blink = true, Wave = false, Mist = false, Palm = false, Pofog = 0 };
            var waver = new Loadout { Swords = 0, Guard = false, Jade = false, Qi = false, Blink = false, Wave = true, Mist = false, Palm = false, Pofog = 0 };
            var (sim, me, foe) = Duel(bare, waver);
            Shoot(sim, me, foe, 12f, 2f, true);
            Assert.True(me.Ai.BlinkN[AiBrain.BkDefend] > 0, "no dodge blink from wave");
        }
    }

    /// <summary>皇城大战: 护城大阵在时正道修士在罩内待命 / 守薄弱处 / 换岗, 隔着罩子不遁(改前这一阶段一局约七十次, 见 AiBlinkUsageTests)。</summary>
    [Collection("Evil5Serial")]
    public class Evil5BlinkTests
    {
        [Fact]
        public void Righteous_in_dome_do_not_blink_while_dome_holds()
        {
            int blinks = 0, defenders = 0; bool domeAllAlong = true;
            // 2026-12-06 种子 5000→5001: 皇城换进龙虎坛 / 冥约会(Sim.Fulu.cs)以后, 种子 5000 上大阵 35.6 秒就破了, 测不到第一阶段; 5000~5007 八个种子里其余七个 45 秒内大阵都在、守方 0 次遁
            // 2026-12-06 种子 5001→5002: 掌风打倒人要花力道(Sim.WaveSpend)以后守方掌诀不再一掌扫倒一排攻城凡人, 5001、5004 上大阵 42~43 秒破; 其余六个种子 45 秒内大阵都在
            Evil5BalanceTests.RunOne(5002, .7f, cap: 45f, onStep: (sim, dt) =>
            {
                sim.T.God = true; if (!sim.Evil5.DomeOn) domeAllAlong = false;
                blinks = 0; defenders = 0;
                foreach (var a in sim.Evil5.Defenders) { if (a.Ai == null) continue; defenders++; blinks += a.Ai.BlinkN.Sum(); }
            });
            Assert.True(domeAllAlong, "dome fell within 45s; test needs phase 0");
            Assert.True(defenders > 20, "defenders " + defenders);
            Assert.Equal(0, blinks);
        }
    }
}
