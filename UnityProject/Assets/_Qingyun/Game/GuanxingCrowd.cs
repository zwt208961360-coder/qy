using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 观星楼凡人兵(黑甲军 / 禁军)的实例化画法: 按 GxSoldier 的兵种与动作(Sim.Guanxing.cs, 只读)挑 MortalCrowd 的兵种与动作帧。
    /// 时序全部取 Core 的状态: 前摇 GxAct.Wind 的 ActT(剑/盾 .35 秒、枪 .45 秒) → 结算 StrikeT, 拉弓 GxAct.Aim 的 ActT(.55 秒) → 放箭 ShotT。
    /// 剑兵的挥砍用 SwordSwing 的同一条相位曲线(刀过目标 = 结算时刻)。
    /// </summary>
    public sealed class GuanxingCrowd
    {
        readonly Dictionary<Actor, float> _deadAt = new Dictionary<Actor, float>();
        readonly List<MortalCrowd.Kit> _used = new List<MortalCrowd.Kit>();
        public static bool Ok { get { return MortalCrowd.Supported; } }
        /// <summary>剑/盾前摇、枪前摇(秒): 与 Sim.Guanxing.cs 的 wind 一致。</summary>
        const float WindSword = .35f, WindSpear = .45f, AimT = .55f, ReleaseT = .4f, ThrustFollow = .55f;

        void Put(MortalCrowd.Kit k, Matrix4x4 m, MortalCrowd.C c, float u)
        {
            if (k == null) return; if (k.Pending == 0) _used.Add(k); k.Add(m, c, u);
        }

        public void Add(GxSoldier s, float now)
        {
            var A = s.A; bool imp = s.Ally; var R = s.Role;
            var pos = new Vector3(A.Pos.X, A.Pos.Y, -A.Pos.Z); var rot = U.YawRot(A.Yaw);
            float ph = Mathf.Repeat(A.Id * .6180339f, 1f);
            if (A.Stagger > 0 && !A.Dead) rot *= Quaternion.Euler(-10, 0, 0);
            var mx = Matrix4x4.TRS(pos, rot, Vector3.one);
            float sinceDead = 0;
            if (A.Dead) { float t0; if (!_deadAt.TryGetValue(A, out t0)) { t0 = now; _deadAt[A] = t0; } sinceDead = now - t0; }
            float moveU = now * Mathf.Max(.5f, A.Hspeed) / 1.5f + ph; bool moving = A.Hspeed > .6f;
            float idleU = now / 3.2f + ph;

            if (R == GuanxingPlan.Role.Cavalry)
            {
                var horse = MortalCrowd.Get(MortalCrowd.Kind.Horse, imp); var rider = MortalCrowd.Get(MortalCrowd.Kind.Rider, imp);
                if (A.Dead)
                {
                    Put(horse, mx, MortalCrowd.C.Dead, sinceDead / 1.1f);
                    Put(rider, Matrix4x4.TRS(pos + rot * new Vector3(1.5f, 0, -.6f), rot * Quaternion.Euler(0, 70, 0), Vector3.one), MortalCrowd.C.Dead, sinceDead / .9f);
                    return;
                }
                bool charge = s.Act == GxAct.Charge || now - s.StrikeT < .5f;
                MortalCrowd.C c = charge ? MortalCrowd.C.Charge : A.Hspeed > 6 ? MortalCrowd.C.Gallop : moving ? MortalCrowd.C.HWalk : MortalCrowd.C.Stand;
                float u = c == MortalCrowd.C.Charge || c == MortalCrowd.C.Gallop ? now * 2.1f + ph : c == MortalCrowd.C.HWalk ? now * .9f + ph : now * .3f + ph;
                Put(horse, mx, c, u); Put(rider, mx, c, u);
                return;
            }

            MortalCrowd.Kind kind; bool shield = true;
            bool crew = R == GuanxingPlan.Role.Ballista && s.Mount >= 0;
            if (R == GuanxingPlan.Role.Shield) { kind = MortalCrowd.Kind.Sword; shield = s.Guard > 0; }
            else if (R == GuanxingPlan.Role.Spear) kind = MortalCrowd.Kind.Spear;
            else if (R == GuanxingPlan.Role.Officer) kind = MortalCrowd.Kind.Officer;
            else if (crew) kind = MortalCrowd.Kind.Crew;
            else kind = MortalCrowd.Kind.Archer;
            var kit = MortalCrowd.Get(kind, imp, shield);
            if (A.Dead) { Put(kit, mx, MortalCrowd.C.Dead, sinceDead / .9f); return; }

            float since = now - s.StrikeT;
            if (kind == MortalCrowd.Kind.Spear)
            {
                if (s.Act == GxAct.Wind) { Put(kit, mx, MortalCrowd.C.Thrust, Mathf.Clamp01(s.ActT / WindSpear) * SwordSwing.HitU); return; }
                if (s.Act == GxAct.Jump) { Put(kit, mx, MortalCrowd.C.Thrust, Mathf.Clamp01(s.ActT / .9f)); return; }
                if (since >= 0 && since < ThrustFollow) { Put(kit, mx, MortalCrowd.C.Thrust, SwordSwing.HitU + (1 - SwordSwing.HitU) * since / ThrustFollow); return; }
            }
            else if (!crew)
            {   // 剑盾兵 / 弓手拔剑 / 校尉: 同一条挥砍曲线
                float sw = -1;
                if (s.Act == GxAct.Wind) sw = SwordSwing.MortalPhase(s.ActT / WindSword, -1);
                else if (s.Act == GxAct.Jump) sw = Mathf.Clamp01(s.ActT);      // 纵跳劈: 起跳 .4 秒时出手结算
                else sw = SwordSwing.MortalPhase(-1, since);
                if (sw >= 0) { if (sw <= 1) Put(kit, mx, MortalCrowd.C.Swing, sw); else Put(kit, mx, MortalCrowd.C.Recover, sw - 1); return; }
                if (kind != MortalCrowd.Kind.Sword)
                {
                    if (s.Act == GxAct.Aim) { Put(kit, mx, MortalCrowd.C.Draw, Mathf.Clamp01(s.ActT / AimT)); return; }
                    float rs = now - s.ShotT; if (rs >= 0 && rs < ReleaseT) { Put(kit, mx, MortalCrowd.C.Release, rs / ReleaseT); return; }
                }
            }
            else if (s.Act == GxAct.Aim) { Put(kit, mx, MortalCrowd.C.Crank, now * .7f + ph); return; }
            Put(kit, mx, moving ? MortalCrowd.C.Walk : MortalCrowd.C.Idle, moving ? moveU : idleU);
        }

        public void Flush(int layer)
        {
            foreach (var k in _used) k.Flush(layer);
            _used.Clear();
        }

        /// <summary>换关(Sim 重开)时清掉阵亡计时。</summary>
        public void Clear() { _deadAt.Clear(); }
    }
}
