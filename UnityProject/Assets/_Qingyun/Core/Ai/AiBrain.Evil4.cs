namespace Qingyun.Core
{
    public static partial class AiBrain
    {
        /// <summary>
        /// 邪道第四章(Sim.Evil4.cs): 领队裴云舒取丹 / 墨寒同伴潜伏随行 时接管移动。
        /// 取丹人站定封丹时照常格挡来剑(同古修洞府里破禁的顾长风)。
        /// </summary>
        static bool AiEvil4(Actor A, float dt, IWorldView w, IActorActions act, ref InputFrame fr)
        {
            var sim = w as Sim; if (sim == null || !sim.Evil4On) return false;
            if (!sim.Evil4Think(A, dt, act, ref fr)) return false;
            if (A.Ai != null && sim.Evil4 != null && A == sim.Evil4.Harvester)
            {
                w.ComputeThreats(A); AiDefend(A, A.Ai, A.Ai.Skill, w, act, ref fr);
                if (A.ShieldUp && w.Time > A.Ai.GuardUntil) act.LowerGuard(A);
            }
            return true;
        }
    }
}
