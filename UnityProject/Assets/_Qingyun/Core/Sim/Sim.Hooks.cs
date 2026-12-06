namespace Qingyun.Core
{
    /// <summary>
    /// 扩展挂钩的分发(由 Claude 维护, 子功能不要改本文件): 各功能在自己的文件里实现 Fengyu*/Xindeng*/Evil* 方法。
    /// 调用点: HurtActor 开头(HookIncomingDamage)、UpdateActorCommon(HookTick)、StepWeapon 的防御/相撞/命中(HookGuardHit/HookClash/HookBodyHit)。
    /// 返回 true = 已处理, 原逻辑跳过。
    /// </summary>
    public partial class Sim
    {
        float HookIncomingDamage(Actor B, float dmg, Vec3 from)
        {
            dmg = E5SwarmDamage(B, dmg); if (dmg <= 0) return 0;      // 皇城血蝠群: 掉多少血死多少只, 无真气无无敌(Sim.Evil5.Bats.cs)
            dmg = DecoyDamage(B, dmg); if (dmg <= 0) return 0;      // 匿众纱影子: 一碰就散(Sim.NewFabao.cs)
            dmg = HuntDamage(B, dmg, from); if (dmg <= 0) return 0;      // 第四章撼山兕: 兽身/玄甲自行结算(Sim.Hunt.cs)
            dmg = RescueDamage(B, dmg, from); if (dmg <= 0) return 0;      // 正道第五章: 阵眼护阵减伤(Sim.Rescue.cs)
            dmg = Evil4Damage(B, dmg, from);      // 邪道第四章: 偷袭暴露 / 取丹读条被打断(Sim.Evil4.cs)
            dmg = MortalShieldDamage(B, dmg, from);   // 凡人盾兵正面挡(各关通用, 扣盾的耐久; 原观星楼 GuanxingDamage 并入, Sim.MortalArms.cs)
            dmg = TempleWardDamage(B, dmg, from); // 邪道第二章: 护寺金光内的正道减伤(Sim.EvilTemple.cs)
            dmg = ChandingAbsorb(B, dmg, from);      // 禅定罩先吸收(Sim.XSkill.cs)
            dmg = XindengDamage(B, dmg, from);
            dmg = FengyuDamage(B, dmg, from);
            dmg = FuluDamage(B, dmg, from); if (dmg <= 0) return 0;      // 符箓兵马: 护坛兵正面减伤 / 一击散去(Sim.Fulu.cs)
            dmg = WudaoDamage(B, dmg, from);        // 护体罡气: 以真气代受(Sim.Wudao.cs)
            dmg = ChantuiDamage(B, dmg, from);      // 蝉蜕衣: 重击由衣服代受(Sim.NewFabao.cs)
            return dmg;
        }
        void HookTick(Actor A, float dt)
        {
            if (A.MoveLockT > 0) A.MoveLockT -= dt;
            FengyuTick(A, dt);
            XindengTick(A, dt);
            NewFabaoTick(A, dt);        // 血蝠/判书/梯云纵/护体剑罡/蝉蜕衣/匿众纱(Sim.NewFabao.cs)
            WuxingTick(A, dt);          // 五行诀: 摄取 / 悬着 / 附着 / 身上的湿火风照见 / 雨幕灯火 / 土墙(Sim.Wuxing*.cs)
            EvilPalaceTick(A, dt);      // 邪道第三章: 夺宝结算(Sim.Evil3.cs)
            WudaoTick(A, dt);           // 武道: 罡气 / 封脉 / 内伤 / 催功·走火 / 拳罡消散(Sim.Wudao.cs)
        }
        bool HookGuardHit(Actor B, Weapon w) => E5BatGuardPass(B, w) || BatGuardHit(B, w) || FengyuGuardHit(B, w) || XindengGuardHit(B, w) || WudaoGuardHit(B, w);
        bool HookClash(Weapon w, Weapon o) => FengyuClash(w, o);
        bool HookBodyHit(Actor B, Weapon w) => E5BatPass(B, w) || WxBodyHit(B, w) || FengyuBodyHit(B, w) || XindengBodyHit(B, w) || BatBodyHit(B, w);

        float _moveLockTextT = -99;
        void MoveLockedText(Actor A) { if (Time - _moveLockTextT > 1) { Text(A.Chest, "身法被镇", "hurt"); _moveLockTextT = Time; } }
    }

    public static partial class AiBrain
    {
        static bool HookThink(Actor A, float dt, IWorldView w, IActorActions act, ref InputFrame fr)
            => AiFulu(A, dt, w, act, ref fr) || AiWuxing(A, dt, w, act, ref fr) || AiNewFabao(A, dt, w, act, ref fr) || AiFlee(A, dt, w, act, ref fr) || AiXindeng(A, dt, w, act, ref fr) || AiFengyu(A, dt, w, act, ref fr) || AiWudao(A, dt, w, act, ref fr);
    }
}
