using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 邪道第五章「皇城」· 雾都空天母舰与血蝠群(策划 2026-12-06: 「雾都的空天母舰(几层楼的样子, 中间一个大血池, 血色护罩)浮在皇城上。
    //   因为上面轰不破护盾才放陆战队下来破阵。破阵后里面飞出无数蝙蝠(血蝠契)攻击正道修士。」设定见 Docs/SETTINGS_邪道第五章·皇城.md 第八节)。
    // 母舰: 只是外形(画面 Game/Evil5Ship.cs), 不是可攻击目标、不进可达范围; Core 里只有位置常量 E5Bat.SHIP(画面与血蝠出发点共用)。
    // 血蝠群: 大阵一破(Phase 0 → 1), 母舰血池里成群的血蝠飞出, 只扑正道修士(不打凡人兵、不打符箓兵马)。
    //   一群 = 一个 Actor(Kind E5Bat.Kind, Team.Player, 筑基初期, 无护体真气, 不挡人身), 画面上画几十只; 模拟里一群一个实体, 同时在场的群数有上限。
    //   单只血蝠 = 血蝠契的单只规格(FABAO["xuefu"], 默认分化数 Count 只时的一只, 施术者筑基初期): 一只是 筑基气血 × Pay ÷ Count 点血,
    //     扑人时放出去就是一只真正的血蝠契蝙蝠(Sim.LaunchBats: 同样的判定半径、速度、追踪, 威力 = 血 × Dmg ÷ 境界伤害系数), 挡、精防、剑罡、相撞全照血蝠契的规则。
    //   一群 BATS 只 = 群的气血(BATS × 一只的血); 被打中掉多少血就死多少只(没有护体真气、没有受击无敌), 打光就散; 放出去的蝙蝠也从群里扣掉。
    //   正道修士照常能打它(它是普通的敌方 Actor: 剑、剑气、破雾、掌、拳、余波都算), AI 选目标、举盾挡来蝠和对付别的敌人是同一套规则。

    /// <summary>雾都母舰与血蝠群数值(静态字段: 离线可改)。理由见设定文档第八节。</summary>
    public static class E5Bat
    {
        public const string Kind = "e5_bats", Name = "血蝠群";
        /// <summary>开关(false = 母舰不出蝠; 只给平衡对照用, 正式一律开着)。</summary>
        public static bool On = true;
        /// <summary>雾都空天母舰中间那口血池的液面中心(Core 坐标)。皇城正上方偏南, 液面离地 112 米, 高过护城大阵罩顶(78 米); 画面整艘船以它为中心, 血蝠群从这里出舰。</summary>
        public static readonly Vec3 SHIP = new Vec3(0, 112, -58);
        /// <summary>一群几只(= 一群的气血 ÷ 一只的血)。25 只 = 默认分化数 5 只 × 5 契, 一群的血正好是一名筑基初期修士的气血。</summary>
        public static int BATS = 25;
        /// <summary>单只规格取哪个境界的施术者(筑基初期, 与骑队的血羽鸦同一级): 决定一只的血、威力和打中时的境界系数。</summary>
        public static int REALM = Tuning.R_JIDI, STAGE = 0;
        /// <summary>一群的受击半径(米; 一团几十只散开约 3 米宽)。</summary>
        public static float HB_R = 1.4f;
        /// <summary>群飞行速度(米/秒) / 转向快慢(每秒) / 在目标身边盘旋的半径和高出胸口多少米。</summary>
        public static float SPD = 18f, TURN = 3f, HOVER_R = 9f, HOVER_UP = 3f;
        /// <summary>离目标多远开始扑 / 每一扑放几只(= 血蝠契默认分化数, 一扑就是一契) / 两扑间隔(秒)。</summary>
        public static float BITE_R = 16f, BITE_GAP = 2.5f; public static int BITE_N = 5;
        /// <summary>一群最多在场多少秒(到点散回血雾, 免得卡在哪里)。</summary>
        public static float LIFE = 60f;
        /// <summary>出舰节奏: 大阵破的那一刻先放 FIRST_N 群; 之后每 GAP 秒放 WAVE_N 群, 放到破阵后 RELEASE_T 秒为止; 同时在场最多 LIVE_CAP 群(超了这一拨少放); 同一名修士最多被 PER_TGT 群盯着。</summary>
        public static int FIRST_N = 4, WAVE_N = 2, LIVE_CAP = 6, PER_TGT = 2;
        public static float GAP = 15f, RELEASE_T = 120f;
    }

    /// <summary>一群血蝠(A = 模拟实体)。</summary>
    public sealed class E5Swarm
    {
        public Actor A, Tgt; public Vec3 Vel; public float Age, BiteT, Orbit;
        /// <summary>已散(被打光 / 放完 / 到点): 不再参战, 等放出去的蝙蝠飞完就清掉。</summary>
        public bool Done;
        /// <summary>剩几只(画面按这个画)。</summary>
        public int Left;
    }

    public sealed class E5BatState
    {
        public readonly List<E5Swarm> Swarms = new List<E5Swarm>();
        public bool Started; public float StartT = -99, NextT; public int Waves;
        /// <summary>这一局不出蝠(测试对照用, 只关这一局; 全局开关是 E5Bat.On)。</summary>
        public bool Off;
        /// <summary>统计: 出舰的群数 / 被打光的群数 / 放完的群数 / 到点散的群数 / 放出去的蝙蝠 / 被打死在群里的蝙蝠 / 咬中正道修士的次数 / 被正道修士的防御法宝挡下的次数 / 咬中的伤害(扣护体真气之前)。</summary>
        public int Launched, Killed, Spent, Expired, BatsOut, BatsShot, Bites, Blocked; public float BiteDmg;
        /// <summary>血蝠群专用随机源(破阵那一刻按时刻播种: 不打乱关卡和余波的随机序列, 同一种子可复现)。</summary>
        public Rng Rng = new Rng(3);
        public int Alive { get { int n = 0; foreach (var s in Swarms) if (!s.Done) n++; return n; } }
    }

    public partial class Sim
    {
        public E5BatState E5Bats;
        public static bool IsE5Swarm(Actor a) => a != null && a.Kind == E5Bat.Kind;

        /// <summary>一只血蝠的血(= 筑基初期气血 × 血蝠契 Pay ÷ 默认分化数 Count)。</summary>
        public float E5BatBlood { get { var F = FbXuefu; return T.REALMS[E5Bat.REALM].Hp * F.Pay / Math.Max(1, F.Count); } }
        /// <summary>一只血蝠放出去的威力(同血蝠契: 血 × Dmg ÷ 本境界伤害系数; 命中时照常乘境界系数、除目标 Pow)。</summary>
        public float E5BatDmg { get { var F = FbXuefu; float dk = MathF.Max(.01f, T.REALMS[E5Bat.REALM].Dk); return E5BatBlood * F.Dmg / dk; } }

        /// <summary>血蝠只扑正道修士: 敌方、活着、是修士(不是凡人兵、不是符箓兵马/分身)。</summary>
        public static bool E5BatFoe(Actor a) => a != null && a.Team == Team.Enemy && !a.Dead && !a.Gone && !a.Phantom && a.Realm > 0 && !IsMortalSoldier(a) && !IsE5Swarm(a);

        void Evil5BatsStart() { E5Bats = new E5BatState(); }

        // ================= 每帧(UpdateEvil5) =================
        void Evil5BatsTick(float dt)
        {
            var B = E5Bats; var E = Evil5; if (B == null || E == null || !E5Bat.On || B.Off) return;
            if (!B.Started && !E.DomeOn && E.Phase >= 1)
            {
                B.Started = true; B.StartT = Time; B.Rng = new Rng(1 + (int)(Time * 1000) % 999983);
                E5BatLaunch(E5Bat.FIRST_N); B.Waves = 1; B.NextT = E5Bat.GAP;
                E5Hint("母舰的血池开了——血蝠出舰，扑向正道修士", 4f);
            }
            else if (B.Started && Time - B.StartT >= B.NextT && B.NextT <= E5Bat.RELEASE_T)
            {
                E5BatLaunch(E5Bat.WAVE_N); B.Waves++; B.NextT += E5Bat.GAP;
            }
            for (int i = B.Swarms.Count - 1; i >= 0; i--)
            {
                var s = B.Swarms[i];
                if (s.Done) { if (E5SwarmFlush(s)) B.Swarms.RemoveAt(i); continue; }
                E5SwarmTick(s, dt);
            }
        }

        /// <summary>从母舰血池放出 n 群(同时在场的不超过 LIVE_CAP)。</summary>
        void E5BatLaunch(int n)
        {
            var B = E5Bats; n = Math.Min(n, E5Bat.LIVE_CAP - B.Alive);
            for (int k = 0; k < n; k++)
            {
                var R = B.Rng; float a = R.Next() * 6.2832f, r = R.Range(2f, 9f);
                var p = E5Bat.SHIP + new Vec3(MathF.Cos(a) * r, R.Range(-1f, 2f), MathF.Sin(a) * r);
                var spec = new ActorSpec
                {
                    Kind = E5Bat.Kind, Name = E5Bat.Name, Look = E5Bat.Kind, Team = Team.Player, Realm = E5Bat.REALM, Stage = E5Bat.STAGE, Evil = true, Fly = true, HbR = E5Bat.HB_R, X = p.X, Y = p.Y, Z = p.Z,
                    Loadout = new Loadout { Swords = 0, Orb = 0, Pofog = 0, Guard = false, Jade = false, Qi = false, Blink = false, Wave = false, Mist = false, Palm = false, Blood = false },
                    Ai = new AiState { Skill = 0, Sense = true, CanFly = true },
                };
                var A = CreateActor(spec);
                A.MaxQi = 0; A.Qi = 0; A.MaxHp = E5Bat.BATS * E5BatBlood; A.Hp = A.MaxHp;      // 一群的气血 = 只数 × 一只的血; 蝙蝠没有护体真气
                A.Fly = true; A.OnGround = false; A.Vel = Vec3.Zero; UpdateBoxes(A);
                var s = new E5Swarm { A = A, Orbit = R.Next() * 6.2832f, BiteT = R.Range(.3f, 1.2f), Left = E5Bat.BATS };
                s.Vel = new Vec3(MathF.Cos(a) * 6f, -4f, MathF.Sin(a) * 6f);      // 从池里四散涌出、往下扑
                B.Swarms.Add(s); B.Launched++;
                Burst(p, 0x8a0a1e, 26, 8, .8f, 1.1f);
            }
        }

        int E5SwarmCount(Actor A) => Math.Max(0, (int)MathF.Ceiling(A.Hp / MathF.Max(1e-3f, E5BatBlood) - 1e-3f));

        void E5SwarmTick(E5Swarm s, float dt)
        {
            var A = s.A; var B = E5Bats;
            if (A.Dead || A.Hp <= 1e-3f || !Actors.Contains(A)) { if (A.Dead || A.Hp <= 1e-3f) B.Killed++; E5SwarmEnd(s); return; }      // 别的路子(直接扣血 + KillActor)打死的
            s.Age += dt; if (s.BiteT > 0) s.BiteT -= dt;
            if (s.Age > E5Bat.LIFE) { B.Expired++; E5SwarmEnd(s); return; }
            // —— 目标: 还能扑就不换; 否则挑最近的、盯着他的群还不满 PER_TGT 的正道修士 ——
            if (!E5BatFoe(s.Tgt)) s.Tgt = E5SwarmPick(s);
            var T2 = s.Tgt; Vec3 goal;
            if (T2 != null)
            {
                s.Orbit += dt * .9f;
                goal = T2.Chest + new Vec3(MathF.Cos(s.Orbit) * E5Bat.HOVER_R, E5Bat.HOVER_UP + MathF.Sin(s.Orbit * 1.7f) * 1.5f, MathF.Sin(s.Orbit) * E5Bat.HOVER_R);
            }
            else goal = E5Bat.SHIP + new Vec3(MathF.Cos(s.Orbit) * 20f, -8f, MathF.Sin(s.Orbit) * 20f);      // 没人可扑: 回母舰下面盘旋
            Vec3 d = goal - A.Pos; float dl = d.Length;
            Vec3 want = dl > .05f ? d / dl * (E5Bat.SPD * MathUtil.Clamp(dl / 6f, .25f, 1f)) : Vec3.Zero;
            s.Vel += (want - s.Vel) * (1 - MathF.Exp(-E5Bat.TURN * dt));
            var np = A.Pos + s.Vel * dt; float g = FloorAt(np.X, np.Z) + 1.5f; if (np.Y < g) { np.Y = g; if (s.Vel.Y < 0) s.Vel.Y = 0; }
            A.Pos = np; A.Vel = s.Vel; A.Vy = 0; A.Kb = Vec3.Zero; A.Fly = true; A.OnGround = false; A.Hspeed = MathF.Sqrt(s.Vel.X * s.Vel.X + s.Vel.Z * s.Vel.Z);
            if (A.Hspeed > .3f) A.Yaw = MathUtil.LookYaw(s.Vel.X, s.Vel.Z);
            A.Target = T2; A.Lock = T2; UpdateBoxes(A);
            // —— 扑: 够近就放出一契的蝙蝠(真正的血蝠契蝙蝠, 追着目标飞) ——
            if (T2 != null && s.BiteT <= 0 && A.Chest.DistanceSq(T2.Chest) < E5Bat.BITE_R * E5Bat.BITE_R)
            {
                int n = Math.Min(E5Bat.BITE_N, E5SwarmCount(A));
                if (n > 0)
                {
                    Vec3 dir = (T2.Chest - A.Chest).Normalized();
                    LaunchBats(A, n, A.Chest + dir * .8f, dir, E5BatDmg, 1f, T2, T2.Chest);
                    A.Hp = MathF.Max(0, A.Hp - n * E5BatBlood); B.BatsOut += n; s.BiteT = E5Bat.BITE_GAP * B.Rng.Range(.85f, 1.15f);
                    Burst(A.Chest, 0x8a0a1e, 10, 5, .4f, .6f);
                }
                if (E5SwarmCount(A) <= 0) { B.Spent++; E5SwarmEnd(s); return; }
            }
            s.Left = E5SwarmCount(A);
        }

        Actor E5SwarmPick(E5Swarm s)
        {
            var B = E5Bats; Actor best = null; float bd = 1e18f;
            for (int i = 0; i < Actors.Count; i++)
            {
                var a = Actors[i]; if (!E5BatFoe(a)) continue;
                int on = 0; foreach (var o in B.Swarms) if (o != s && !o.Done && o.Tgt == a) on++;
                if (on >= E5Bat.PER_TGT) continue;
                float d = a.Chest.DistanceSq(s.A.Chest); if (d < bd) { bd = d; best = a; }
            }
            return best;
        }

        /// <summary>这一群散了(被打光 / 放完 / 到点): 撤出战场(Gone), 已放出去的蝙蝠照常飞完, 飞完再清掉这个实体。</summary>
        void E5SwarmEnd(E5Swarm s)
        {
            var A = s.A; s.Done = true; s.Left = 0; s.Tgt = null;
            if (!A.Gone) Burst(A.Chest, 0x7a0010, 34, 7, .9f, 1.2f);      // 散成一团血雾
            A.Gone = true; A.Target = null; A.Lock = null; A.ShieldUp = false;
            if (Player != null && Player.Lock == A) Player.Lock = null;
        }

        /// <summary>已散的群: 清掉飞完的蝙蝠(同 TickXuefu; Gone 的实体 UpdateEnemies 不再跑); 都飞完了 → 从场上移除, 返回 true。</summary>
        bool E5SwarmFlush(E5Swarm s)
        {
            var A = s.A;
            for (int i = A.Bats.Count - 1; i >= 0; i--)
            {
                var w = A.Bats[i];
                if (w.State == WState.Fly && Mode == GameMode.Fight) continue;
                if (w.State != WState.Idle) Burst(w.Pos, 0x7a0010, 8, 3, .35f, .5f);
                Weapons.Remove(w); A.Bats.RemoveAt(i);
            }
            if (A.Bats.Count > 0) return false;
            RemoveActor(A); return true;
        }

        // ================= 挨打(钩子) =================
        /// <summary>
        /// HurtActor 开头(HookIncomingDamage): 打在血蝠群上的伤害由这里结算 —— 掉多少血死多少只, 没有护体真气、没有受击无敌, 打光就散。
        /// 返回 0(原伤害管线跳过: 不飘字、不顿帧、不走 KillActor)。余波(ShockHurt)同样转到这里。
        /// </summary>
        float E5SwarmDamage(Actor B, float dmg)
        {
            if (!IsE5Swarm(B)) return dmg;
            E5SwarmHurt(B, dmg); return 0;
        }

        void E5SwarmHurt(Actor B, float dmg)
        {
            var st = E5Bats; if (st == null || B.Gone || B.Dead || dmg <= 0) return;
            int before = E5SwarmCount(B); B.Hp -= dmg; int after = E5SwarmCount(B);
            st.BatsShot += before - after; B.QiHitT = Time;
            Burst(B.Chest, 0x9a0c20, 4 + 2 * Math.Min(8, before - after), 5, .35f, .5f);
            if (after <= 0)
            {
                B.Hp = 0; B.Dead = true; st.Killed++;      // 打光了: 算倒下(剑气按「打倒这人用掉的那份力道」接着往前)
                foreach (var s in st.Swarms) if (s.A == B) { E5SwarmEnd(s); break; }
                Sfx("shatter");
            }
            else foreach (var s in st.Swarms) if (s.A == B) { s.Left = after; break; }
        }

        /// <summary>
        /// HookBodyHit 最前面: 母舰放出的血蝠只咬正道修士 —— 路上擦到凡人兵、符箓兵马就穿过去(不算命中、不消失)。
        /// 咬到正道修士的交给血蝠契原来的命中(BatBodyHit), 这里只记数。
        /// </summary>
        bool E5BatPass(Actor B, Weapon w)
        {
            if (!w.Bat || !IsE5Swarm(w.Owner)) return false;
            if (!E5BatFoe(B)) { w.Hit.Add(B); return true; }
            if (E5Bats != null) { E5Bats.Bites++; E5Bats.BiteDmg += w.Dmg * RealmDmgK(w.Owner, B) / MathF.Max(.1f, B.St.Pow); }
            return false;
        }

        /// <summary>HookGuardHit 最前面: 母舰的血蝠撞上凡人兵的盾也穿过去(不打凡人); 撞上正道修士举的防御法宝交给血蝠契原来的挡法(BatGuardHit), 这里只记数。</summary>
        bool E5BatGuardPass(Actor B, Weapon w)
        {
            if (!w.Bat || !IsE5Swarm(w.Owner)) return false;
            if (!E5BatFoe(B)) return true;
            if (E5Bats != null) E5Bats.Blocked++;
            return false;
        }
    }
}
