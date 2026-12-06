using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 邪道第五章「皇城」(evil_siege, 场景 imperial_city): 人间王朝的京城承天京。Core 坐标(北 = -z), 邪道大军自南(+z)攻来。
    /// 由南向北: 外城南门(已破, z≈245) → 外城街市(御街 x=0 贯穿南北, 两条东西横街 z 100 / 170, 东西坊街 x ±100) →
    /// 三座阵眼(镇城阵基, 外城广场上) → 护城河(z 16..26) → 皇城南墙(z 10, 正阳门) → 皇城内(宫城三大殿, z -40..-140) → 北墙(z -150)。
    /// 皇城墙高 WallH, 厚 WallT, 墙顶可站人; 南墙与东西墙上架守城器械(床弩/符箭塔/法炮, 见 Sim.Evil5.cs)。
    /// 护城大阵(Dome): 以皇城为心的半椭球光罩, 由三座阵眼供养; 只挡邪道(人与法宝), 正道自由出入。
    /// 可玩区之外(外城其余坊市、外城城墙、远山)只在表现层画(CityScene), 不进 Core。
    /// </summary>
    public static class CityPlan
    {
        public const string Scene = "imperial_city";
        public const float FlyR = 330f;
        /// <summary>可走范围(矩形): |x| ≤ HalfX, MinZ ≤ z ≤ MaxZ。</summary>
        public const float HalfX = 235f, MinZ = -270f, MaxZ = 262f;
        // —— 皇城 ——
        public const float InnerHW = 60f, InnerN = -150f, InnerS = 10f, WallH = 14f, WallT = 8f;
        /// <summary>正阳门门洞宽 / 高(门扇封住门洞, 门扇破则成破口)。</summary>
        public const float GateW = 10f, GateDoorH = 9f;
        // —— 护城河(南、东、西三面) ——
        public const float MoatIn = 16f, MoatOut = 26f, MoatDepth = 2.2f, BridgeHW = 9f;
        // —— 护城大阵 ——
        public static readonly Vec3 DomeC = new Vec3(0, 0, -70);
        /// <summary>罩子(椭球)半轴: 策划 2026-12-05 把罩子扩到原阵眼柱子处 —— 罩面正好经过三处阵法薄弱处(Eyes)。
        /// 南薄弱处(0, 70): RZ = 70 − (−70) = 140; 东西薄弱处(±84, 44): (84/RX)² + (114/140)² = 1 → RX ≈ 144.7。</summary>
        public const float DomeRX = 144.7f, DomeRZ = 140f, DomeH = 78f;
        // —— 阵法薄弱处(外城三座广场, 罩面上; 原三座阵眼柱子的位置) ——
        public static readonly Vec3[] Eyes = { new Vec3(-84, 0, 44), new Vec3(0, 0, 70), new Vec3(84, 0, 44) };
        /// <summary>薄弱处的结构名(也是显示名; 画面侧按 EyePrefix 前缀认)。</summary>
        public static readonly string[] EyeNames = { "薄弱处·西", "薄弱处·南", "薄弱处·东" };
        public const string EyePrefix = "薄弱处·";
        public const float EyeW = 4.2f, EyeH = 9f, PlazaR = 22f;
        // —— 正阳门破口(门洞外口; 旧版"守住即胜"已废) ——
        public static readonly Vec3 Breach = new Vec3(0, 0, 6);
        // —— 出生 ——
        public static readonly Vec3 ArmySpawn = new Vec3(0, 0, 200);
        /// <summary>正道援兵从北方天际飞来的方向(落到皇城北)。</summary>
        public static readonly Vec3 ReinFrom = new Vec3(0, 60, -320);
        /// <summary>宫城正殿(守将秦怀素坐镇处)。</summary>
        public static readonly Vec3 Palace = new Vec3(0, 0, -112);

        /// <summary>守城器械座位(墙顶): x, z, 种类(0 床弩 / 1 符箭塔 / 2 法炮), 名字。</summary>
        public static readonly (float X, float Z, int Kind, string Name)[] Machines =
        {
            (-50, InnerS, 1, "西南符箭塔"), (-34, InnerS, 0, "床弩·甲"), (-18, InnerS, 0, "床弩·乙"), (0, InnerS - 2, 2, "正阳门法炮"),
            (18, InnerS, 0, "床弩·丙"), (34, InnerS, 0, "床弩·丁"), (50, InnerS, 1, "东南符箭塔"),
            (-InnerHW, -34, 0, "西墙床弩"), (InnerHW, -34, 0, "东墙床弩"),
        };

        // —— 承天殿部件表(邪道第五章的终局目标: 拆塌主殿、露出并毁掉阵法核心即胜; 照观星楼 GuanxingPlan 部件表的做法, 规模小一些) ——
        // 承天殿本体仍是 Build() 里那座整体的空心殿(画面照旧按它画、碰撞照旧用它); 部件表只管耐久与"垮没垮":
        // 台基 1、柱 8(前后檐各 4: x = ±8 / ±22.5)、墙段 5(前檐门两侧 2、山墙 2、后檐 1)、门 1、屋架 1。
        // 主体结构垮 = 屋架毁 / 柱断到只剩 HallPillarMin 根 / 台基毁(Sim.Evil5.Hall.cs)。耐久是部件本身的数, 不乘 Structure.HpK, 也不随战况增减。
        public const float HallHpBase = 4000f, HallHpPillar = 900f, HallHpWall = 1500f, HallHpDoor = 1000f, HallHpRoof = 3000f;
        /// <summary>柱子只剩这么多根(含)就算主体垮了(8 根断一半)。</summary>
        public const int HallPillarMin = 4;
        /// <summary>承天殿: 中心、半宽、半深、檐高、屋架高(与 Build() 里 Hollow("承天殿", 0, -112, S, 46, 24, 15, ..., roofH 6) 一致); 殿前(南)檐线 z = HallZ + HallHD。</summary>
        public const float HallZ = -112f, HallHW = 23f, HallHD = 12f, HallH = 15f, HallRoofH = 6f;
        /// <summary>殿前空地(午门/中和殿与承天殿之间, z −88…−99)的中点: 攻守双方在这里接战。</summary>
        public static readonly Vec3 HallFront = new Vec3(0, 0, HallZ + HallHD + 4f);

        /// <summary>部件名前缀(画面侧按名字认部件)。</summary>
        public const string HallPrefix = "承天殿·";

        /// <summary>生成承天殿部件(每次开战新建, 耐久复原)。盒子都是正南北朝向(yaw 0)。</summary>
        public static List<Structure> HallParts()
        {
            var list = new List<Structure>(); int id = 90000; float z0 = HallZ, zf = HallZ + HallHD, zb = HallZ - HallHD;
            Structure P(StructureKind k, string name, float x, float z, float hw, float hd, float y0, float y1, float hp)
            {
                var s = new Structure { Id = id++, Kind = k, Name = HallPrefix + name, X = x, Z = z, Yaw = 0, W = hw * 2, D = hd * 2, H = y1 - y0, MaxHp = hp, Hp = hp, State = StructState.Intact,
                    Boxes = new List<BoxCol> { new BoxCol(x, z, hw, hd, 0, y0, y1) }, Seed = id * 7919 };
                list.Add(s); return s;
            }
            P(StructureKind.Temple, "台基", 0, z0, HallHW + 2f, HallHD + 2f, -.6f, .9f, HallHpBase);
            float[] px = { -22.5f, -8f, 8f, 22.5f };
            foreach (float x in px) P(StructureKind.Statue, "前檐柱" + (x < 0 ? "西" : "东") + (MathF.Abs(x) < 10 ? "内" : "外"), x, zf + .3f, .9f, .9f, 0, HallH, HallHpPillar);
            foreach (float x in px) P(StructureKind.Statue, "后檐柱" + (x < 0 ? "西" : "东") + (MathF.Abs(x) < 10 ? "内" : "外"), x, zb - .3f, .9f, .9f, 0, HallH, HallHpPillar);
            P(StructureKind.Gate, "殿门", 0, zf, 3.5f, .7f, 0, 2.8f, HallHpDoor);
            float fw = (HallHW - 3.5f) * .5f;
            P(StructureKind.Wall, "前檐墙西", -3.5f - fw, zf, fw, .6f, 0, HallH, HallHpWall);
            P(StructureKind.Wall, "前檐墙东", 3.5f + fw, zf, fw, .6f, 0, HallH, HallHpWall);
            P(StructureKind.Wall, "西山墙", -HallHW, z0, .6f, HallHD, 0, HallH, HallHpWall);
            P(StructureKind.Wall, "东山墙", HallHW, z0, .6f, HallHD, 0, HallH, HallHpWall);
            P(StructureKind.Wall, "后檐墙", 0, zb, HallHW, .6f, 0, HallH, HallHpWall);
            P(StructureKind.Temple, "屋架", 0, z0, HallHW + .5f, HallHD + .5f, HallH, HallH + HallRoofH, HallHpRoof);
            return list;
        }

        /// <summary>阵法核心: 承天殿正中(台基上)的位置、半宽、底高、高。殿立着时被殿身包住打不到; 主体结构垮了才露出来。</summary>
        public const float CoreHW = 1.4f, CoreY0 = .9f, CoreH = 4.5f;
        public static readonly Vec3 CorePos = new Vec3(0, 0, HallZ);
        /// <summary>生成阵法核心(耐久由 Sim 按 E5.CORE_HP 设, 不乘 HpK)。不在 Env.Structures 里。</summary>
        public static Structure ArrayCore(float hp) => new Structure
        {
            Id = 90100, Kind = StructureKind.Shrine, Name = "阵法核心", X = CorePos.X, Z = CorePos.Z, Yaw = 0, W = CoreHW * 2, D = CoreHW * 2, H = CoreH, MaxHp = hp, Hp = hp, State = StructState.Intact,
            Boxes = new List<BoxCol> { new BoxCol(CorePos.X, CorePos.Z, CoreHW, CoreHW, 0, CoreY0, CoreY0 + CoreH) }, Seed = 90100 * 7919,
        };

        /// <summary>罩面在 p 处朝外的水平法线(单位向量)。</summary>
        public static Vec3 DomeOut(Vec3 p)
        {
            float nx = (p.X - DomeC.X) / (DomeRX * DomeRX), nz = (p.Z - DomeC.Z) / (DomeRZ * DomeRZ), l = MathF.Sqrt(nx * nx + nz * nz);
            return l < 1e-9f ? new Vec3(0, 0, 1) : new Vec3(nx / l, 0, nz / l);
        }

        public static float Height(float x, float z)
        {
            // 护城河: 南面 z∈[MoatIn,MoatOut], |x| ≤ InnerHW+MoatOut-InnerS; 东西两面 |x|∈[InnerHW+6, InnerHW+16], z∈[InnerN, MoatOut]
            float ax = MathF.Abs(x), d = 0;
            float sx = InnerHW + (MoatOut - InnerS);
            if (z > MoatIn - 2 && z < MoatOut + 2 && ax < sx + 2 && ax > BridgeHW) d = MathF.Max(d, Edge(z, MoatIn, MoatOut));
            if (ax > InnerHW + 4 && ax < InnerHW + 18 && z > InnerN - 10 && z < MoatOut + 2) d = MathF.Max(d, Edge(ax, InnerHW + 6, InnerHW + 16) * (z < InnerN ? MathUtil.Clamp(1 - (InnerN - z) / 10f, 0, 1) : 1));
            return -MoatDepth * d;
        }
        /// <summary>v 在 [a,b] 里: 1(两边 1.5 米缓坡)。</summary>
        static float Edge(float v, float a, float b)
        {
            float k = MathF.Min(MathUtil.Clamp((v - a + 1.5f) / 1.5f, 0, 1), MathUtil.Clamp((b + 1.5f - v) / 1.5f, 0, 1));
            return k * k * (3 - 2 * k);
        }

        public static bool Walkable(float x, float z) => MathF.Abs(x) <= HalfX && z >= MinZ && z <= MaxZ;

        /// <summary>点是否在护城大阵罩内(pad 各半轴外扩)。</summary>
        public static bool InDome(Vec3 p, float pad = 0)
        {
            float ex = (p.X - DomeC.X) / (DomeRX + pad), ey = MathF.Max(0, p.Y - DomeC.Y) / (DomeH + pad), ez = (p.Z - DomeC.Z) / (DomeRZ + pad);
            return ex * ex + ey * ey + ez * ez < 1;
        }

        // ================================================================ 结构
        public static int SeedUsed = 7;
        /// <summary>
        /// 生成全部结构(Id 从 1 起)。墙段、角楼、正阳门(门墩 + 城门楼)、马道是大体量部件(Massive), 2026-12-06 起可破坏, 真实耐久由 Sim.Evil5 设(E5.WALL_HP / TOWER_HP); 民居/商铺可被打塌; 阵眼、器械、门扇的名字以「阵眼」「器械·」「正阳门·门扇」开头,
        /// 由 Sim.Evil5 识别与结算(只吃邪道的伤害)。
        /// </summary>
        public static List<Structure> Build(int seed = 7)
        {
            SeedUsed = seed;
            var list = new List<Structure>(); int id = 1; var rng = new Random(seed);
            Structure Add(StructureKind k, string name, float x, float z, float yaw, float w, float d, float h, float hp, List<BoxCol> boxes, bool indestructible = false)
            {
                var s = new Structure { Id = id++, Kind = k, Name = name, X = x, Z = z, Yaw = yaw, W = w, D = d, H = h, MaxHp = hp * Structure.HpK, Hp = hp * Structure.HpK, Indestructible = indestructible, State = StructState.Intact, Boxes = boxes, Seed = id * 7919, Variant = id % 4 };
                list.Add(s); return s;
            }
            Structure Solid(StructureKind k, string name, float x, float z, float yaw, float w, float d, float h, float hp, bool ind = false)
                => Add(k, name, x, z, yaw, w, d, h, hp, BuildingShell.Solid(x, z, yaw, w, d, h), ind);
            Structure Hollow(StructureKind k, string name, float x, float z, float yaw, float w, float d, float h, int floors, float doorW, bool back, float roofH, float hp)
            {
                var st = Add(k, name, x, z, yaw, w, d, h, hp, BuildingShell.Hollow(x, z, yaw, w, d, h, floors, doorW, back, roofH));
                st.Hollow = true; st.Floors = floors; st.DoorW = doorW; st.BackDoor = back; st.RoofH = roofH; return st;
            }
            const float S = 0f, N = MathF.PI, E = MathF.PI / 2, W = -MathF.PI / 2;

            // —— 皇城墙: 南墙两段(中间正阳门), 东西墙各三段, 北墙两段(中间北门墩) ——
            float gHalf = 14f;
            WallRun(StructureKind.Wall, "皇城南墙", -InnerHW + 6, -gHalf, InnerS, true);
            WallRun(StructureKind.Wall, "皇城南墙", gHalf, InnerHW - 6, InnerS, true);
            WallRun(StructureKind.Wall, "皇城北墙", -InnerHW + 6, InnerHW - 6, InnerN, true);
            WallRun(StructureKind.Wall, "皇城西墙", InnerN + 6, InnerS - 6, -InnerHW, false);
            WallRun(StructureKind.Wall, "皇城东墙", InnerN + 6, InnerS - 6, InnerHW, false);
            void WallRun(StructureKind k, string nm, float a, float b, float c, bool ns)
            {
                int n = Math.Max(1, (int)MathF.Ceiling((b - a) / 36f)); float len = (b - a) / n;
                for (int i = 0; i < n; i++) { float m = a + (i + .5f) * len; var w = Solid(k, nm, ns ? m : c, ns ? c : m, ns ? S : E, len, WallT, WallH, 9000); w.Massive = true; w.RubbleH = .3f; }      // 按段可破坏(真实耐久由 Sim.Evil5 设: E5.WALL_HP), 打穿一段 = 一道凡人走得过的缺口
            }
            // 角楼: 墩台 12×12 与墙顶齐平 + 台上空心楼(同 TownPlan 角楼画法)
            for (int i = 0; i < 4; i++)
            {
                float x = i % 2 == 0 ? -InnerHW : InnerHW, z = i < 2 ? InnerN : InnerS; float yaw = z < 0 ? N : S;
                var boxes = new List<BoxCol> { new BoxCol(x, z, 6, 6, 0, 0, WallH) };
                foreach (var b in BuildingShell.Hollow(x, z, yaw, 9, 9, 4.2f, 1, 1.8f, false, 2.2f)) boxes.Add(Lift(b, WallH));
                var s = Add(StructureKind.CornerTower, (z < 0 ? "北" : "南") + (x < 0 ? "西" : "东") + "角楼", x, z, yaw, 12, 12, WallH + 4.2f, 9000, boxes);
                s.RoofH = 2.2f; s.DoorW = 1.8f; s.Massive = true; s.RubbleH = .3f;
            }
            // 正阳门: 门墩 + 门楣 + 城门楼(大体量, 耐久很高) —— 门扇另立一座结构(可破, 破则成破口)
            {
                float x = 0, z = InnerS, yaw = N;      // 局部 +lz 朝城内(北)
                float pier = (2 * gHalf - GateW) * .25f;
                var boxes = new List<BoxCol>
                {
                    BuildingShell.Box(x, z, yaw, -(GateW * .5f + pier), 0, pier, WallT * .5f + 1, 0, WallH), BuildingShell.Box(x, z, yaw, GateW * .5f + pier, 0, pier, WallT * .5f + 1, 0, WallH),
                    BuildingShell.Box(x, z, yaw, 0, 0, GateW * .5f, WallT * .5f + 1, GateDoorH, WallH),
                };
                foreach (var b in BuildingShell.Hollow(x, z, yaw, 22, 9, 5f, 1, 2.6f, true, 2.6f)) boxes.Add(Lift(b, WallH));
                var g = Add(StructureKind.Gate, "正阳门", x, z, yaw, 2 * gHalf, WallT + 2, WallH + 5f, 9000, boxes);
                g.DoorW = GateW; g.BackDoor = true; g.RoofH = 2.6f; g.Floors = 1; g.Massive = true; g.RubbleH = .3f;
                var door = Add(StructureKind.Wall, "正阳门·门扇", x, z, S, GateW, 1.6f, GateDoorH, 1, new List<BoxCol> { new BoxCol(x, z, GateW * .5f, .8f, 0, 0, GateDoorH) });
                door.MaxHp = door.Hp = 1;      // 真实耐久由 Sim.Evil5 设置(E5.GATE_HP)
                // 马道: 南墙内侧两条, 可走上墙顶
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    var steps = new List<BoxCol>(); int nStep = (int)(WallH / .35f);
                    float x0 = sd * 20f;
                    for (int k = 0; k < nStep; k++) steps.Add(new BoxCol(x0 + sd * (k + .5f) * .6f, InnerS - WallT * .5f - 1.6f, .32f, 1.5f, 0, 0, (k + 1) * .35f));
                    var ramp = Add(StructureKind.Stairs, "马道", x0 + sd * nStep * .3f, InnerS - WallT * .5f - 1.6f, S, nStep * .6f, 3f, WallH, 1, steps); ramp.Massive = true; ramp.RubbleH = .3f;
                }
            }

            // —— 阵法薄弱处 / 器械(由 Sim.Evil5 结算; 薄弱处是罩面上的一块受击区, 以单盒占位; 不可被正道法宝伤) ——
            for (int i = 0; i < Eyes.Length; i++)
            {
                var e = Eyes[i];
                Add(StructureKind.Shrine, EyeNames[i], e.X, e.Z, S, EyeW, EyeW, EyeH, 1, new List<BoxCol> { new BoxCol(e.X, e.Z, EyeW * .5f, EyeW * .5f, 0, 0, EyeH) });
            }
            for (int i = 0; i < Machines.Length; i++)
            {
                var m = Machines[i]; bool tower = m.Kind == 1; float w = tower ? 5f : m.Kind == 2 ? 4.4f : 3.6f, h = tower ? 6f : m.Kind == 2 ? 3.2f : 2.4f;
                float y0 = m.Kind == 2 ? WallH + 5f + 2.6f : WallH;      // 床弩/符箭塔在墙顶; 法炮架在正阳门城门楼的屋脊上
                float z = m.Kind == 2 ? InnerS : m.Z;
                Add(StructureKind.Stall, "器械·" + m.Name, m.X, z, S, w, w, h, 1, new List<BoxCol> { new BoxCol(m.X, z, w * .5f, w * .5f, 0, y0, y0 + h) });
            }

            // —— 宫城: 中轴三大殿 + 东西配殿 + 宫门 + 钟鼓楼 + 双塔 ——
            Hollow(StructureKind.Temple, "承天殿", 0, -112, S, 46, 24, 15, 1, 7f, false, 6f, 9000);
            Hollow(StructureKind.Temple, "中和殿", 0, -78, S, 26, 16, 10, 1, 5f, true, 4f, 5000);
            Hollow(StructureKind.Gate, "午门", 0, -44, S, 30, 10, 8.5f, 1, 6f, true, 3.2f, 6000);
            Hollow(StructureKind.Temple, "文华殿", -36, -90, E, 22, 13, 8f, 1, 4f, false, 3f, 3000);
            Hollow(StructureKind.Temple, "武英殿", 36, -90, W, 22, 13, 8f, 1, 4f, false, 3f, 3000);
            Hollow(StructureKind.BellTower, "钟楼", -30, -18, E, 9, 9, 2 * BuildingShell.StoryH, 2, 2.2f, false, 2.2f, 2000);
            Hollow(StructureKind.BellTower, "鼓楼", 30, -18, W, 9, 9, 2 * BuildingShell.StoryH, 2, 2.2f, false, 2.2f, 2000);
            Add(StructureKind.Pagoda, "镇国塔", -42, -134, S, 8, 8, 9 * 3.4f, 5000, BuildingShell.Pagoda(-42, -134, S, 8, 9));
            Add(StructureKind.Pagoda, "护法塔", 42, -134, S, 8, 8, 9 * 3.4f, 5000, BuildingShell.Pagoda(42, -134, S, 8, 9));
            for (int i = 0; i < 4; i++) { float z = -2 - i * 9; Solid(StructureKind.Lamp, "宫灯", -9, z, S, 1f, 1f, 2.8f, 300); Solid(StructureKind.Lamp, "宫灯", 9, z, S, 1f, 1f, 2.8f, 300); }
            for (int i = 0; i < 3; i++) { Hollow(StructureKind.CourtyardHouse, "朝房", -40, -6 - i * 16, E, 14, 9, 5f, 1, 2.4f, false, 2f, 1600); Hollow(StructureKind.CourtyardHouse, "朝房", 40, -6 - i * 16, W, 14, 9, 5f, 1, 2.4f, false, 2f, 1600); }

            // —— 外城街市(南 + 皇城两翼): 沿街排屋, 避开御街、横街、阵眼广场、出兵地 ——
            var occ = new List<(float x0, float z0, float x1, float z1)>();
            bool Clear(float x, float z, float hw, float hd)
            {
                float ax = MathF.Abs(x);
                if (ax - hw < 15f && z + hd > InnerS) return false;                    // 御街(宽 30)
                if (MathF.Abs(z - 100) - hd < 9f || MathF.Abs(z - 170) - hd < 9f) return false;      // 东西横街
                if (MathF.Abs(ax - 100) - hw < 7f) return false;                       // 东西坊街
                if (z - hd < MoatOut + 6 && ax - hw < InnerHW + 22) return false;      // 护城河与河岸
                if (ax - hw < InnerHW + 22 && z + hd > InnerN - 12 && z - hd < MoatOut + 6) return false;      // 皇城两侧河岸
                foreach (var e in Eyes) { float dx = MathF.Max(0, MathF.Abs(x - e.X) - hw), dz = MathF.Max(0, MathF.Abs(z - e.Z) - hd); if (dx * dx + dz * dz < PlazaR * PlazaR) return false; }
                { float dx = MathF.Max(0, ax - hw), dz = MathF.Max(0, MathF.Abs(z - ArmySpawn.Z) - hd); if (dx * dx + dz * dz < 34 * 34) return false; }
                foreach (var o in occ) if (x + hw > o.x0 && x - hw < o.x1 && z + hd > o.z0 && z - hd < o.z1) return false;
                return true;
            }
            StructureKind[] kinds = { StructureKind.Dwelling, StructureKind.Dwelling, StructureKind.Shop, StructureKind.Shop, StructureKind.Restaurant, StructureKind.Inn, StructureKind.Dwelling, StructureKind.Workshop };
            void Row(float x0, float x1, float zFront, bool faceSouth)
            {
                // 沿 x 方向一排临街屋, 门朝街(faceSouth: 门朝 +z)
                float x = x0;
                while (x < x1 - 6)
                {
                    float w = 8 + (float)rng.NextDouble() * 5, d = 8 + (float)rng.NextDouble() * 4, h = 4.4f + (float)rng.NextDouble() * 3.2f;
                    if (x + w > x1) break;
                    float cx = x + w * .5f, cz = faceSouth ? zFront - d * .5f : zFront + d * .5f;
                    if (Clear(cx, cz, w * .5f + .6f, d * .5f + .6f))
                    {
                        var k = kinds[rng.Next(kinds.Length)]; int floors = k == StructureKind.Inn || k == StructureKind.Restaurant ? 2 : 1;
                        var s = Solid(k, k == StructureKind.Shop ? "商铺" : k == StructureKind.Inn ? "客栈" : k == StructureKind.Restaurant ? "酒楼" : k == StructureKind.Workshop ? "作坊" : "民居", cx, cz, faceSouth ? S : N, w, d, h + (floors - 1) * 2.4f, 320 + h * 30);
                        s.Floors = floors; occ.Add((cx - w * .5f, cz - d * .5f, cx + w * .5f, cz + d * .5f));
                    }
                    x += w + .8f + (float)rng.NextDouble() * 1.6f;
                }
            }
            // 南外城: 每条东西向街两侧各一排(街 z: 40 70 100 130 170 205 235), 东西向分段跨越 x ∈ [-215, 215]
            float[] streets = { 40, 72, 100, 135, 170, 210 };
            foreach (float sz in streets)
            {
                float half = sz == 100 || sz == 170 ? 9f : 4.5f;
                Row(-185, 185, sz - half, true);       // 街北侧一排, 门朝南(+z)
                Row(-185, 185, sz + half, false);                             // 街南侧一排, 门朝北
            }
            // 皇城两翼(东西): 南北向的坊, 屋子沿南北向坊街排, 门朝街(东/西)
            void Col(float z0, float z1, float xFront, bool faceEast)
            {
                float z = z0;
                while (z < z1 - 6)
                {
                    float w = 8 + (float)rng.NextDouble() * 5, d = 8 + (float)rng.NextDouble() * 4, h = 4.4f + (float)rng.NextDouble() * 3.4f;
                    if (z + w > z1) break;
                    float cz = z + w * .5f, cx = faceEast ? xFront - d * .5f : xFront + d * .5f;
                    if (Clear(cx, cz, d * .5f + .6f, w * .5f + .6f))
                    {
                        var k = kinds[rng.Next(kinds.Length)];
                        Solid(k, k == StructureKind.Shop ? "商铺" : "民居", cx, cz, faceEast ? E : W, w, d, h, 320 + h * 30);
                        occ.Add((cx - d * .5f, cz - w * .5f, cx + d * .5f, cz + w * .5f));
                    }
                    z += w + .8f + (float)rng.NextDouble() * 1.6f;
                }
            }
            foreach (float sx in new[] { -172f, -128f, 128f, 172f })
            {
                Col(-240, 20, sx - 4.5f, true);
                Col(-240, 20, sx + 4.5f, false);
            }
            // 北外城(皇城北, 援兵来路下方): 两排
            Row(-110, 110, -200, true); Row(-110, 110, -191, false);
            // 阵眼广场: 四角石灯 + 一座牌坊(朝南)
            for (int i = 0; i < Eyes.Length; i++)
            {
                var e = Eyes[i];
                for (int q = 0; q < 4; q++) { float a = q * MathF.PI * .5f + MathF.PI * .25f; Solid(StructureKind.Lamp, "石灯", e.X + MathF.Cos(a) * 12, e.Z + MathF.Sin(a) * 12, S, 1f, 1f, 2.4f, 260); }
            }
            // 御街牌坊(两座)
            foreach (float az in new[] { 120f, 188f })
            {
                var arch = Add(StructureKind.Archway, "御街牌坊", 0, az, S, 20, 1.4f, 11, 1600, new List<BoxCol>
                {
                    BuildingShell.Box(0, az, S, -9f, 0, .7f, .7f, 0, 11), BuildingShell.Box(0, az, S, 9f, 0, .7f, .7f, 0, 11), BuildingShell.Box(0, az, S, 0, 0, 10f, .6f, 8.4f, 11),
                });
                arch.DoorW = 17;
            }
            return list;
        }
        static BoxCol Lift(BoxCol b, float dy) { b.Y0 += dy; b.Y1 += dy; return b; }
    }

    /// <summary>皇城场景的 Core 环境(离线测试与游戏共用; Unity 层另画外观)。</summary>
    public class CityEnv : WorldEnv
    {
        public CityEnv()
        {
            Kind = CityPlan.Scene; AirOnly = false; FlyRadius = CityPlan.FlyR; Destructible = true;
            SpawnX = CityPlan.ArmySpawn.X; SpawnZ = CityPlan.ArmySpawn.Z;
            MinFlyY = -6; FallY = -12;
            Structures = CityPlan.Build();
        }
        public override float TerrainH(float x, float z) => CityPlan.Height(x, z);
        public override bool Walkable(float x, float z) => CityPlan.Walkable(x, z);
    }
}
