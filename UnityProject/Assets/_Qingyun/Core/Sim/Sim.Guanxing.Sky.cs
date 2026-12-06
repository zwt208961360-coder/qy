using System;

namespace Qingyun.Core
{
    // 正道第六章「酣战」观星楼 · 远天元婴斗法(设计见 Docs/SETTINGS_正道第六章·酣战.md 第六之二节)。
    // 观星楼自己的一套简化版(不碰皇城的 Sim.Evil5.Sky.cs): 同一场皇城之战的远空, 五位元婴(攻方 雾都裴夜阑 / 冥约会岑骸 / 修罗场伍烈, 守方 天衍阁钟衍之 / 龙虎坛卓鸣霄)在北面远天斗法。
    // 干扰: 霍蚀在楼顶转浑天仪(守着仪、没撒手, 见 Sim.GxChanneling)的每一秒都在扰乱护国大阵的星枢, 远天的交锋线(Edge)就往邪道那边推一点;
    //   一层的龙虎坛高功守着法坛时镇住星枢, 推得慢一半(建议); 霍蚀死了, 星枢复位, 正道元婴借大阵反扑, 交锋线慢慢推回来。
    //   Edge: -1 正道占尽上风 … 0 相持 … +1 邪道占尽上风。胜负分出(或陆沉倒下)那一刻的 Edge 就是本关的远天结果(GxSkyResult), 留给主线世界账本。
    //   默认不改本关胜负(建议)。
    // 余波: 隔一阵, 一攻一守两位元婴追打着从楼顶高空掠过 —— 飞离原位、过顶、再飞回原位(位置连续, 不瞬移); 过顶那一刻音爆(震屏 + 闷响)和一圈圈烈风(只是画面)。一律不伤人、不推人。

    /// <summary>远天斗法与掠空的数值(静态字段: 离线可改)。</summary>
    public static class GxSkyTune
    {
        public static readonly string[] Names = { "裴夜阑", "岑骸", "伍烈", "钟衍之", "卓鸣霄" };
        public static readonly string[] SectIds = { "wudu", "mingyue", "xiuluo", "tianyan", "longhu" };
        /// <summary>0..2 攻方(邪道), 3..4 守方(正道)。</summary>
        public static bool Evil(int i) => i < 3;
        /// <summary>远天斗法的中心(Core 坐标, 楼的北面高空, 远在可达范围外)。</summary>
        public static Vec3 C = new Vec3(0, 200, -560);
        /// <summary>
        /// 交锋进度(建议): 霍蚀转仪时每秒 +JamRate(满 1 要 240 秒); 高功守坛镇星枢时 ×AltarK; 霍蚀死后每秒 −BackRate。交锋线在远天横移 Front × Edge 米。
        /// VerdictK: |Edge| 过这个数才算一边占上风, 否则「相持」。
        /// </summary>
        public static float JamRate = 1f / 240f, AltarK = .5f, BackRate = 1f / 120f, Front = 40f, VerdictK = .34f;
        /// <summary>
        /// 掠空: 第一次的时刻 / 间隔 / 一趟总秒数(飞离原位 OUT、过顶、飞回原位 BACK 各占的比例) / 过顶高度 / 过顶那段航线长 / 过顶点离楼心的水平偏移上限 / 追的一方落后多少米。
        /// </summary>
        public static float FLY_FIRST = 45f, FLY_GAP_LO = 50f, FLY_GAP_HI = 75f, FLY_DUR = 10f, FLY_OUT = .35f, FLY_BACK = .35f, FLY_H = 170f, FLY_SPAN = 1000f, FLY_OFF = 40f, FLY_LAG = 30f;
        /// <summary>音爆: 离过顶点多远(水平)内震屏 / 烈风圈数 / 每圈间隔秒(画面读)。</summary>
        public static float BOOM_R = 250f, WIND_GAP = .35f; public static int WIND_RINGS = 3;
    }

    /// <summary>观星楼远天斗法的状态。</summary>
    public sealed class GxSkyState
    {
        /// <summary>交锋线(-1 正道 … +1 邪道) / 累计干扰秒(按镇星枢折算后) / 此刻在干扰 / 此刻被法坛镇着 / 已定(胜负分出) / 定下的结果。</summary>
        public float Edge, Jam; public bool Jamming, Pressed, Final; public float Result;
        public Rng R;
        /// <summary>掠空: 下一趟的开战秒数 / 掠空的攻方、守方下标(不在飞 = -1) / 趟数 / 起飞时刻 / 过顶航线两端 / 航向。</summary>
        public float NextFlyT; public int FlyA = -1, FlyD = -1, FlyN; public float FlyT0 = -99; public Vec3 FlyP0, FlyP1, FlyDir; public bool FlyBoomed;
        /// <summary>音爆: 时刻 / 位置 / 次数(画面据此放白闪与烈风圈)。</summary>
        public float BoomT = -99; public Vec3 BoomPos; public int BoomN;
    }

    public partial class Sim
    {
        public GxSkyState GxSkyS;

        /// <summary>本关的远天结果(留给世界账本): -1 正道占尽上风 … +1 邪道占尽上风。胜负分出后不再变。</summary>
        public float GxSkyResult => GxSkyS == null ? 0 : GxSkyS.Final ? GxSkyS.Result : GxSkyS.Edge;
        /// <summary>远天结果的说法: evil 邪道占上风 / even 相持 / right 正道占上风。</summary>
        public string GxSkyVerdict { get { float e = GxSkyResult; return e >= GxSkyTune.VerdictK ? "evil" : e <= -GxSkyTune.VerdictK ? "right" : "even"; } }

        void GxSkyStart() { GxSkyS = new GxSkyState { R = new Rng(20261207), NextFlyT = GxSkyTune.FLY_FIRST }; }      // 固定种子: 不动关卡随机源(不改原有的开局随机序列)

        /// <summary>每帧(UpdateGuanxing 钩子): 干扰推交锋线; 掠空、音爆。</summary>
        void GxSkyTick(float dt)
        {
            var S = GxSkyS; var G = Gx; if (S == null || G == null) return;
            if (!S.Final)
            {
                var D = G.Deputy; var E = GxEsc;
                S.Jamming = GxChanneling;
                var Pr = E?.Priest;
                S.Pressed = Pr != null && !Pr.Dead && !Pr.Gone && E.Altar != null && !E.Altar.Down && GxInFloor(Pr.Pos) == 1 && FlatDist(Pr.Pos, E.Stand) < FuluTune.AltarLeash;
                if (S.Jamming) { float k = S.Pressed ? GxSkyTune.AltarK : 1f; S.Jam += dt * k; S.Edge += GxSkyTune.JamRate * k * dt; }
                else if (D == null || D.Dead || D.Gone) S.Edge -= GxSkyTune.BackRate * dt;
                S.Edge = MathUtil.Clamp(S.Edge, -1, 1);
                if (G.Won || (G.Hero != null && G.Hero.Dead)) { S.Final = true; S.Result = S.Edge; }
            }
            GxSkyFlyTick();
        }

        /// <summary>第 i 位元婴在远天的原位(攻方在西、守方在东, 交锋线随 Edge 横移; 慢慢绕圈)。</summary>
        public Vec3 GxSkyHome(int i, float t)
        {
            float edge = GxSkyS != null ? GxSkyS.Edge : 0; bool atk = GxSkyTune.Evil(i); int k = atk ? i : i - 3;
            float front = GxSkyTune.Front * edge, ph = t * (.37f + .06f * i) + i * 1.7f;
            float bx = atk ? front - 30 - k * 20 : front + 34 + k * 26;
            return GxSkyTune.C + new Vec3(bx + MathF.Cos(ph) * 18, (k - 1) * 22 + MathF.Sin(ph * 1.3f) * 12, MathF.Sin(ph) * 26 + (atk ? k * 12 : -k * 14));
        }

        /// <summary>第 i 位元婴此刻的位置(掠空中的两位: 飞离原位 → 过顶 → 飞回原位, 全程连续)。画面读。</summary>
        public Vec3 GxSkyPos(int i, float t)
        {
            var b = GxSkyHome(i, t); var S = GxSkyS;
            if (S == null || S.FlyA < 0 || (i != S.FlyA && i != S.FlyD)) return b;
            float u = (t - S.FlyT0) / GxSkyTune.FLY_DUR; if (u <= 0 || u >= 1) return b;
            float lag = i == S.FlyA ? GxSkyTune.FLY_LAG : 0;      // 攻方追在守方后面
            var p0 = S.FlyP0 - S.FlyDir * lag; var p1 = S.FlyP1 - S.FlyDir * lag;
            float o = GxSkyTune.FLY_OUT, bk = GxSkyTune.FLY_BACK, pass = 1 - o - bk;
            if (u < o) return Vec3.Lerp(b, p0, GxSm(u / o));
            if (u < o + pass)
            {
                float k = (u - o) / pass; var side = new Vec3(-S.FlyDir.Z, 0, S.FlyDir.X); float sg = i == S.FlyA ? -1 : 1;
                return Vec3.Lerp(p0, p1, k) + side * (sg * 9f * MathF.Sin(k * MathF.PI * 3)) + new Vec3(0, 6f * MathF.Sin(k * MathF.PI * 4), 0);      // 两头都回到 0: 与前后两段接得上
            }
            return Vec3.Lerp(p1, b, GxSm((u - o - pass) / bk));
        }

        static float GxSm(float x) { x = MathUtil.Clamp(x, 0, 1); return x * x * (3 - 2 * x); }

        void GxSkyFlyTick()
        {
            var S = GxSkyS; var G = Gx;
            if (S.FlyA >= 0)
            {
                float u = (Time - S.FlyT0) / GxSkyTune.FLY_DUR, mid = GxSkyTune.FLY_OUT + (1 - GxSkyTune.FLY_OUT - GxSkyTune.FLY_BACK) * .5f;
                if (!S.FlyBoomed && u >= mid) GxSkyBoom();
                if (u >= 1) S.FlyA = S.FlyD = -1;
            }
            if (Mode != GameMode.Fight || Ready > 0 || G.Won || S.FlyA >= 0 || G.Elapsed < S.NextFlyT) return;
            S.NextFlyT = G.Elapsed + S.R.Range(GxSkyTune.FLY_GAP_LO, GxSkyTune.FLY_GAP_HI);
            GxSkyFly();
        }

        /// <summary>起一趟掠空(一攻一守, 过顶点在楼心附近)。测试也直接调。</summary>
        public void GxSkyFly()
        {
            var S = GxSkyS; if (S == null) return; var R = S.R;
            S.FlyA = Math.Min(2, (int)(R.Next() * 3)); S.FlyD = 3 + Math.Min(1, (int)(R.Next() * 2)); S.FlyN++;
            float oa = R.Next() * 6.2832f, od = R.Range(0f, GxSkyTune.FLY_OFF), ang = R.Next() * 6.2832f;
            var o = new Vec3(GuanxingPlan.TC.X + MathF.Cos(oa) * od, GxSkyTune.FLY_H, GuanxingPlan.TC.Z + MathF.Sin(oa) * od); var dir = new Vec3(MathF.Cos(ang), 0, MathF.Sin(ang));
            S.FlyP0 = o - dir * (GxSkyTune.FLY_SPAN * .5f); S.FlyP1 = o + dir * (GxSkyTune.FLY_SPAN * .5f); S.FlyDir = dir;
            S.FlyT0 = Time; S.FlyBoomed = false;
            if (S.FlyN == 1 && Player != null && !Player.Dead) Events.Hint("远天斗法的两位元婴追打着，从楼顶高空掠过", 3.5f);
        }

        /// <summary>音爆(过顶那一刻): 记下时刻与位置给画面(白闪、一圈圈烈风), 近处震屏、一声闷响。不伤人、不推人。</summary>
        public void GxSkyBoom()
        {
            var S = GxSkyS; if (S == null) return;
            S.FlyBoomed = true; S.BoomT = Time; S.BoomN++;
            S.BoomPos = Vec3.Lerp(S.FlyP0, S.FlyP1, .5f) - S.FlyDir * (GxSkyTune.FLY_LAG * .5f);
            var P = Player; if (P != null && !P.Dead && FlatDist(P.Pos, S.BoomPos) < GxSkyTune.BOOM_R) DoShake(.5f);
            Sfx("wave");
        }
    }
}
