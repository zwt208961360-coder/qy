using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 正道第六章「酣战」的观星楼(guanxing_tower): 皇城西北角钦天监的星台, 已被魔道占领。设计见 Docs/SETTINGS_正道第六章·酣战.md。
    /// Core 坐标(北 = -z)。由南向北: 门前广场(出生点) → 外院南墙·观星门 → 外院(床弩/盾阵/骑兵) → 楼门 → 四层楼(天井贯通) → 楼顶观星台(浑天仪)。
    /// 结构耐久"极高"(墙/柱拆不动), 只有门、拒马、床弩、镇星符柱是拿来打的; 天井的星锁打不坏, 本层符柱碎了才松。
    /// 纯数据 + 纯函数, Core 与外观层共用。
    /// </summary>
    public static class GuanxingPlan
    {
        public const string Scene = "guanxing_tower";
        public const int IdBase = 60000;      // 结构 id 起点(避开城镇/寺庙外观登记表里的 id)
        // —— 外院 ——
        public const float CX0 = -80, CX1 = 80, CZ0 = -72, CZ1 = 60, CWallH = 8, CWallT = 3, GateW = 10, GateH = 7;
        // —— 门前广场 ——
        public const float PlazaHX = 60, PlazaZ1 = 146;
        public static readonly Vec3 Spawn = new Vec3(0, 0, 132);
        // —— 楼身 ——
        public static readonly Vec3 TC = new Vec3(0, 0, -20);
        public const float TH = 30, SH = 9, SlabT = .8f, AH = 8, WallT = 1.6f, DoorW = 8, DoorH = 7;
        public const int Storeys = 4;
        /// <summary>观星台(楼顶)高度。</summary>
        public const float SummitY = Storeys * SH;
        /// <summary>楼外禁空: 楼身范围外最高只能飞到这里(翻不过 8 米院墙)。</summary>
        public const float OutsideCapY = 6.5f;
        /// <summary>高于此高度的人一律挡回楼身范围内(窗户只能看不能出; 观星台四周血幕)。</summary>
        public const float InsideOnlyY = 8.5f;
        /// <summary>观星台上方的飞行上限。</summary>
        public const float SummitCapY = SummitY + 16f;
        public static readonly string[] FloorNames = { "外院", "承露堂", "列宿廊", "璇玑阁", "司天监", "观星台" };
        /// <summary>浑天仪(观星台北侧)。</summary>
        public static readonly Vec3 Armillary = new Vec3(0, SummitY, -37);
        /// <summary>各层镇星符柱(层 1..4, 下标 0 不用)。</summary>
        public static readonly Vec3[] Anchors = { Vec3.Zero, new Vec3(-12, 0, -45), new Vec3(13, SH, -45), new Vec3(-12, SH * 2, 2), new Vec3(24, SH * 3, -12) };
        /// <summary>床弩座(外院两架 + 二层一架): x, z, 层, 朝向。</summary>
        public static readonly (float X, float Z, int Floor, float Yaw)[] Ballistae = { (-16, 24, 0, 0f), (16, 24, 0, 0f), (0, -44, 2, 0f) };

        public static float FloorY(int floor) => floor <= 0 ? 0 : (floor - 1) * SH;
        public static bool InTower(float x, float z, float pad = 0) => MathF.Abs(x - TC.X) < TH - pad && MathF.Abs(z - TC.Z) < TH - pad;
        public static bool InAtrium(float x, float z, float pad = 0) => MathF.Abs(x - TC.X) < AH - pad && MathF.Abs(z - TC.Z) < AH - pad;
        /// <summary>位置所在层: 楼外 0(外院/广场/墙头); 楼内按高度 1..4; 观星台 5。</summary>
        public static int FloorOf(Vec3 p)
        {
            if (!InTower(p.X, p.Z, -.5f)) return 0;
            if (p.Y >= SummitY - .5f) return 5;
            return Math.Max(1, Math.Min(Storeys, (int)MathF.Floor((p.Y + .5f) / SH) + 1));
        }

        public static float Height(float x, float z) => 0;
        public static bool Walkable(float x, float z)
        {
            if (x >= CX0 - 2 && x <= CX1 + 2 && z >= CZ0 - 2 && z <= CZ1) return true;
            return MathF.Abs(x) <= PlazaHX && z >= CZ1 - 1 && z <= PlazaZ1;
        }
        /// <summary>把飞行者的水平位置夹回可活动范围(外院 + 门前广场)。</summary>
        public static void ClampArea(ref float x, ref float z)
        {
            if (z > CZ1) { x = MathUtil.Clamp(x, -PlazaHX, PlazaHX); z = MathF.Min(z, PlazaZ1); }
            else { x = MathUtil.Clamp(x, CX0 + 2, CX1 - 2); z = MathF.Max(z, CZ0 + 2); }
        }

        // ================= 耐久 =================
        public const float HpWall = 36000, HpPillar = 9000, HpGate = 2600, HpAnchor = 2400, HpBarricade = 700, HpBallista = 900;

        // ================= 结构 =================
        [ThreadStatic] static int _id;      // 并行测试各线程各自建楼
        static Structure S(StructureKind k, string name, float x, float z, float w, float d, float h, float hp, bool indestructible = false)
        {
            return new Structure { Id = IdBase + _id++, Kind = k, Name = name, X = x, Z = z, W = w, D = d, H = h, Hp = hp, MaxHp = hp, Indestructible = indestructible, State = StructState.Intact, Seed = _id * 7919 };
        }
        static BoxCol B(float x, float z, float hw, float hd, float y0, float y1) => new BoxCol(x, z, hw, hd, 0, y0, y1);

        /// <summary>生成全部结构(每次新建, 耐久满)。名字带前缀便于查找: 门/楼门/星锁N/符柱N/床弩N/拒马/墙/柱/楼板/台沿/浑天仪。</summary>
        public static List<Structure> Build()
        {
            _id = 0; var L = new List<Structure>();
            float tx = TC.X, tz = TC.Z;
            // —— 外院院墙(墙顶可站人) ——
            void CWall(string n, float x0, float z0, float x1, float z1)
            {
                float cx = (x0 + x1) * .5f, cz = (z0 + z1) * .5f, hw = MathF.Abs(x1 - x0) * .5f, hd = MathF.Abs(z1 - z0) * .5f;
                var s = S(StructureKind.Wall, n, cx, cz, hw * 2, hd * 2, CWallH, HpWall); s.Boxes.Add(B(cx, cz, hw, hd, 0, CWallH)); L.Add(s);
            }
            float ht = CWallT * .5f;
            CWall("院墙·南西", CX0, CZ1 - ht, -GateW * .5f, CZ1 + ht); CWall("院墙·南东", GateW * .5f, CZ1 - ht, CX1, CZ1 + ht);
            CWall("院墙·北西", CX0, CZ0 - ht, 0, CZ0 + ht); CWall("院墙·北东", 0, CZ0 - ht, CX1, CZ0 + ht);
            CWall("院墙·西南", CX0 - ht, -6, CX0 + ht, CZ1 - ht); CWall("院墙·西北", CX0 - ht, CZ0 + ht, CX0 + ht, -6);
            CWall("院墙·东南", CX1 - ht, -6, CX1 + ht, CZ1 - ht); CWall("院墙·东北", CX1 - ht, CZ0 + ht, CX1 + ht, -6);
            { var s = S(StructureKind.Archway, "门楼", 0, CZ1, GateW + 4, CWallT + 1, CWallH + 4, 1, true); s.Boxes.Add(B(0, CZ1, GateW * .5f + .2f, ht, GateH, CWallH)); L.Add(s); }
            { var s = S(StructureKind.Gate, "观星门", 0, CZ1, GateW, CWallT * .6f, GateH, HpGate); s.Boxes.Add(B(0, CZ1, GateW * .5f, ht * .6f, 0, GateH)); L.Add(s); }
            // —— 外院: 拒马 ——
            foreach (var (x, z) in new[] { (-26f, 30f), (26f, 30f), (-8f, 33f), (8f, 33f), (-44f, 12f), (44f, 12f) }) L.Add(Barricade(x, z, 0, 0));
            // —— 床弩 ——
            for (int i = 0; i < Ballistae.Length; i++)
            {
                var b = Ballistae[i]; float y0 = FloorY(b.Floor);
                var s = S(StructureKind.Workshop, "床弩" + (i + 1), b.X, b.Z, 2.2f, 3.2f, 1.4f, HpBallista); s.Yaw = b.Yaw; s.Boxes.Add(B(b.X, b.Z, 1.1f, 1.6f, y0, y0 + 1.4f)); L.Add(s);
            }
            // —— 楼身: 各层四面墙(一层只开南门; 二层起每面三扇大窗) ——
            float o = TH - WallT * .5f, hwt = WallT * .5f;
            string[] sideN = { "南", "北", "西", "东" };
            for (int st = 0; st < Storeys; st++)
            {
                float y0 = st * SH, y1 = y0 + SH;
                for (int side = 0; side < 4; side++)
                {
                    bool ns = side < 2; float sg = side == 0 || side == 3 ? 1 : -1;      // 南 +z / 北 -z / 西 -x / 东 +x
                    float fx = ns ? tx : tx + sg * o, fz = ns ? tz + sg * o : tz;
                    var s = S(StructureKind.Wall, "楼墙·" + (st + 1) + "层" + sideN[side], fx, fz, ns ? TH * 2 : WallT, ns ? WallT : TH * 2, SH, HpWall);
                    // 沿墙的一维区间 [a,b] → 盒子
                    void Seg(float a, float b, float ya, float yb)
                    {
                        float c = (a + b) * .5f, h = (b - a) * .5f; if (h <= .01f || yb - ya <= .01f) return;
                        s.Boxes.Add(ns ? B(tx + c, fz, h, hwt, ya, yb) : B(fx, tz + c, hwt, h, ya, yb));
                    }
                    if (st == 0)
                    {
                        if (side == 0) { Seg(-TH, -DoorW * .5f, y0, y1); Seg(DoorW * .5f, TH, y0, y1); Seg(-DoorW * .5f, DoorW * .5f, y0 + DoorH, y1); }
                        else Seg(-TH, TH, y0, y1);
                    }
                    else
                    {
                        float[] piers = { -TH, -18.5f, -13.5f, -2.5f, 2.5f, 13.5f, 18.5f, TH };
                        for (int k = 0; k < piers.Length; k += 2) Seg(piers[k], piers[k + 1], y0, y1);
                        for (int k = 1; k + 1 < piers.Length; k += 2) { Seg(piers[k], piers[k + 1], y0, y0 + 1.2f); Seg(piers[k], piers[k + 1], y0 + 5.5f, y1); }
                    }
                    L.Add(s);
                }
            }
            { var s = S(StructureKind.Gate, "楼门", tx, tz + o, DoorW, WallT, DoorH, HpGate); s.Boxes.Add(B(tx, tz + o, DoorW * .5f, hwt * 1.1f, 0, DoorH)); L.Add(s); }
            // —— 楼板(天井留洞) + 星锁 ——
            for (int lv = 1; lv <= Storeys; lv++)
            {
                float y = lv * SH, ya = y - SlabT, ring = (TH - AH) * .5f, rc = AH + ring;
                var s = S(StructureKind.Pavilion, lv < Storeys ? "楼板" + lv : "观星台", tx, tz, TH * 2, TH * 2, y, 1, true);
                s.Boxes.Add(B(tx, tz + rc, TH, ring, ya, y)); s.Boxes.Add(B(tx, tz - rc, TH, ring, ya, y));
                s.Boxes.Add(B(tx - rc, tz, ring, AH, ya, y)); s.Boxes.Add(B(tx + rc, tz, ring, AH, ya, y));
                L.Add(s);
                var g = S(StructureKind.Gate, "星锁" + lv, tx, tz, AH * 2, AH * 2, y, 1, true); g.Boxes.Add(B(tx, tz, AH, AH, ya, y)); L.Add(g);
            }
            // —— 观星台: 台沿矮墙 + 浑天仪 ——
            {
                float y = SummitY, e = TH - .4f; var s = S(StructureKind.Wall, "台沿", tx, tz, TH * 2, TH * 2, 1.3f, 1, true);
                s.Boxes.Add(B(tx, tz + e, TH, .4f, y, y + 1.3f)); s.Boxes.Add(B(tx, tz - e, TH, .4f, y, y + 1.3f));
                s.Boxes.Add(B(tx + e, tz, .4f, TH, y, y + 1.3f)); s.Boxes.Add(B(tx - e, tz, .4f, TH, y, y + 1.3f)); L.Add(s);
                var a = Armillary; var h = S(StructureKind.Statue, "浑天仪", a.X, a.Z, 7, 7, 8, 1, true);
                h.Boxes.Add(B(a.X, a.Z, 3.5f, 3.5f, y, y + 1.4f)); h.Boxes.Add(B(a.X, a.Z, 2.4f, 2.4f, y + 1.4f, y + 6.4f)); L.Add(h);
            }
            // —— 柱(每层: 天井四角 + 四边中点 + 外圈四根) ——
            for (int st = 0; st < Storeys; st++)
            {
                float y0 = st * SH, y1 = y0 + SH - SlabT; int k = 0;
                foreach (var (px, pz) in new[] { (-10.5f, -10.5f), (10.5f, -10.5f), (-10.5f, 10.5f), (10.5f, 10.5f), (-10.5f, 0f), (10.5f, 0f), (0f, -10.5f), (0f, 10.5f), (-21f, -21f), (21f, -21f), (-21f, 21f), (21f, 21f) })
                {
                    if (st == 0 && pz > 0 && MathF.Abs(px) < 1) continue;      // 一层楼门正对的中柱让开
                    var s = S(StructureKind.Wall, "大柱·" + (st + 1) + "层" + (++k), tx + px, tz + pz, 1.6f, 1.6f, y1 - y0, HpPillar); s.Boxes.Add(B(tx + px, tz + pz, .8f, .8f, y0, y1)); L.Add(s);
                }
            }
            // —— 各层: 镇星符柱 + 拒马 ——
            for (int f = 1; f <= Storeys; f++)
            {
                var a = Anchors[f]; float y0 = FloorY(f);
                var s = S(StructureKind.Statue, "镇星符柱" + f, a.X, a.Z, 1.6f, 1.6f, 4.6f, HpAnchor); s.Boxes.Add(B(a.X, a.Z, .8f, .8f, y0, y0 + 4.6f)); L.Add(s);
                foreach (var (bx, bz, yaw) in BarricadeSpots(f)) L.Add(Barricade(bx, bz, y0, yaw));
            }
            return L;
        }

        static Structure Barricade(float x, float z, float y0, float yaw)
        {
            var s = S(StructureKind.Stall, "拒马", x, z, 4.4f, 1, 1.4f, HpBarricade); s.Yaw = yaw; s.Boxes.Add(new BoxCol(x, z, 2.2f, .5f, yaw, y0, y0 + 1.4f)); return s;
        }

        static IEnumerable<(float, float, float)> BarricadeSpots(int f)
        {
            switch (f)
            {
                case 1: return new[] { (-14f, -36f, 0f), (-4f, -36f, 0f), (6f, -36f, 0f), (16f, -36f, 0f) };
                case 2: return new[] { (14f, -34f, .5f), (24f, -32f, -.5f), (-20f, -2f, 1.57f) };
                case 3: return new[] { (-16f, 6f, 0f), (-26f, -6f, 1.57f), (18f, -40f, 0f) };
                default: return new[] { (14f, 6f, 0f), (25f, -6f, 1.57f), (-18f, -40f, 0f), (-6f, -40f, 0f) };
            }
        }

        // ================= 黑甲军站位 =================
        public enum Role { Archer, Shield, Spear, Cavalry, Ballista, Officer }
        public struct Post { public Role R; public int Floor; public float X, Z, Yaw; public int Mount; public Post(Role r, int f, float x, float z, float yaw = 0, int mount = -1) { R = r; Floor = f; X = x; Z = z; Yaw = yaw; Mount = mount; } }

        /// <summary>全部黑甲军站位(Yaw 0 = 面朝南 +z)。弓手在后、盾墙在前、枪兵守门口与天井口、骑兵在开阔处。</summary>
        public static List<Post> Posts()
        {
            var L = new List<Post>(); const float S0 = 0, N = MathF.PI;
            // 外院(层 0): 南墙墙头弓手 6; 门内盾墙 4 + 弓手 4; 楼门前枪阵 4; 两翼骑兵 4; 床弩 2; 校尉 1
            foreach (var x in new[] { -40f, -27f, -15f, 15f, 27f, 40f }) L.Add(new Post(Role.Archer, 0, x, CZ1, S0));
            foreach (var x in new[] { -6f, -2f, 2f, 6f }) L.Add(new Post(Role.Shield, 0, x, 44, S0));
            foreach (var x in new[] { -9f, -3f, 3f, 9f }) L.Add(new Post(Role.Archer, 0, x, 37, S0));
            foreach (var x in new[] { -6f, -2f, 2f, 6f }) L.Add(new Post(Role.Spear, 0, x, 16, S0));
            L.Add(new Post(Role.Cavalry, 0, -52, 26, S0)); L.Add(new Post(Role.Cavalry, 0, -46, 18, S0)); L.Add(new Post(Role.Cavalry, 0, 52, 26, S0)); L.Add(new Post(Role.Cavalry, 0, 46, 18, S0));
            L.Add(new Post(Role.Ballista, 0, Ballistae[0].X, Ballistae[0].Z - 2.4f, S0, 0)); L.Add(new Post(Role.Ballista, 0, Ballistae[1].X, Ballistae[1].Z - 2.4f, S0, 1));
            L.Add(new Post(Role.Officer, 0, 0, 30, S0));
            // 一层 承露堂: 门内枪 2 + 盾墙 4; 北侧拒马后弓手 4; 两侧骑兵 2; 校尉
            L.Add(new Post(Role.Spear, 1, -3, 4, S0)); L.Add(new Post(Role.Spear, 1, 3, 4, S0));
            foreach (var x in new[] { -7f, -2.5f, 2.5f, 7f }) L.Add(new Post(Role.Shield, 1, x, -2, S0));
            foreach (var x in new[] { -14f, -4f, 6f, 16f }) L.Add(new Post(Role.Archer, 1, x, -39, S0));
            L.Add(new Post(Role.Cavalry, 1, -22, -8, S0)); L.Add(new Post(Role.Cavalry, 1, 22, -8, S0));
            L.Add(new Post(Role.Officer, 1, -20, -44, S0));
            // 二层 列宿廊: 四角弓手; 符柱旁盾 2; 天井口枪 2; 床弩; 校尉
            L.Add(new Post(Role.Archer, 2, -24, -44, .6f)); L.Add(new Post(Role.Archer, 2, 24, -44, -.6f)); L.Add(new Post(Role.Archer, 2, -24, 4, N - .6f)); L.Add(new Post(Role.Archer, 2, 24, 4, N + .6f));
            L.Add(new Post(Role.Shield, 2, 15, -38, 0)); L.Add(new Post(Role.Shield, 2, 22, -36, 0));
            L.Add(new Post(Role.Spear, 2, -11, -28, 1.57f)); L.Add(new Post(Role.Spear, 2, 11, -12, -1.57f));
            L.Add(new Post(Role.Ballista, 2, Ballistae[2].X, Ballistae[2].Z - 2.4f, S0, 2));
            L.Add(new Post(Role.Officer, 2, 20, -46, 0));
            // 三层 璇玑阁(埋伏层): 弓手 4 + 盾 2
            L.Add(new Post(Role.Archer, 3, -24, 6, N)); L.Add(new Post(Role.Archer, 3, -14, 8, N)); L.Add(new Post(Role.Archer, 3, 22, -44, .6f)); L.Add(new Post(Role.Archer, 3, 10, -46, 0));
            L.Add(new Post(Role.Shield, 3, -18, 2, N)); L.Add(new Post(Role.Shield, 3, -24, 0, N));
            // 四层 司天监: 弓手 4、盾 2、枪 2、校尉
            L.Add(new Post(Role.Archer, 4, 24, 6, N)); L.Add(new Post(Role.Archer, 4, 14, 9, N)); L.Add(new Post(Role.Archer, 4, -20, -45, .4f)); L.Add(new Post(Role.Archer, 4, -8, -45, 0));
            L.Add(new Post(Role.Shield, 4, 16, 2, N)); L.Add(new Post(Role.Shield, 4, 24, -2, N));
            L.Add(new Post(Role.Spear, 4, -11, -6, 1.57f)); L.Add(new Post(Role.Spear, 4, 11, -34, -1.57f));
            L.Add(new Post(Role.Officer, 4, 22, 8, N));
            // 观星台: 台沿四角弓手
            L.Add(new Post(Role.Archer, 5, -26, 6, N - .7f)); L.Add(new Post(Role.Archer, 5, 26, 6, N + .7f)); L.Add(new Post(Role.Archer, 5, -26, -46, .7f)); L.Add(new Post(Role.Archer, 5, 26, -46, -.7f));
            return L;
        }

        // ================= 禁军(陆沉带来的凡人军队) =================
        /// <summary>楼内西南角的木梯(各层同一位置): 星锁不开, 楼梯口也被同一道禁制封着; 开了以后禁军从这里一层层爬上来。层 1..5(5 = 观星台)。</summary>
        public static Vec3 Stair(int floor) => new Vec3(-25.5f, floor >= 5 ? SummitY : FloorY(floor), 6.5f);
        /// <summary>楼门内外两个路点(禁军进楼)。</summary>
        public static readonly Vec3 DoorOut = new Vec3(0, 0, TC.Z + TH + 5), DoorIn = new Vec3(0, 0, TC.Z + TH - 7);

        /// <summary>禁军在门前广场列阵(陆沉身后, 面朝北 = Yaw π): 前排盾、次排枪、后排弓, 骑兵在两翼。</summary>
        public static List<Post> AllyPosts(int archers, int shields, int spears, int cavalry)
        {
            var L = new List<Post>(); const float N = MathF.PI;
            void Row(Role r, int n, float z, float gap) { for (int i = 0; i < n; i++) L.Add(new Post(r, 0, (i - (n - 1) * .5f) * gap, z, N)); }
            Row(Role.Shield, shields, 128, 2.4f); Row(Role.Spear, spears, 131, 2.4f); Row(Role.Archer, archers, 136, 2.2f);
            for (int i = 0; i < cavalry; i++) L.Add(new Post(Role.Cavalry, 0, (i % 2 == 0 ? -1 : 1) * (22 + (i / 2) * 5), 134 - (i / 2) * 4, N));
            return L;
        }

        /// <summary>魔道小队: 名字 / 门派 / 境界 / 小境界 / 功法层 / 出场位置(层 3 埋伏, 层 5 观星台)。</summary>
        public static readonly (string Name, string Sect, int Realm, int Stage, int Gf, int Floor, float X, float Z)[] Squad =
        {
            ("血鹞", "fengyu", 1, 2, 2, 3, -14, -2),
            ("阴九", "wudu", 1, 1, 2, 3, 14, -34),
            ("卜三娘", "wudu", 1, 2, 2, 3, 16, -4),
            ("鸦七", "fengyu", 1, 3, 2, 5, 14, -30),      // 筑基圆满, 随宁无归守观星台
            ("霍蚀", "wudu", 2, 1, 3, 5, -12, -34),
            ("宁无归", "fengyu", 2, 2, 3, 5, 0, -26),
        };
        public const string DeputyName = "霍蚀", LeaderName = "宁无归";
    }

    /// <summary>观星楼场景的碰撞环境(Core 与外观层共用)。</summary>
    public class GuanxingEnv : WorldEnv
    {
        public GuanxingEnv()
        {
            Kind = GuanxingPlan.Scene; AirOnly = false; Destructible = true; FlyRadius = 190; SpawnX = GuanxingPlan.Spawn.X; SpawnZ = GuanxingPlan.Spawn.Z;
            MinFlyY = -6; FallY = -9; Structures = GuanxingPlan.Build();
        }
        public override float TerrainH(float x, float z) => GuanxingPlan.Height(x, z);
        public override bool Walkable(float x, float z) => GuanxingPlan.Walkable(x, z);
    }
}
