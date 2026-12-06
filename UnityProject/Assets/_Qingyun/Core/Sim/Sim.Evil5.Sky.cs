using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    // 邪道第五章「皇城」· 远空斗法与余波(设计见 Docs/SETTINGS_邪道第五章·皇城.md 第七节)。
    // 远空: 五位元婴(攻方三位: 雾都 / 冥约会 / 修罗场; 守方两位: 天衍阁 / 龙虎坛)在北面远空斗法, 不下场、不进可达范围、不是目标, 只画在天上。
    //   三打二没立刻分出胜负, 是因为天衍阁钟衍之借着护国大阵的力: 阵眼每碎一座, SkyTilt 涨 1/3, 交锋线向守方推一截; 大阵一破 SkyTilt = 1。
    //   时限 TIME_LIMIT(远空分出胜负 → 正道元婴回援)含义与数值不变。
    // 余波: 每隔 20~35 秒(前期稀、后期密)一道招式的余波落到战场 —— 先预警 WARN 秒(天上亮一下 + 地面范围), 再结算。不分敌我:
    //   修士受伤并被震开, 凡人(Realm 0, 含别的文件放的凡人兵)直接倒下; 正阳门门扇与墙头器械也挨一下(大阵在时罩内的落点被大阵接住)。
    //   种类: 0 血雾(雾都裴夜阑, 圆, 落地后留一团持续掉血的雾) / 1 拳罡(修罗场伍烈, 小圆, 重伤 + 击飞) / 2 雷光(龙虎坛卓鸣霄, 一道直线)。
    //   落点按「战团密集处 / 墨寒附近 / 空地」加权随机, 用开局从关卡随机源分出的 ShockRng(同一种子可复现)。
    // 预警圈公开在 Evil5.ShockWarn(位置、半径/长宽、剩余预警时间、种类), 别的代码(凡人兵)据此散开; 修士 AI 与离线代打用 Evil5ShockFlee 躲。

    /// <summary>远空五位元婴与余波数值(静态字段: 离线可改)。</summary>
    public static class E5Sky
    {
        public sealed class Yuan { public string Name, Title, Sect, Art; public bool Atk; public uint Color; }
        /// <summary>0..2 攻方(雾都 / 冥约会 / 修罗场), 3..4 守方(天衍阁 / 龙虎坛)。</summary>
        public static readonly Yuan[] Five =
        {
            new Yuan { Name = "裴夜阑", Title = "雾都血伯", Sect = "wudu", Atk = true, Art = "汲血成雾, 一片血雾里人人掉血", Color = 0xc8101e },
            new Yuan { Name = "岑骸", Title = "冥约会典契", Sect = "mingyue", Atk = true, Art = "按契约放出骨军影军, 一股一股往前涌", Color = 0xb8c8a0 },
            new Yuan { Name = "伍烈", Title = "修罗场百胜擂主", Sect = "xiuluo", Atk = true, Art = "空手拳罡, 以伤换伤, 越打越凶", Color = 0xff7a20 },
            new Yuan { Name = "钟衍之", Title = "天衍阁副阁主", Sect = "tianyan", Atk = false, Art = "借护国大阵起光幕, 一人挡三家", Color = 0xffd060 },
            new Yuan { Name = "卓鸣霄", Title = "龙虎坛掌箓真人", Sect = "longhu", Atk = false, Art = "五雷法, 一道道雷光劈下来", Color = 0x8fd0ff },
        };
        /// <summary>远空斗法的中心(Core 坐标, 北面天上, 远在可达范围之外)。</summary>
        public static readonly Vec3 C = new Vec3(0, 215, -560);
        /// <summary>余波: 第一道的时刻、间隔(前期 GAP_LO~GAP_HI 秒, 后期整体提前 GAP_LATE 秒)、预警秒数。</summary>
        public static float FIRST = 24f, GAP_LO = 28f, GAP_HI = 35f, GAP_LATE = 8f, WARN = 2f;
        /// <summary>拳罡: 半径 / 中心伤害 / 边缘伤害比例 / 水平击退 / 上抛 / 对门扇器械的伤害。</summary>
        public static float FIST_R = 7f, FIST_DMG = 72f, FIST_EDGE = .65f, FIST_KB = 18f, FIST_UP = 7f, FIST_STRUCT = 1400f;
        /// <summary>血雾: 半径 / 落地一下的伤害 / 雾里每秒伤害 / 雾留多久 / 对门扇器械的伤害。</summary>
        public static float FOG_R = 9f, FOG_DMG = 45f, FOG_DPS = 6f, FOG_T = 6f, FOG_STRUCT = 300f;
        /// <summary>雷光: 长 / 宽 / 伤害 / 击退 / 硬直 / 对门扇器械的伤害。</summary>
        public static float BOLT_LEN = 64f, BOLT_W = 3.2f, BOLT_DMG = 55f, BOLT_KB = 8f, BOLT_STUN = .4f, BOLT_STRUCT = 700f;
        /// <summary>落点权重: 战团密集处 / 墨寒附近(5~14 米, 不正砸头顶); 其余为空地。</summary>
        public static float W_CROWD = .5f, W_PLAYER = .25f;
        /// <summary>余波只落在这个范围里(外城到皇城南半, 都在可走范围内)。</summary>
        public static float AREA_X = 110f, AREA_Z0 = -60f, AREA_Z1 = 215f;
        /// <summary>高于地面多少米就不受余波(高空飞着的)。</summary>
        public static float HIT_H = 35f;
        /// <summary>元婴掠空(策划 2026-12-06「远天交战的元婴修士要时不时掠过头顶很高处, 发出音爆和余波」):
        /// 第一次的时刻 / 间隔 / 掠过一趟的秒数 / 离地高度 / 航线全长(全长 ÷ 秒数 = 400 米每秒, 过音速)/ 过顶点离墨寒的水平偏移上限。
        /// 过顶那一刻音爆(震屏 + 闷响, 不伤人), 同时落下一道余波(起飞即预警, 种类按掠过的两位元婴的路数; 走原有的余波结算, 不分敌我)。</summary>
        public static float FLY_FIRST = 70f, FLY_GAP_LO = 55f, FLY_GAP_HI = 80f, FLY_DUR = 3.5f, FLY_H = 160f, FLY_SPAN = 1400f, FLY_OFF = 25f;
        /// <summary>音爆: 离过顶点多远(水平)内震屏。</summary>
        public static float BOOM_R = 220f;
        /// <summary>
        /// 阵法核心的能量大半拿去加持钟衍之(策划 2026-12-06): 大阵破后 SkyTilt = 1, 核心每掉一成再加 CORE_TILT 的一成(核心毁尽 = 1 + CORE_TILT, 交锋线再往东推 CORE_TILT × 56 米)。
        /// 核心毁掉: 远空的两位正道元婴脱离战场向东遁走 —— 初速 FLEE_V 米/秒、加速度 FLEE_A、每秒升高 FLEE_UP 米(两秒多就飞出一千米外)。
        /// </summary>
        public static float CORE_TILT = .6f, FLEE_V = 80f, FLEE_A = 260f, FLEE_UP = 30f;
    }

    /// <summary>一道余波(预警中)。Kind 0 血雾 / 1 拳罡 / 2 雷光; Src = 哪位元婴(E5Sky.Five 下标); 线状的 Dir 为水平单位向量。</summary>
    public sealed class E5Shock
    {
        public int Kind, Src; public Vec3 Pos, Dir; public float R, Len, WarnT, WarnMax; public bool Absorbed;
        /// <summary>点是否在范围内(水平; pad 外扩)。</summary>
        public bool Covers(Vec3 p, float pad)
        {
            float dx = p.X - Pos.X, dz = p.Z - Pos.Z;
            if (Kind != 2) return dx * dx + dz * dz <= (R + pad) * (R + pad);
            float along = dx * Dir.X + dz * Dir.Z, side = -dx * Dir.Z + dz * Dir.X;
            return MathF.Abs(along) <= Len * .5f + pad && MathF.Abs(side) <= R + pad;
        }
        /// <summary>出圈方向(水平单位向量)。</summary>
        public Vec3 Away(Vec3 p)
        {
            float dx = p.X - Pos.X, dz = p.Z - Pos.Z;
            if (Kind == 2) { float side = -dx * Dir.Z + dz * Dir.X; float s = side >= 0 ? 1 : -1; return new Vec3(-Dir.Z * s, 0, Dir.X * s); }
            float l = MathF.Sqrt(dx * dx + dz * dz); return l > .05f ? new Vec3(dx / l, 0, dz / l) : new Vec3(1, 0, 0);
        }
    }

    /// <summary>落下的血雾(持续 T 秒)。</summary>
    public sealed class E5Fog { public Vec3 Pos; public float R, T, Tick; }

    /// <summary>已结算的余波(给画面: 落地闪光 / 冲击波)。</summary>
    public struct E5ShockFx { public int Kind, Src; public Vec3 Pos, Dir; public float R, Len, T; public bool Absorbed; }

    public partial class Sim
    {
        /// <summary>远空第 i 位元婴此刻的位置(Core 坐标)。攻方在西、守方在东, 交锋线随 SkyTilt 向东推。画面与余波的出处都用它。</summary>
        public Vec3 Evil5SkyPos(int i, float t)
        {
            float tilt = Evil5 != null ? Evil5.SkyTilt : 0;
            bool atk = i < 3; int k = atk ? i : i - 3;
            float front = -18f + 56f * tilt;
            float ph = t * (.37f + .06f * i) + i * 1.7f;
            float bx = atk ? front - 30 - k * 20 : front + 34 + k * 26 * MathF.Max(.3f, 1 - .35f * tilt);
            var p = E5Sky.C + new Vec3(bx + MathF.Cos(ph) * 18, (k - 1) * 22 + MathF.Sin(ph * 1.3f) * 12, MathF.Sin(ph) * 26 + (atk ? k * 12 : -k * 14));
            float flee = Evil5 != null && Evil5.SkyFleeT >= 0 ? MathF.Max(0, t - Evil5.SkyFleeT) : 0;
            if (!atk && flee > 0) p += new Vec3(E5Sky.FLEE_V * flee + .5f * E5Sky.FLEE_A * flee * flee, E5Sky.FLEE_UP * flee, -k * 20f * flee);      // 核心毁了: 正道元婴向东遁走
            return p;
        }

        void SkyStart()
        {
            var E = Evil5; E.ShockRng = new Rng(1 + (int)(Rng.Next() * 999983)); E.NextShockT = E5Sky.FIRST; E.SkyTilt = 0; E.SkyFleeT = -1;
            E.FlyRng = new Rng(7 + (int)(E.ShockRng.Next() * 999983)); E.NextFlyT = E5Sky.FLY_FIRST; E.FlyA = E.FlyD = -1; E.FlyT0 = -99; E.BoomT = -99;
        }

        /// <summary>掠空中第 i 位(0 = 追的攻方, 1 = 前面的守方)此刻的位置; 不在飞返回 false。画面读。</summary>
        public bool Evil5FlyPos(int i, out Vec3 p)
        {
            var E = Evil5; p = default; if (E == null || E.FlyA < 0) return false;
            float u = (Time - E.FlyT0) / E5Sky.FLY_DUR; if (u < 0 || u > 1) return false;
            var d = E.FlyP1 - E.FlyP0; var side = new Vec3(-d.Z, 0, d.X).Normalized();
            float lead = i == 1 ? .035f : 0;      // 守方在前, 攻方咬在后面
            p = Vec3.Lerp(E.FlyP0, E.FlyP1, MathF.Min(1, u + lead)) + side * ((i == 1 ? 9f : -9f) * MathF.Sin(u * 9f)) + new Vec3(0, MathF.Sin(u * 13f + i) * 6f, 0);
            return true;
        }

        /// <summary>
        /// 元婴掠空: 隔一阵, 远空捉对的一攻一守追逐着从战场头顶高空掠过(过顶点在墨寒附近)。起飞时按过顶时刻排一道余波(预警 = 起飞到过顶的时间),
        /// 过顶那一刻音爆(震屏 + 闷响)。时限到或胜负已分就不再起飞。只用 FlyRng(不打乱 ShockRng 的余波序列)。
        /// </summary>
        void FlyTick()
        {
            var E = Evil5;
            if (E.FlyA >= 0)
            {
                float u = (Time - E.FlyT0) / E5Sky.FLY_DUR;
                if (!E.FlyBoomed && u >= .5f)
                {
                    E.FlyBoomed = true; E.BoomT = Time; E.BoomPos = Vec3.Lerp(E.FlyP0, E.FlyP1, .5f);
                    var P = Player; if (P != null && !P.Dead && FlatDist(P.Pos, E.BoomPos) < E5Sky.BOOM_R) DoShake(.65f);
                    Sfx("wave");
                }
                if (u > 1) E.FlyA = E.FlyD = -1;
            }
            if (Mode != GameMode.Fight || Ready > 0 || EvilFailed || E.Won || E.FlyA >= 0 || FightT < E.NextFlyT) return;
            var R = E.FlyRng; E.NextFlyT = FightT + R.Range(E5Sky.FLY_GAP_LO, E5Sky.FLY_GAP_HI);
            E.FlyA = Math.Min(2, (int)(R.Next() * 3)); E.FlyD = 3 + Math.Min(1, (int)(R.Next() * 2)); E.FlyCount++;
            var Pl = Player; Vec3 o = Pl != null && !Pl.Dead ? Pl.Pos : CityPlan.Eyes[1];
            float oa = R.Next() * 6.2832f, od = R.Range(0f, E5Sky.FLY_OFF); o = new Vec3(o.X + MathF.Cos(oa) * od, 0, o.Z + MathF.Sin(oa) * od);
            float ang = R.Next() * 6.2832f; var dir = new Vec3(MathF.Cos(ang), 0, MathF.Sin(ang));
            float h = MathF.Max(0, Env.TerrainH(o.X, o.Z)) + E5Sky.FLY_H;
            E.FlyP0 = new Vec3(o.X, h, o.Z) - dir * (E5Sky.FLY_SPAN * .5f); E.FlyP1 = new Vec3(o.X, h, o.Z) + dir * (E5Sky.FLY_SPAN * .5f);
            E.FlyT0 = Time; E.FlyBoomed = false;
            // 余波: 种类按掠过的两位(雾都 → 血雾, 冥约会 / 修罗场 → 拳罡, 天衍阁 / 龙虎坛 → 雷光)挑一位; 落在过顶点正下方附近, 过顶那一刻落地
            int src = R.Next() < .5f ? E.FlyA : E.FlyD; int kind = src == 0 ? 0 : src <= 2 ? 1 : 2;
            var s = new E5Shock { Kind = kind, Src = src, WarnT = E5Sky.FLY_DUR * .5f, WarnMax = E5Sky.FLY_DUR * .5f };
            s.R = kind == 0 ? E5Sky.FOG_R : kind == 1 ? E5Sky.FIST_R : E5Sky.BOLT_W * .5f; s.Len = kind == 2 ? E5Sky.BOLT_LEN : 0; s.Dir = dir;      // 雷光顺着航线劈一道
            float gx = MathUtil.Clamp(o.X, -E5Sky.AREA_X, E5Sky.AREA_X), gz = MathUtil.Clamp(o.Z, E5Sky.AREA_Z0, E5Sky.AREA_Z1);
            s.Pos = new Vec3(gx, MathF.Max(0, Env.TerrainH(gx, gz)), gz); s.Absorbed = E.DomeOn && CityPlan.InDome(new Vec3(gx, 2, gz));
            E.ShockWarn.Add(s); E.ShockCount++;
            if (E.FlyCount == 1 && Pl != null && !Pl.Dead) E5Hint("远空的元婴追打着掠过头顶——余波要落下来了", 3f);
        }

        // ================= 每帧 =================
        void SkyTick(float dt)
        {
            var E = Evil5;
            float tilt = E.Phase >= 1 ? 1f + E5Sky.CORE_TILT * (1 - CoreIntegrity) : E.EyesDown / 3f; E.SkyTilt += (tilt - E.SkyTilt) * MathF.Min(1, dt * .6f);      // 阵眼一碎, 远空局面慢慢倾过去; 破阵后核心越伤越往守方推
            // 预警 → 结算
            for (int i = E.ShockWarn.Count - 1; i >= 0; i--)
            {
                var s = E.ShockWarn[i]; s.WarnT -= dt;
                if (s.WarnT <= 0) { E.ShockWarn.RemoveAt(i); ResolveShock(s); }
            }
            // 血雾
            for (int i = E.Fogs.Count - 1; i >= 0; i--)
            {
                var f = E.Fogs[i]; f.T -= dt; f.Tick -= dt;
                if (f.T <= 0) { E.Fogs.RemoveAt(i); continue; }
                if (f.Tick > 0) continue; f.Tick = .5f;
                for (int j = 0; j < Actors.Count; j++)
                {
                    var a = Actors[j]; if (a.Dead || a.Gone || a.Phantom) continue;
                    float dx = a.Pos.X - f.Pos.X, dz = a.Pos.Z - f.Pos.Z; if (dx * dx + dz * dz > (f.R + a.HbR) * (f.R + a.HbR) || a.Pos.Y - f.Pos.Y > E5Sky.HIT_H) continue;
                    if (a.Realm == 0 && !a.IsPlayer) { MortalDown(a, f.Pos); continue; }
                    ShockHurt(a, E5Sky.FOG_DPS * .5f, f.Pos, 0, 0, true);
                }
            }
            FlyTick();      // 元婴掠空(音爆 + 余波)
            if (Mode != GameMode.Fight || Ready > 0 || EvilFailed || E.Won) return;
            if (FightT < E.NextShockT) return;
            float prog = MathUtil.Clamp(MathF.Max(FightT / E5.TIME_LIMIT, E.Phase / 2f), 0, 1);
            E.NextShockT = FightT + E.ShockRng.Range(E5Sky.GAP_LO, E5Sky.GAP_HI) - E5Sky.GAP_LATE * prog;
            var sh = PickShock(); E.ShockWarn.Add(sh); E.ShockCount++;
            if (!E.ShockHinted && Player != null && !Player.Dead) { E.ShockHinted = true; E5Hint("远空的余波要落下来了——地上亮圈的地方，快躲开", 3.5f); }
        }

        /// <summary>挑下一道余波(种类 / 出处 / 落点)。种类按远空局面加权: 攻方占上风(SkyTilt 大)时漏下来的多是攻方的招。只用 ShockRng。</summary>
        public E5Shock PickShock()
        {
            var E = Evil5; var R = E.ShockRng; float tilt = E.SkyTilt;
            float wFog = 1 + tilt * .5f, wFist = 1 + tilt * .5f, wBolt = 1.4f - tilt * .6f, r = R.Next() * (wFog + wFist + wBolt);
            int kind = r < wFog ? 0 : r < wFog + wFist ? 1 : 2;
            var s = new E5Shock { Kind = kind, Src = kind == 0 ? 0 : kind == 1 ? 2 : 4, WarnT = E5Sky.WARN, WarnMax = E5Sky.WARN };
            s.R = kind == 0 ? E5Sky.FOG_R : kind == 1 ? E5Sky.FIST_R : E5Sky.BOLT_W * .5f; s.Len = kind == 2 ? E5Sky.BOLT_LEN : 0;
            float ang = R.Next() * 6.2832f; s.Dir = new Vec3(MathF.Cos(ang), 0, MathF.Sin(ang));
            Vec3 p = default; bool inDome = true;
            for (int tries = 0; tries < 4 && inDome; tries++)
            {
                float w = R.Next(); var P = Player;
                if (w < E5Sky.W_CROWD) p = CrowdSpot(R);
                else if (w < E5Sky.W_CROWD + E5Sky.W_PLAYER && P != null && !P.Dead) { float a = R.Next() * 6.2832f, d = R.Range(5f, 14f); p = new Vec3(P.Pos.X + MathF.Cos(a) * d, 0, P.Pos.Z + MathF.Sin(a) * d); }
                else p = new Vec3(R.Range(-E5Sky.AREA_X, E5Sky.AREA_X), 0, R.Range(E5Sky.AREA_Z0, E5Sky.AREA_Z1));
                p.X = MathUtil.Clamp(p.X, -E5Sky.AREA_X, E5Sky.AREA_X); p.Z = MathUtil.Clamp(p.Z, E5Sky.AREA_Z0, E5Sky.AREA_Z1);
                inDome = E.DomeOn && CityPlan.InDome(new Vec3(p.X, 2, p.Z));
            }
            p.Y = MathF.Max(0, Env.TerrainH(p.X, p.Z)); s.Pos = p; s.Absorbed = inDome;      // 四次都落在罩里: 大阵接住(只闪一下)
            return s;
        }

        /// <summary>战团最密的地方: 随机抽 8 个在场的人, 取 12 米内人最多的那个附近。</summary>
        Vec3 CrowdSpot(IRng R)
        {
            int n = Actors.Count; Vec3 best = CityPlan.Eyes[1]; int bc = -1;
            for (int k = 0; k < 8 && n > 0; k++)
            {
                var a = Actors[Math.Min(n - 1, (int)(R.Next() * n))]; if (a.Dead || a.Gone || a.Phantom) continue;
                int c = 0; for (int j = 0; j < n; j++) { var b = Actors[j]; if (b.Dead || b.Gone) continue; float dx = b.Pos.X - a.Pos.X, dz = b.Pos.Z - a.Pos.Z; if (dx * dx + dz * dz < 144) c++; }
                if (c > bc) { bc = c; best = a.Pos; }
            }
            return new Vec3(best.X + R.Range(-3f, 3f), 0, best.Z + R.Range(-3f, 3f));
        }

        /// <summary>立即结算一道余波(测试也直接调)。</summary>
        public void ResolveShock(E5Shock s)
        {
            var E = Evil5;
            for (int i = E.ShockFx.Length - 1; i > 0; i--) E.ShockFx[i] = E.ShockFx[i - 1];
            E.ShockFx[0] = new E5ShockFx { Kind = s.Kind, Src = s.Src, Pos = s.Pos, Dir = s.Dir, R = s.R, Len = s.Len, T = Time, Absorbed = s.Absorbed };
            E.LastShockT = Time;
            var P = Player; if (P != null && !P.Dead && FlatDist(P.Pos, s.Pos) < 60) DoShake(s.Kind == 1 ? .7f : .45f);
            Sfx(s.Kind == 2 ? "clash" : "shatter");
            if (s.Absorbed) { E.DomeFlash = 1; Events.SealHit(s.Pos + new Vec3(0, 30, 0), 0); return; }
            int col = s.Kind == 0 ? 0xc01020 : s.Kind == 1 ? 0xff9a40 : 0xb0e0ff;
            Burst(s.Pos + new Vec3(0, 1, 0), col, 60, s.Kind == 1 ? 16 : 10, 1.2f, 1.6f);
            if (s.Kind == 0) E.Fogs.Add(new E5Fog { Pos = s.Pos, R = s.R, T = E5Sky.FOG_T, Tick = .5f });
            // —— 人: 不分敌我 ——
            for (int i = 0; i < Actors.Count; i++)
            {
                var a = Actors[i]; if (a.Dead || a.Gone || a.Phantom) continue;
                if (a.Pos.Y - s.Pos.Y > E5Sky.HIT_H || !s.Covers(a.Pos, a.HbR)) continue;
                if (a.Realm == 0 && !a.IsPlayer) { MortalDown(a, s.Pos); continue; }      // 凡人: 直接倒下
                if (s.Kind == 0) ShockHurt(a, E5Sky.FOG_DMG, s.Pos, 4f, 0, false);
                else if (s.Kind == 1) { float d = FlatDist(a.Pos, s.Pos) / s.R; ShockHurt(a, E5Sky.FIST_DMG * (1 - (1 - E5Sky.FIST_EDGE) * MathUtil.Clamp(d, 0, 1)), s.Pos, E5Sky.FIST_KB, E5Sky.FIST_UP, false); }
                else { var side = s.Away(a.Pos); ShockHurt(a, E5Sky.BOLT_DMG, a.Pos - side, E5Sky.BOLT_KB, 0, false); if (!a.Dead) a.Stagger = MathF.Max(a.Stagger, E5Sky.BOLT_STUN); }
            }
            // —— 门扇 / 器械(阵眼不受: 只有邪道的手段算数) ——
            float sd = s.Kind == 0 ? E5Sky.FOG_STRUCT : s.Kind == 1 ? E5Sky.FIST_STRUCT : E5Sky.BOLT_STRUCT;
            if (E.Door != null && E.Door.State != StructState.Destroyed && s.Covers(new Vec3(E.Door.X, 0, E.Door.Z), 4f)) { DamageStructure(E.Door, sd, null); Events.StructureHit(E.Door, s.Pos, null); }
            foreach (var m in E.Machines) if (m.Alive && m.Muzzle.Y - s.Pos.Y < E5Sky.HIT_H && s.Covers(m.Muzzle, 3f)) DamageStructure(m.S, sd, null);
        }

        /// <summary>余波伤人: 先扣护体真气, 不看无敌帧(箭雨/刀光刚打过也照样挨); kb 水平震开, up 上抛。</summary>
        void ShockHurt(Actor B, float dmg, Vec3 from, float kb, float up, bool quiet)
        {
            if (B.Dead || (B.IsPlayer && T.God)) return;
            if (IsE5Swarm(B)) { E5SwarmHurt(B, dmg * E5AreaUnits(B, 99f)); return; }      // 血蝠群: 掉多少血死多少只(Sim.Evil5.Bats.cs); 母舰兵马队整队都在余波里, 每只各吃一份(Sim.Evil5.Troops.cs)
            B.QiHitT = Time;
            if (B.Qi > 0) { float ab = MathF.Min(B.Qi, dmg); B.Qi -= ab; dmg -= ab; if (!quiet && (B.IsPlayer || B.Team == Team.Enemy)) Text(B.Chest, ((int)MathUtil.JsRound(MathF.Max(1, ab))).ToString(), "qi"); if (B.Qi <= .001f) { B.Qi = 0; if (!quiet) Text(B.Chest, "真气破", "stun"); } }
            if (dmg > 1e-3f)
            {
                B.Hp -= dmg;
                if (B.IsPlayer || B.Team == Team.Enemy) Text(B.Chest, ((int)MathUtil.JsRound(MathF.Max(1, dmg))).ToString(), B.IsPlayer ? "hurt" : "crit");
                if (B.IsPlayer) { DoShake(.5f); Sfx("hurt"); }
            }
            var d = B.Pos - from; d.Y = 0; if (kb > 0 && d.LengthSq > 1e-4f) B.Kb += d.Normalized() * kb;
            if (up > 0) { B.OnGround = false; B.Vy = MathF.Max(B.Vy, up); }
            if (B.Hp <= 0)
            {
                B.Hp = 0;
                if (B.IsPlayer) { B.Dead = true; Mode = GameMode.Dead; Events.PlayerDefeated(); }
                else KillActor(B);
            }
        }

        /// <summary>凡人被余波震倒(轻量: 不顿帧, 几十人一起倒也不卡)。</summary>
        void MortalDown(Actor a, Vec3 from)
        {
            a.Hp = 0; a.Dead = true; a.ShieldUp = false;
            var d = a.Pos - from; d.Y = 0; if (d.LengthSq > 1e-4f) a.Kb += d.Normalized() * 6f;
            Events.ActorKilled(a);
        }

        /// <summary>
        /// 躲余波: p 在某道预警(已亮了 react 秒以上)或血雾的范围里 → true, dir = 出圈方向(水平单位向量)。修士 AI / 凡人 / 离线代打共用。
        /// </summary>
        public bool Evil5ShockFlee(Vec3 p, float pad, float react, out Vec3 dir)
        {
            dir = Vec3.Zero; if (!Evil5On) return false; var E = Evil5;
            foreach (var s in E.ShockWarn) if (!s.Absorbed && s.WarnMax - s.WarnT >= react && p.Y - s.Pos.Y < E5Sky.HIT_H && s.Covers(p, pad)) { dir = s.Away(p); return true; }
            foreach (var f in E.Fogs) { float dx = p.X - f.Pos.X, dz = p.Z - f.Pos.Z; float l2 = dx * dx + dz * dz; if (l2 < (f.R + pad) * (f.R + pad)) { float l = MathF.Sqrt(l2); dir = l > .05f ? new Vec3(dx / l, 0, dz / l) : new Vec3(1, 0, 0); return true; } }
            return false;
        }

        /// <summary>SiegeDrive 末尾: 修士 AI 看见预警就往圈外跑(反应时间随技巧: .25~.85 秒), 法力够就冲刺。</summary>
        void SkyDodge(Actor A)
        {
            float sk = A.Ai != null ? A.Ai.Skill : .5f;
            if (!Evil5ShockFlee(A.Pos, A.HbR + 1.5f, .25f + (1 - sk) * .6f, out var fl)) return;
            A.Mv = new Vec3(fl.X, A.Fly ? MathF.Max(A.Mv.Y, 0) : 0, fl.Z); A.WantDash = A.Ling > A.MaxLing * .25f; A.WantLand = false;
        }
    }
}
