using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 第三章废城·血池大阵: 以血池为心的半球阵罩(R 半径, H 高)。只在 TownFightOn(离线剧情战)时存在。
    /// 单向屏障: 邪道(敌方)及其法宝自由出入; 正道修士被挡在罩外, 正道法宝撞上阵罩 = 伤阵(FormationHit)并结束飞行。
    /// </summary>
    public class BloodFormation
    {
        public bool On; public Vec3 C; public float R, H, Hp, MaxHp, HitFlash;
        /// <summary>点是否在半球阵罩内(pad: 向外扩)。</summary>
        public bool Inside(Vec3 p, float pad = 0)
        {
            float dx = p.X - C.X, dy = MathF.Max(0, p.Y - C.Y) * (R / MathF.Max(.1f, H)), dz = p.Z - C.Z, r = R + pad;
            return dx * dx + dy * dy + dz * dz < r * r;
        }
    }

    /// <summary>
    /// 血池大阵: 阵罩推人 / 挡剑掉耐久 / 阵内邪修高额回血 / 邪修固守阵中 / 阵破 / 两分钟未破则邪修突破结丹 / 六分钟后邪道元婴驾临。
    /// 钩子: Step(UpdateFormation)、UpdateEnemies(FormationSteer)、MoveActor(FormationPush)、HitsCollider(FormationWeaponHit)、SetupTownFight(SetupFormation)。
    /// </summary>
    public partial class Sim
    {
        public BloodFormation Formation;
        /// <summary>邪道元婴到来前剩余秒数(只计正式开打后的战斗时间); ≤0 表示已到或无。</summary>
        public float YuanyingETA;
        public bool YuanyingCome;
        public const float YuanyingDelay = 360f;      // 用户定: 6 分钟(旧 600)
        public const float FormationR = 22f, FormationMaxHp = 5000f;      // 邪修炼功用的阵, 防御不强
        /// <summary>阵内邪修每秒回复: 气血 6% / 法力 5%。</summary>
        public const float FormationHealK = .06f, FormationLingK = .05f;
        public Actor Yuanying;
        /// <summary>阵中筑基邪修齐齐突破结丹前剩余秒数(同元婴计时: 只计正式开打后的战斗时间); ≤0 表示已突破、阵已破或无。</summary>
        public float BreakthroughETA;
        public bool BrokeThrough;
        public const float BreakthroughDelay = 120f;      // 用户定: 2 分钟(旧 180)

        readonly HashSet<Actor> _formationHolders = new HashSet<Actor>();
        bool _warn120, _warn30; float _formationMergeT = -99;

        bool FormationActive => Formation != null && Formation.On && TownFightOn;
        static bool FormationSide(Actor A) => A != null && A.Team == Team.Enemy;

        /// <summary>SetupTownFight 开头调用: 每次开战/重来都复位; 只有离线剧情废城战才布阵。</summary>
        void SetupFormation(bool townFight)
        {
            Formation = null; YuanyingETA = 0; YuanyingCome = false; Yuanying = null; _warn120 = _warn30 = false; _formationMergeT = -99;
            BreakthroughETA = 0; BrokeThrough = false;
            _formationHolders.Clear();
            if (!townFight || !TownFightOn || Env.Kind != "mortal_town") return;
            Formation = new BloodFormation { On = true, C = new Vec3(0, 0, 0), R = FormationR, H = FormationR, MaxHp = FormationMaxHp, Hp = FormationMaxHp };
            YuanyingETA = YuanyingDelay; BreakthroughETA = BreakthroughDelay;
            // 固守: 五名筑基邪修全部守在阵中, 借血池炼功冲击结丹
            foreach (var A in Actors)
                if (A.Team == Team.Enemy && A.Kind == "town_raider") _formationHolders.Add(A);
        }

        static float HorizDist(Vec3 a, Vec3 b) { float dx = a.X - b.X, dz = a.Z - b.Z; return MathF.Sqrt(dx * dx + dz * dz); }

        /// <summary>Step 每帧(UpdateEnemies 之后): 阵内回血、受击闪光衰减、六分钟计时与元婴驾临。</summary>
        void UpdateFormation(float dt)
        {
            if (!TownFightOn) { if (Formation != null || YuanyingETA > 0 || BreakthroughETA > 0) { Formation = null; YuanyingETA = 0; BreakthroughETA = 0; _formationHolders.Clear(); } return; }
            var F = Formation;
            if (F != null)
            {
                F.HitFlash = MathF.Max(0, F.HitFlash - dt * 2.5f);
                if (Mode == GameMode.Fight)      // 血池本身是修炼之所: 阵罩破了池中照样回血
                    foreach (var A in Actors)
                    {
                        if (!FormationSide(A) || A.Dead || A.Gone || A.Phantom || !A.Evil || !F.Inside(A.Chest)) continue;
                        A.Hp = MathF.Min(A.MaxHp, A.Hp + A.MaxHp * StoryTune.TownHealK * dt);
                        A.Ling = MathF.Min(A.MaxLing, A.Ling + A.MaxLing * FormationLingK * dt);
                    }
            }
            if (Mode != GameMode.Fight || Ready > 0) return;
            var P = Player; if (P == null || P.Dead || (HasFoes && EAlive == 0)) return;      // 已胜/已败不再计时
            // 两分钟内未破阵: 阵中筑基邪修齐齐突破结丹初期
            if (BreakthroughETA > 0)
            {
                if (F == null || !F.On) BreakthroughETA = 0;
                else { BreakthroughETA -= dt; if (BreakthroughETA <= 0) { BreakthroughETA = 0; EvilBreakthrough(); } }
            }
            if (YuanyingCome || YuanyingETA <= 0) return;
            YuanyingETA -= dt;
            if (!_warn120 && YuanyingETA <= 120) { _warn120 = true; FormationWarnNow(120); }
            if (!_warn30 && YuanyingETA <= 30) { _warn30 = true; FormationWarnNow(30); }
            if (YuanyingETA <= 0) { YuanyingETA = 0; SpawnYuanying(); }
        }

        void FormationWarnNow(int left)
        {
            Events.FormationWarn(left);
            // 倒计时横幅(FormationWarn)和陆沉这句话已经够了, 不再另弹提示
            if (left >= 120) Events.Bark("陆沉", "有元婴往这边来了。顶多两盏茶。");
            else Events.Bark("陆沉", "那老怪到城外了！");
        }

        /// <summary>血阵两分钟未破: 场上所有活着的筑基邪修(town_raider)突破到结丹初期; 气血/法力按比例保留, 门派与法宝不变。</summary>
        public void EvilBreakthrough()
        {
            BreakthroughETA = 0; if (BrokeThrough) return;
            BrokeThrough = true; Actor first = null; int n = 0;
            foreach (var A in Actors)
            {
                if (A.Team != Team.Enemy || A.Kind != "town_raider" || A.Dead || A.Gone || A.Phantom || A.Realm >= 2) continue;
                float hk = A.MaxHp > 0 ? A.Hp / A.MaxHp : 1, lk = A.MaxLing > 0 ? A.Ling / A.MaxLing : 1, qk = A.MaxQi > 0 ? A.Qi / A.MaxQi : 1;
                A.Realm = 2; A.Stage = 0; ApplyRealm(A);
                A.Hp = A.MaxHp * hk; A.Ling = A.MaxLing * lk; A.Qi = A.MaxQi * qk;
                Burst(A.Chest, 0xe63243, 40, 10, 1f, 1.2f); Text(A.Chest, "突破结丹", "stun");
                if (first == null) first = A; n++;
            }
            if (n == 0) return;
            Events.EvilBreakthrough();
            DoShake(.5f); Sfx("cue");
            Events.Bark(first.Name, "哈，结丹了！这血池真是好东西。");
            Events.Bark("陆沉", "糟，他们借血池结了丹！");
            Events.Hint("邪修已突破结丹初期 · 速破大阵", 4f);
        }

        /// <summary>邪道元婴「血河老祖」从城外飞向血池。</summary>
        public Actor SpawnYuanying()
        {
            YuanyingCome = true; YuanyingETA = 0;
            var P = Player; Vec3 from = P != null ? P.Pos : new Vec3(0, 0, 150);
            float a = MathUtil.LookYaw(from.X, from.Z) + MathF.PI * .6f;      // 从玩家侧后方的城外来
            float x = MathF.Sin(a) * 150, z = MathF.Cos(a) * 150;
            var s = new ActorSpec
            {
                Kind = "xueying", Name = "血河老祖", Team = Team.Enemy, Realm = 3, Stage = 1, Evil = true, Fly = true, Look = "xueying", HbR = .5f, X = x, Y = 26, Z = z,
                Loadout = new Loadout { Swords = 0, Orb = 2, Pofog = 2, Guard = true, Qi = true, Blink = true, Mist = true, Blood = true },
                Ai = new AiState { Skill = .9f, Sense = true, CanFly = true, WantFly = true, Want = 9, AtkMin = 1.1f, AtkMax = 2.2f, Aggr = 1f, WaveP = 0, BeamP = .9f, PalmP = .5f, DefP = .9f, MistUse = true, Prefer = "player" },
            };
            var Y = SpawnUnit(s); Sects.Apply(Y, "fengyu", 3);
            for (int i = 0; i < Y.Gongfa.Count; i++) if (Y.Gongfa[i].Id == "wudu") Y.Gongfa[i] = new GongfaLv("wudu", GongfaAdvLv);      // 元婴老祖: 高级雾都心法(破雾/破雾掌范围、威力大增)
            EnsurePools(Y); ApplyRealm(Y); ResetActor(Y);
            Y.Fly = true; Y.OnGround = false; Y.Pos = new Vec3(x, 26, z); Y.Yaw = MathUtil.LookYaw(-x, -z); Y.Vel = new Vec3(-x, 0, -z).Normalized() * 8; UpdateBoxes(Y);
            Yuanying = Y; EAlive++;
            Events.YuanyingArrive(Y);
            Events.Bark("血河老祖", "哪来的小辈, 敢坏本座的血祭？"); Events.Bark("陆沉", "元婴老怪……来了！");
            DoShake(.6f); Sfx("cue");
            return Y;
        }

        /// <summary>UpdateEnemies 中 AiBrain.Think 之后: 守阵邪修的移动意图被夹在阵内(仍可向外出手)。</summary>
        void FormationSteer(Actor A)
        {
            if (!FormationActive || !_formationHolders.Contains(A) || A.Dead) return;
            var F = Formation; float r = F.R - 1.5f;
            float dx = A.Pos.X - F.C.X, dz = A.Pos.Z - F.C.Z, d = MathF.Sqrt(dx * dx + dz * dz);
            float hy = (A.Pos.Y - F.C.Y) * (F.R / F.H), d3 = MathF.Sqrt(d * d + hy * hy);
            var mv = A.Mv;
            if (d3 > r)
            {
                // 在阵外/贴着阵壁: 直接往阵心回(腾空时稍往下)
                Vec3 to = new Vec3(-dx, A.Fly ? MathF.Min(0, 4 - (A.Pos.Y - F.C.Y)) * .3f : 0, -dz);
                if (to.LengthSq < .0001f) to = new Vec3(0, -1, 0);
                A.Mv = to.Normalized();
            }
            else if (d3 > r - 3 && d3 > .01f)
            {
                // 靠近阵壁: 去掉向外的分量
                Vec3 n = new Vec3(dx, hy, dz) / d3; float out_ = mv.X * n.X + mv.Y * n.Y + mv.Z * n.Z;
                if (out_ > 0) A.Mv = mv - n * out_;
            }
        }

        /// <summary>MoveActor 末尾: 非邪道一方的修士碰到阵罩被推出(地面水平推, 空中沿球面法线推); 以身合剑撞阵 = 伤阵并结束合剑。</summary>
        void FormationPush(Actor A, bool merging)
        {
            if (!FormationActive || FormationSide(A) || A.Dead || A.Gone) return;
            var F = Formation; float rad = A.HbR + .05f, R = F.R + rad, k = F.R / F.H;
            float dx = A.Pos.X - F.C.X, dz = A.Pos.Z - F.C.Z, dyRaw = A.Pos.Y - F.C.Y, dy = MathF.Max(0, dyRaw) * k;
            float d2 = dx * dx + dy * dy + dz * dz; if (d2 >= R * R) return;
            float d = MathF.Sqrt(d2); Vec3 hit = A.Chest;
            if (!A.Fly || dy < 1.5f)
            {
                float hr = MathF.Sqrt(MathF.Max(0, R * R - dy * dy)), h = MathF.Sqrt(dx * dx + dz * dz);
                float nx = h > 1e-3f ? dx / h : 0, nz = h > 1e-3f ? dz / h : 1;
                A.Pos.X = F.C.X + nx * hr; A.Pos.Z = F.C.Z + nz * hr;
                float vin = A.Vel.X * nx + A.Vel.Z * nz; if (vin < 0) { A.Vel.X -= nx * vin; A.Vel.Z -= nz * vin; }
                float kin = A.Kb.X * nx + A.Kb.Z * nz; if (kin < 0) { A.Kb.X -= nx * kin; A.Kb.Z -= nz * kin; }
            }
            else
            {
                float nx = dx / d, ny = dy / d, nz = dz / d;
                A.Pos.X = F.C.X + nx * R; A.Pos.Z = F.C.Z + nz * R; A.Pos.Y = F.C.Y + ny * R / k;
                float vin = A.Vel.X * nx + A.Vel.Y * ny + A.Vel.Z * nz; if (vin < 0) A.Vel -= new Vec3(nx, ny, nz) * vin;
            }
            UpdateBoxes(A);
            if (merging && Time - _formationMergeT > .5f)
            {
                _formationMergeT = Time;
                DamageFormation(T.Sword.Dmg * 2f * A.St.Pow * A.St.SwordK * StructDmgK * 2f * StructRealmK(A), hit, A);
                A.MergeT = 0; A.BlinkCd = MathF.Max(A.BlinkCd, MergeCd);
                if (A.IsPlayer) { DoShake(.5f); Hitstop(.08f); }
            }
        }

        /// <summary>HitsCollider 采样点: 非邪道法宝撞上阵罩 → 伤阵、返回 true(结束飞行)。</summary>
        bool FormationWeaponHit(Weapon w, Vec3 p)
        {
            if (!FormationActive || w.Team == Team.Enemy || !Formation.Inside(p, w.R * .5f)) return false;
            float dmg = w.Dmg * StructDmgK * (w.Kind == WeaponKind.Wave ? 2f : 1f) * (w.Name == YoumingName ? 1f : StructRealmK(w.Owner));
            DamageFormation(dmg, p, w.Owner);
            return true;
        }

        /// <summary>对血池大阵造成伤害(其他来源也可直接调用)。耐久归零 = 阵破。</summary>
        public void DamageFormation(float dmg, Vec3 at, Actor by = null)
        {
            var F = Formation; if (F == null || !F.On || dmg <= 0) return;
            F.Hp -= dmg; F.HitFlash = 1;
            Events.FormationHit(at, dmg);
            Burst(at, 0xc4122a, 6, 5, .35f, .5f);
            if (F.Hp <= 0) BreakFormation();
        }

        void BreakFormation()
        {
            var F = Formation; if (F == null || !F.On) return;
            F.Hp = 0; F.On = false; F.HitFlash = 1; _formationHolders.Clear(); BreakthroughETA = 0;
            Events.FormationBroken(F.C);
            Burst(F.C + new Vec3(0, 3, 0), 0xe63243, 60, 18, 1.2f, 1.6f); DoShake(.8f); Sfx("shatter");
            Actor shock = null; foreach (var A in Actors) if (A.Team == Team.Enemy && A.Evil && !A.Dead && !A.Gone && !A.Phantom && A.Kind == "town_raider") { shock = A; break; }
            if (shock != null) Events.Bark(shock.Name, "血阵……血阵被破了？！");
            Events.Bark("陆沉", "阵破了——杀！");
        }
    }
}
