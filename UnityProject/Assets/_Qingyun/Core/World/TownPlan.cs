using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>城市规划里的轴对齐矩形(中心 X,Z; W 为 x 向全宽, D 为 z 向全宽)。街道/小巷/河/农田都用它。</summary>
    public struct TownRect { public float X,Z,W,D; public TownRect(float x,float z,float w,float d){X=x;Z=z;W=w;D=d;} }
    public struct MortalSpot { public Vec3 Pos; public MortalState State; public int HouseId; public MortalSpot(Vec3 p,MortalState s,int h){Pos=p;State=s;HouseId=h;} }

    /// <summary>
    /// 废城(mortal_town): 一座被血洗过的古代县城。坐标 = Core 坐标(x 东+, z 南+)。
    /// 方城半边长 130(城墙厚 4 高 9), 四面正中城门 + 城门楼, 四角角楼; 城内十字主街(南北宽 14 / 东西宽 12) + x,z=±65 次街(宽 7) + 顺城街(宽 6) 把城分成 16 个街坊,
    /// 街坊中间有 3.5 米小巷; 中央血池广场(半径 31)北侧跨街一座鼓楼。功能分区: 北中县衙、东北寺庙与宝塔、西北粮仓马厩、东侧河渠(x=95)三桥与码头货栈、
    /// 主街连排商铺、十字口四角酒楼茶楼、南门内客栈、西南铁匠铺作坊, 其余民居与四合院、祠堂、土地庙、水井、牌坊、树、摊位; 城外农田农舍、坟地、驿亭。
    /// 房屋都是 BuildingShell.Hollow 生成的可进入空壳(门朝最近的街/巷), Structure.Hollow/Floors/DoorW/BackDoor/RoofH 供外观层按同一参数画。
    /// 城门(Gate)与角楼(CornerTower)、鼓楼(BellTower 跨街)、牌坊(Archway)、桥(Bridge)、驿亭(Pavilion)是定制盒子组合(Hollow=false), 盒子布局见各自生成函数的注释。
    /// 约 1/3 房屋开局半毁(Damaged, 屋顶开破洞, 见 RoofHole)。同一个 seed 结果完全确定(ArenaEnv 与外观层各 Build 一次, Id 一一对应)。
    /// </summary>
    public static class TownPlan
    {
        public const float WallHalf = 130, WallH = 9, WallThick = 4, PlazaR = 31, OuterR = 190, RiverX = 95, RiverW = 8;
        public static int LastSeed = 1;
        /// <summary>街道(主街/次街/顺城街/城外大路)。</summary>
        public static List<TownRect> Streets=new List<TownRect>();
        /// <summary>街坊里的小巷(3.5 米宽)。凡人逃跑、外观层铺地都可用。</summary>
        public static List<TownRect> Alleys=new List<TownRect>();
        public static List<TownRect> River=new List<TownRect>(), Fields=new List<TownRect>();
        /// <summary>师弟沈砚的三个候选藏身建筑 Id(粮仓甲廒 / 大雄宝殿 / 西南陈家民居), 与 HideSpotPos 一一对应(屋内的具体位置)。</summary>
        public static List<int> HideSpots=new List<int>(); public static List<Vec3> HideSpotPos=new List<Vec3>();
        public static List<MortalSpot> MortalSpots=new List<MortalSpot>();

        // ---------------- 生成期状态 ----------------
        static List<Structure> _list; static List<TownRect> _occ, _clear; static HashSet<Structure> _noDamage; static uint _r; static int _id;
        static uint Next(){ _r^=_r<<13; _r^=_r>>17; _r^=_r<<5; return _r; }
        static float R01() => (Next() & 0xFFFFFF) / 16777216f;
        static float Rf(float a, float b) => a + (b - a) * R01();
        static int Ri(int n) => (int)(Next() % (uint)n);
        static T Pick<T>(T[] a) => a[Ri(a.Length)];

        /// <summary>门朝向 → Yaw(BoxCol 约定: 局部 +lz 指向 (sin yaw, cos yaw))。S=0 N=π E=π/2 W=-π/2。</summary>
        public static float YawOf(char face) => face == 'N' ? MathF.PI : face == 'E' ? MathF.PI * .5f : face == 'W' ? -MathF.PI * .5f : 0f;
        static void L2W(float cx, float cz, float yaw, float lx, float lz, out float x, out float z) { float c = MathF.Cos(yaw), s = MathF.Sin(yaw); x = cx + lx * c + lz * s; z = cz - lx * s + lz * c; }
        static TownRect Foot(float x, float z, char face, float w, float d, float pad = .8f) => face == 'N' || face == 'S' ? new TownRect(x, z, w + pad, d + pad) : new TownRect(x, z, d + pad, w + pad);
        static bool Hit(TownRect a, TownRect b, float gap) => MathF.Abs(a.X - b.X) < (a.W + b.W) * .5f + gap && MathF.Abs(a.Z - b.Z) < (a.D + b.D) * .5f + gap;
        static float DistToOrigin(TownRect f) { float dx = MathF.Max(0, MathF.Abs(f.X) - f.W * .5f), dz = MathF.Max(0, MathF.Abs(f.Z) - f.D * .5f); return MathF.Sqrt(dx * dx + dz * dz); }

        /// <summary>城内空地检查: 不出街坊、不压街/巷/河、不进广场、不进留空区、不与已放置的建筑重叠(间距 gap)。</summary>
        static bool Free(TownRect f, float gap = .6f)
        {
            if (MathF.Abs(f.X) + f.W * .5f > 120.2f || MathF.Abs(f.Z) + f.D * .5f > 120.2f) return false;
            if (DistToOrigin(f) < PlazaR + .6f) return false;
            foreach (var s in Streets) if (Hit(f, s, .05f)) return false;
            foreach (var s in Alleys) if (Hit(f, s, .05f)) return false;
            foreach (var s in River) if (Hit(f, s, .6f)) return false;
            foreach (var s in _clear) if (Hit(f, s, 0)) return false;
            foreach (var s in _occ) if (Hit(f, s, gap)) return false;
            return true;
        }
        /// <summary>城外空地检查: 在城墙/角楼外、可走半径内, 不压路/河/田/出生留空区。</summary>
        static bool FreeOut(TownRect f, float gap = 1f)
        {
            if (!(MathF.Abs(f.X) - f.W * .5f > 137 || MathF.Abs(f.Z) - f.D * .5f > 137)) return false;
            float fx = MathF.Abs(f.X) + f.W * .5f, fz = MathF.Abs(f.Z) + f.D * .5f; if (fx * fx + fz * fz > (OuterR - 5) * (OuterR - 5)) return false;
            foreach (var s in Streets) if (Hit(f, s, .5f)) return false;
            foreach (var s in River) if (Hit(f, s, 1f)) return false;
            foreach (var s in Fields) if (Hit(f, s, .5f)) return false;
            foreach (var s in _clear) if (Hit(f, s, 0)) return false;
            foreach (var s in _occ) if (Hit(f, s, gap)) return false;
            return true;
        }

        static Structure Make(StructureKind k, string name, float x, float z, float yaw, float w, float d, float h, float hp, List<BoxCol> boxes, bool canDamage = true, bool indestructible = false)
        {
            var s = new Structure { Id = ++_id, Kind = k, Name = name, X = x, Z = z, Yaw = yaw, W = w, D = d, H = h, MaxHp = hp * Structure.HpK, Hp = hp * Structure.HpK, Indestructible = indestructible, State = StructState.Intact, Boxes = boxes, Seed = (int)(Next() & 0x7fffffff) };
            s.Variant = (int)((uint)s.Seed % 4u);
            _list.Add(s); if (!canDamage || indestructible) _noDamage.Add(s); return s;
        }
        static Structure Hollow(StructureKind k, string name, float x, float z, char face, float w, float d, float h, int floors, float doorW, bool back, float roofH, float hp)
            => HollowYaw(k, name, x, z, YawOf(face), w, d, h, floors, doorW, back, roofH, hp);
        static Structure HollowYaw(StructureKind k, string name, float x, float z, float yaw, float w, float d, float h, int floors, float doorW, bool back, float roofH, float hp)
        {
            var s = Make(k, name, x, z, yaw, w, d, h, hp, BuildingShell.Hollow(x, z, yaw, w, d, h, floors, doorW, back, roofH));
            s.Hollow = true; s.Floors = floors; s.DoorW = doorW; s.BackDoor = back; s.RoofH = roofH; return s;
        }
        static Structure Solid(StructureKind k, string name, float x, float z, float yaw, float w, float d, float h, float hp, bool canDamage = true, bool indestructible = false)
            => Make(k, name, x, z, yaw, w, d, h, hp, BuildingShell.Solid(x, z, yaw, w, d, h), canDamage, indestructible);
        /// <summary>局部坐标的实心块(用于院墙/围墙段): 每段一个 Structure。</summary>
        static Structure WallPiece(StructureKind k, string name, float cx, float cz, float yaw, float lx, float lz, float len, float thick, float h, float hp)
        {
            L2W(cx, cz, yaw, lx, lz, out float x, out float z);
            return Solid(k, name, x, z, yaw, len, thick, h, hp);
        }
        static Structure TryHollow(StructureKind k, string name, float x, float z, char face, float w, float d, float h, int floors, float doorW, bool back, float roofH, float hp)
        {
            var f = Foot(x, z, face, w, d); if (!Free(f)) return null; _occ.Add(f);
            return Hollow(k, name, x, z, face, w, d, h, floors, doorW, back, roofH, hp);
        }
        static void Reserve(float x0, float x1, float z0, float z1) => _occ.Add(new TownRect((x0 + x1) * .5f, (z0 + z1) * .5f, x1 - x0, z1 - z0));

        // ---------------- 公共: 半毁屋顶破洞 ----------------
        /// <summary>半毁房屋屋顶破洞的位置(局部坐标, 以建筑中心为原点, 与 BuildingShell 局部系一致)与半尺寸。外观层按此画破洞; Sim 进入 Damaged 时按此拆屋顶盒。</summary>
        public static bool RoofHole(Structure s, out float lx, out float lz, out float hw, out float hd)
        {
            lx = lz = hw = hd = 0; if (s == null || !s.Hollow || s.W < 4 || s.D < 4) return false;
            uint sd = (uint)s.Seed; hw = MathF.Min(1.7f, s.W * .18f); hd = MathF.Min(1.6f, s.D * .2f);
            lx = ((int)(sd >> 3 & 3u) % 3 - 1) * MathF.Max(0, s.W * .5f - hw - 1.2f) * .6f;
            lz = ((int)(sd >> 7 & 3u) % 3 - 1) * MathF.Max(0, s.D * .5f - hd - 1.2f) * .6f;
            return true;
        }
        /// <summary>把空壳建筑的整块屋顶换成"带破洞"的 4 块(只做一次)。从破洞可以飞进飞出。</summary>
        public static void OpenRoofHole(Structure s)
        {
            if (!RoofHole(s, out float hx, out float hz, out float hw, out float hd)) return;
            int idx = -1, n = 0;
            for (int i = 0; i < s.Boxes.Count; i++) { var b = s.Boxes[i]; if (MathF.Abs(b.Y0 - s.H) < .01f && MathF.Abs(b.Y1 - (s.H + s.RoofH)) < .01f) { idx = i; n++; } }
            if (idx < 0 || n != 1) return;     // 没有整块屋顶(或已经开过洞)
            var roof = s.Boxes[idx]; s.Boxes.RemoveAt(idx);
            float RX = s.W * .5f + .4f, RZ = s.D * .5f + .4f, y0 = roof.Y0, y1 = roof.Y1;
            void Add(float a0, float a1, float b0, float b1) { if (a1 - a0 > .05f && b1 - b0 > .05f) s.Boxes.Add(BuildingShell.Box(s.X, s.Z, s.Yaw, (a0 + a1) * .5f, (b0 + b1) * .5f, (a1 - a0) * .5f, (b1 - b0) * .5f, y0, y1)); }
            Add(-RX, hx - hw, -RZ, RZ); Add(hx + hw, RX, -RZ, RZ); Add(hx - hw, hx + hw, hz + hd, RZ); Add(hx - hw, hx + hw, -RZ, hz - hd);
        }

        // ---------------- 生成 ----------------
        public static List<Structure> Build(int seed)
        {
            LastSeed = seed;
            _list = new List<Structure>(); _occ = new List<TownRect>(); _clear = new List<TownRect>(); _noDamage = new HashSet<Structure>(); _id = 0;
            _r = (uint)seed * 2654435761u ^ 0x9e3779b9u; if (_r == 0) _r = 1;
            Streets.Clear(); Alleys.Clear(); River.Clear(); Fields.Clear(); HideSpots.Clear(); HideSpotPos.Clear(); MortalSpots.Clear();

            // 街道: 主街、次街、顺城街; 城外四条大路
            Streets.Add(new TownRect(0, 0, 14, 252)); Streets.Add(new TownRect(0, 0, 252, 12));
            for (int i = -1; i <= 1; i += 2) { Streets.Add(new TownRect(i * 65, 0, 7, 252)); Streets.Add(new TownRect(0, i * 65, 252, 7)); }
            Streets.Add(new TownRect(0, -123, 252, 6)); Streets.Add(new TownRect(0, 123, 252, 6)); Streets.Add(new TownRect(-123, 0, 6, 252)); Streets.Add(new TownRect(123, 0, 6, 252));
            Streets.Add(new TownRect(0, 160, 10, 60)); Streets.Add(new TownRect(0, -160, 8, 60)); Streets.Add(new TownRect(160, 0, 60, 8)); Streets.Add(new TownRect(-160, 0, 60, 8));
            River.Add(new TownRect(RiverX, 0, RiverW, 330));
            // 城外农田(四面)
            foreach (int sx in new[] { -1, 1 }) { Fields.Add(new TownRect(sx * 48, 156, 44, 32)); Fields.Add(new TownRect(sx * 48, -156, 44, 32)); Fields.Add(new TownRect(156, sx * 48, 32, 44)); Fields.Add(new TownRect(-156, sx * 48, 32, 44)); }
            // 留空区: 城外出生点 (0,150) 与南门外大路; 联机出生排(z=±78, |x|<28): 北为衙前空场, 南为南市空场
            _clear.Add(new TownRect(0, 155, 28, 50)); _clear.Add(new TownRect(0, -78, 58, 18)); _clear.Add(new TownRect(0, 78, 58, 18));

            CityWalls();
            Plaza();
            YamenDistrict();
            GranaryDistrict();
            TempleDistrict();
            Restaurants();
            InnDistrict();
            SmithyDistrict();
            Landmarks();
            Residential();
            Docks();
            WellsAndTrees();
            Stalls();
            Countryside();

            // 开局约 1/3 半毁(城墙/城门/角楼/井/桥等除外)
            foreach (var s in _list)
            {
                if (_noDamage.Contains(s)) continue;
                uint v = (uint)s.Seed * 2246822519u; v ^= v >> 13;
                if (v % 3u != 0) continue;
                s.State = StructState.Damaged; s.Hp = s.MaxHp * (.36f + (v >> 5) % 20u * .01f);
                if (s.Hollow) OpenRoofHole(s);
            }
            PlaceHideSpots();
            Ruin();
            PlaceMortals();
            var result = _list; _list = null; _occ = null; _clear = null; _noDamage = null; return result;
        }

        // ---------------- 城墙 / 城门 / 角楼 / 马道 ----------------
        static void CityWalls()
        {
            string[] sideName = { "北", "南", "西", "东" };
            for (int side = 0; side < 4; side++)
            {
                bool ns = side < 2; float c = side == 0 || side == 2 ? -WallHalf : WallHalf; float yaw = ns ? 0 : MathF.PI * .5f;
                var segs = new List<(float a, float b)>();
                if (ns) { segs.AddRange(new[] { (-125f, -105f), (-105f, -86f), (-86f, -67f), (-67f, -48f), (-48f, -29f), (-29f, -10f), (10f, 29f), (29f, 48f), (48f, 67f), (67f, 89f), (101f, 113f), (113f, 125f) }); }
                else segs.AddRange(new[] { (-125f, -105f), (-105f, -86f), (-86f, -67f), (-67f, -48f), (-48f, -29f), (-29f, -10f), (10f, 29f), (29f, 48f), (48f, 67f), (67f, 86f), (86f, 105f), (105f, 125f) });
                int k = 0;
                foreach (var sg in segs)
                {
                    float m = (sg.a + sg.b) * .5f, len = sg.b - sg.a; float x = ns ? m : c, z = ns ? c : m;
                    Solid(StructureKind.Wall, "城墙·" + sideName[side] + (++k), x, z, yaw, len, WallThick, WallH, 2500, false);
                }
                if (ns)
                {   // 水门: 河渠穿城处, 门洞高 3.5(水面以上可穿行), 上面是城墙
                    float x = RiverX, z = c; var st = Make(StructureKind.Wall, "城墙·" + sideName[side] + "水门", x, z, 0, 12, WallThick, WallH, 2500, new List<BoxCol> { new BoxCol(x, z, 6, WallThick * .5f, 0, 3.5f, WallH) }, false);
                    st.DoorW = 12;
                }
                CityGate(side);
            }
            for (int i = 0; i < 4; i++)
            {   // 角楼: 实心墩台 12×12 高 9 + 台上空心楼 9×9 高 4.2(门朝城内南北向), 墩台顶与城墙顶齐平
                float x = i % 2 == 0 ? -WallHalf : WallHalf, z = i < 2 ? -WallHalf : WallHalf; char face = z < 0 ? 'S' : 'N'; float yaw = YawOf(face);
                var boxes = new List<BoxCol> { new BoxCol(x, z, 6, 6, 0, 0, WallH) };
                foreach (var b in BuildingShell.Hollow(x, z, yaw, 9, 9, 4.2f, 1, 1.8f, false, 2.2f)) boxes.Add(Lift(b, WallH));
                var s = Make(StructureKind.CornerTower, (z < 0 ? "北" : "南") + (x < 0 ? "西" : "东") + "角楼", x, z, yaw, 12, 12, WallH + 4.2f, 3000, boxes, false);
                s.RoofH = 2.2f; s.DoorW = 1.8f;
            }
        }
        static BoxCol Lift(BoxCol b, float dy) { b.Y0 += dy; b.Y1 += dy; return b; }

        /// <summary>
        /// 城门: 局部 +lz 朝城内。两个门墩(lx=±7, 半宽 3, 半深 5, 高 9) + 门洞上方门楣(半宽 4, y 6.5~9) + 城门楼(18×8 空壳, 檐高 4.5, 底在 y=9, 前后开门)。
        /// 门洞宽 8 高 6.5 可穿行; 城门旁沿城墙内侧一道马道(StructureKind.Stairs, 30 级 × 0.3 米) 可走上城墙顶与城门楼。
        /// </summary>
        static void CityGate(int side)
        {
            string[] nm = { "北门", "南门", "西门", "东门" };
            float x = side == 2 ? -WallHalf : side == 3 ? WallHalf : 0, z = side == 0 ? -WallHalf : side == 1 ? WallHalf : 0;
            char face = side == 0 ? 'S' : side == 1 ? 'N' : side == 2 ? 'E' : 'W'; float yaw = YawOf(face);
            var boxes = new List<BoxCol>
            {
                BuildingShell.Box(x, z, yaw, -7, 0, 3, 5, 0, WallH), BuildingShell.Box(x, z, yaw, 7, 0, 3, 5, 0, WallH),
                BuildingShell.Box(x, z, yaw, 0, 0, 4, 5, 6.5f, WallH),
            };
            foreach (var b in BuildingShell.Hollow(x, z, yaw, 18, 8, 4.5f, 1, 2.4f, true, 2.4f)) boxes.Add(Lift(b, WallH));
            var g = Make(StructureKind.Gate, nm[side], x, z, yaw, 20, 10, WallH + 4.5f, 3500, boxes, false);
            g.DoorW = 8; g.BackDoor = true; g.RoofH = 2.4f; g.Floors = 1;
            // 马道: 城墙内侧(局部 lz 2.2~5), lx 从 11 到 26 逐级升高到城墙顶
            var steps = new List<BoxCol>(); int n = (int)(WallH / .3f);
            for (int k = 0; k < n; k++) steps.Add(BuildingShell.Box(x, z, yaw, 11 + (k + .5f) * .5f, 3.6f, .27f, 1.4f, 0, (k + 1) * .3f));
            L2W(x, z, yaw, 18.5f, 3.6f, out float sx, out float sz);
            var st = Make(StructureKind.Stairs, nm[side] + "马道", sx, sz, yaw, 15, 2.8f, WallH, 1, steps, false, true);
        }

        // ---------------- 广场 / 鼓楼 / 牌坊 ----------------
        static void Plaza()
        {
            // 鼓楼: 跨南北主街, 广场北侧。两墩(x∈[-8,-3],[3,8], z -49~-39, 高 6) + 门洞上方楼板(y 4.6~6) + 台上空心楼 14×9 檐高 4.2(门朝南)
            float x = 0, z = -44; var boxes = new List<BoxCol> { new BoxCol(-5.5f, z, 2.5f, 5, 0, 0, 6), new BoxCol(5.5f, z, 2.5f, 5, 0, 0, 6), new BoxCol(0, z, 3, 5, 0, 4.6f, 6) };
            foreach (var b in BuildingShell.Hollow(x, z, 0, 14, 9, 4.2f, 1, 2.2f, true, 2.4f)) boxes.Add(Lift(b, 6));
            var s = Make(StructureKind.BellTower, "鼓楼", x, z, 0, 16, 10, 10.2f, 1800, boxes);
            s.DoorW = 6; s.RoofH = 2.4f; s.BackDoor = true;
            _occ.Add(new TownRect(0, z, 17, 11));
        }
        /// <summary>牌坊: 跨街, 两柱(lx=±5) + 额枋(y 6~8)。门洞宽 9。</summary>
        static void Archway(string name, float x, float z, char face)
        {
            float yaw = YawOf(face);
            var b = new List<BoxCol> { BuildingShell.Box(x, z, yaw, -5, 0, .5f, .5f, 0, 8), BuildingShell.Box(x, z, yaw, 5, 0, .5f, .5f, 0, 8), BuildingShell.Box(x, z, yaw, 0, 0, 5.6f, .45f, 6, 8) };
            var s = Make(StructureKind.Archway, name, x, z, yaw, 11, 1, 8, 800, b); s.DoorW = 9;
        }

        // ---------------- 北中: 县衙 ----------------
        static void YamenDistrict()
        {
            const float ax = -36;
            Solid(StructureKind.Yamen, "县衙·照壁", ax, -71.5f, 0, 11, 1.2f, 4, 900);
            Hollow(StructureKind.Yamen, "县衙·大门", ax, -90.5f, 'S', 12, 7, 5, 1, 3.5f, true, 2.2f, 1200);
            Hollow(StructureKind.Yamen, "县衙·仪门", ax, -100, 'S', 10, 5, 4.5f, 1, 3, true, 2f, 900);
            Hollow(StructureKind.Yamen, "县衙·正堂", ax, -111.5f, 'S', 20, 12, 2 * BuildingShell.StoryH, 2, 4, false, 2.8f, 2000);
            Hollow(StructureKind.Yamen, "县衙·西吏舍", ax - 11.2f, -100, 'E', 8, 4.4f, 3.8f, 1, 1.8f, false, 1.6f, 600);
            Hollow(StructureKind.Yamen, "县衙·东吏舍", ax + 11.2f, -100, 'W', 8, 4.4f, 3.8f, 1, 1.8f, false, 1.6f, 600);
            float h = 3.2f;
            Solid(StructureKind.Wall, "县衙围墙", ax - 14, -104.5f, 0, .6f, 28, h, 500); Solid(StructureKind.Wall, "县衙围墙", ax + 14, -104.5f, 0, .6f, 28, h, 500);
            Solid(StructureKind.Wall, "县衙围墙", ax, -118.8f, 0, 28.6f, .6f, h, 500);
            Solid(StructureKind.Wall, "县衙围墙", ax - 10.1f, -90.5f, 0, 7.8f, .6f, h, 400); Solid(StructureKind.Wall, "县衙围墙", ax + 10.1f, -90.5f, 0, 7.8f, .6f, h, 400);
            Solid(StructureKind.Well, "水井", ax + 6, -104, 0, 1.6f, 1.6f, .8f, 1, false, true);
            Reserve(ax - 15, ax + 15, -120, -86.5f); _occ.Add(new TownRect(ax, -71.5f, 12, 2));
        }

        // ---------------- 西北: 粮仓区 + 马厩 ----------------
        static void GranaryDistrict()
        {
            string[] nm = { "甲", "乙", "丙", "丁" }; int i = 0;
            foreach (float z in new[] { -110.5f, -95f }) foreach (float x in new[] { -110f, -94f })
                Hollow(StructureKind.Granary, "常平仓·" + nm[i++] + "廒", x, z, 'S', 12, 9, 6, 1, 3, false, 2.2f, 900);
            float h = 3.5f;
            Solid(StructureKind.Wall, "仓院围墙", -118, -99, 0, .6f, 38, h, 500); Solid(StructureKind.Wall, "仓院围墙", -86, -99, 0, .6f, 38, h, 500);
            Solid(StructureKind.Wall, "仓院围墙", -102, -118, 0, 32.6f, .6f, h, 500);
            Solid(StructureKind.Wall, "仓院围墙", -111, -80, 0, 14.6f, .6f, h, 400); Solid(StructureKind.Wall, "仓院围墙", -93, -80, 0, 14.6f, .6f, h, 400);
            Hollow(StructureKind.Stable, "驿马厩", -76.5f, -101, 'E', 20, 11, 4.2f, 1, 6, false, 1.6f, 500);
            Hollow(StructureKind.Warehouse, "草料房", -76.5f, -81, 'E', 9, 9, 4.2f, 1, 3, false, 1.6f, 600);
            Solid(StructureKind.Well, "水井", -102, -84.5f, 0, 1.6f, 1.6f, .8f, 1, false, true);
            Reserve(-120, -68.5f, -120, -75.5f);
        }

        // ---------------- 东北: 寺庙 + 宝塔 ----------------
        static void TempleDistrict()
        {
            const float ax = 79.3f; float h = 3f;
            Hollow(StructureKind.Temple, "大觉寺·山门", ax, -72.5f, 'S', 10, 6, 5, 1, 3.5f, true, 2.2f, 1500);
            Hollow(StructureKind.BellTower, "大觉寺·钟楼", 73.8f, -82, 'E', 6, 6, 2 * BuildingShell.StoryH, 2, 1.8f, false, 2f, 1500);
            var hall = Hollow(StructureKind.Temple, "大觉寺·大雄宝殿", ax, -95, 'S', 18, 14, 8, 1, 5, true, 3.6f, 2200);
            Solid(StructureKind.Statue, "大觉寺·佛像", ax, -98.6f, 0, 4, 2.2f, 5, 1200);
            Make(StructureKind.Pagoda, "大觉寺塔", ax, -111, 0, 9, 9, 7 * 3.4f, 3000, BuildingShell.Pagoda(ax, -111, 0, 9, 7));
            Solid(StructureKind.Wall, "寺院围墙", 69.6f, -94.5f, 0, .6f, 50, h, 500); Solid(StructureKind.Wall, "寺院围墙", 89.2f, -94.5f, 0, .6f, 50, h, 500);
            Solid(StructureKind.Wall, "寺院围墙", 79.4f, -119.5f, 0, 20.2f, .6f, h, 500);
            Solid(StructureKind.Wall, "寺院围墙", 71.8f, -69.8f, 0, 4.4f, .6f, h, 300); Solid(StructureKind.Wall, "寺院围墙", 86.8f, -69.8f, 0, 4.4f, .6f, h, 300);
            Solid(StructureKind.Well, "水井", 85.5f, -80, 0, 1.6f, 1.6f, .8f, 1, false, true);
            Reserve(68.5f, 90.2f, -120, -68.5f);
        }

        // ---------------- 十字口四角: 酒楼 / 茶楼 ----------------
        static void Restaurants()
        {
            string[] nm = { "醉仙楼", "清风茶楼", "聚福酒楼", "望江茶楼" }; int i = 0;
            foreach (float z in new[] { -38f, 38f }) foreach (float x in new[] { -16f, 16f })
            {
                char face = x < 0 ? 'E' : 'W';
                var f = Foot(x, z, face, 14, 16); _occ.Add(f);
                Hollow(StructureKind.Restaurant, nm[i++], x, z, face, 14, 16, 2 * BuildingShell.StoryH, 2, 3.2f, true, 2.6f, 1400);
            }
        }

        // ---------------- 南门内: 客栈(三层带后院) ----------------
        static void InnDistrict()
        {
            var f = Foot(17, 104, 'W', 20, 16); _occ.Add(f);
            Hollow(StructureKind.Inn, "悦来客栈", 17, 104, 'W', 20, 16, 3 * BuildingShell.StoryH, 3, 3.2f, true, 2.6f, 1400);
            float h = 2.6f;   // 后院: 院墙 + 马棚
            Solid(StructureKind.Wall, "客栈后院墙", 33.5f, 104, 0, .6f, 22, h, 300);
            Solid(StructureKind.Wall, "客栈后院墙", 29.2f, 93.2f, 0, 9, .6f, h, 300); Solid(StructureKind.Wall, "客栈后院墙", 29.2f, 114.8f, 0, 9, .6f, h, 300);
            Hollow(StructureKind.Stable, "客栈马棚", 29.3f, 109, 'N', 6, 4.5f, 3.4f, 1, 3.5f, false, 1.4f, 400);
            Reserve(8.5f, 34.5f, 92.5f, 115.5f);
        }

        // ---------------- 西南: 铁匠铺 + 作坊 ----------------
        static void SmithyDistrict()
        {
            var sm = TryHollow(StructureKind.Smithy, "张记铁匠铺", -108, 74.5f, 'N', 14, 10, 5, 1, 6, false, 1.8f, 700);
            if (sm != null)
            {   // 炉膛 + 烟囱(实心, 属于铁匠铺)
                sm.Boxes.Add(BuildingShell.Box(sm.X, sm.Z, sm.Yaw, 4.5f, -2.8f, .8f, .8f, 0, 10.5f));
                sm.Boxes.Add(BuildingShell.Box(sm.X, sm.Z, sm.Yaw, 1.5f, -1.5f, 1.2f, .9f, 0, 1.1f));
            }
            TryHollow(StructureKind.Workshop, "木作坊", -89, 74, 'N', 12, 9, 4.6f, 1, 3.2f, true, 1.8f, 700);
            TryHollow(StructureKind.Workshop, "染坊", -106, 113.5f, 'S', 14, 10, 4.6f, 1, 3.2f, false, 1.8f, 700);
            TryHollow(StructureKind.Workshop, "酒坊", -88, 114, 'S', 12, 9, 4.6f, 1, 3.2f, false, 1.8f, 700);
            TryHollow(StructureKind.Dwelling, "陈家民居", -115.5f, 102, 'W', 9, 8, 4.2f, 1, 1.8f, true, 1.6f, 600);
        }

        // ---------------- 祠堂 / 土地庙 / 牌坊 / 桥 ----------------
        static void Landmarks()
        {
            TryHollow(StructureKind.AncestralHall, "李氏祠堂", 40, -104, 'S', 16, 12, 6, 1, 3.2f, true, 2.4f, 1200);
            TryHollow(StructureKind.AncestralHall, "王氏宗祠", -94, 55, 'S', 16, 12, 6, 1, 3.2f, true, 2.4f, 1200);
            TryHollow(StructureKind.Shrine, "土地庙", -71.5f, -10.5f, 'E', 4, 4, 3, 1, 1.4f, false, 1.2f, 300);
            TryHollow(StructureKind.Shrine, "土地庙", 71.5f, 10.5f, 'W', 4, 4, 3, 1, 1.4f, false, 1.2f, 300);
            TryHollow(StructureKind.Shrine, "土地庙", -71.5f, 72, 'E', 4, 4, 3, 1, 1.4f, false, 1.2f, 300);
            TryHollow(StructureKind.Shrine, "土地庙", 71.5f, -58, 'W', 4, 4, 3, 1, 1.4f, false, 1.2f, 300);
            Archway("北街牌坊", 0, -96, 'S'); Archway("南街牌坊", 0, 96, 'N');
            // 石桥(不可破坏): 拱形桥面 5 级(高 .3 .6 .9 .6 .3), 横跨河渠 x 89~101
            foreach (var (z, w, nm) in new[] { (0f, 13f, "东大街石桥"), (-65f, 8f, "北街石桥"), (65f, 8f, "南街石桥") })
            {
                var b = new List<BoxCol>(); float[] tops = { .3f, .6f, .9f, .6f, .3f };
                for (int k = 0; k < 5; k++) b.Add(new BoxCol(RiverX - 6 + (k + .5f) * 2.4f, z, 1.2f, w * .5f, 0, 0, tops[k]));
                Make(StructureKind.Bridge, nm, RiverX, z, 0, 12, w, .9f, 1, b, false, true); _occ.Add(new TownRect(RiverX, z, 12, w));
            }
        }

        // ---------------- 码头(不可破坏的低平台, 在河东岸货栈前) ----------------
        static void Docks()
        {
            foreach (float z in new[] { -38f, 32f, 92f })
                { Make(StructureKind.Bridge, "码头", RiverX + 5.6f, z, 0, 3.2f, 12, .45f, 1, BuildingShell.Solid(RiverX + 5.6f, z, 0, 3.2f, 12, .45f), false, true); _occ.Add(new TownRect(RiverX + 5.6f, z, 3.2f, 12)); }
        }

        // ---------------- 街坊民居/商铺/四合院 ----------------
        struct BSpec { public StructureKind K; public string Name; public float W, D, H, DoorW, RoofH, Hp; public int Floors; public bool Back, Court; }
        static readonly string[] ShopNames = { "布庄", "米铺", "药铺", "当铺", "杂货铺", "香烛铺", "茶叶铺", "绸缎庄", "酱园", "成衣铺", "油坊", "钱庄", "肉铺", "铁器铺", "书肆", "胭脂铺" };
        static BSpec Shop() { float w = Rf(7, 9.5f); return new BSpec { K = StructureKind.Shop, Name = "商铺·" + Pick(ShopNames), W = w, D = Rf(9, 10.5f), H = 2 * BuildingShell.StoryH, Floors = 2, DoorW = MathF.Min(3.6f, w * .42f), Back = R01() < .5f, RoofH = 2.2f, Hp = 800 }; }
        static BSpec House(float maxD) { return new BSpec { K = StructureKind.Dwelling, Name = "民居", W = Rf(7.5f, 10.5f), D = MathF.Min(maxD, Rf(6.5f, 8.5f)), H = Rf(3.8f, 4.4f), Floors = 1, DoorW = 1.8f, Back = R01() < .3f, RoofH = 1.7f, Hp = 600 }; }
        static BSpec Court(float maxD) { return new BSpec { K = StructureKind.CourtyardHouse, Name = "四合院", W = Rf(15, 18), D = MathF.Min(maxD, Rf(14, 17)), Court = true }; }

        static bool Place(BSpec sp, float x, float z, char face)
        {
            if (sp.Court) return Courtyard(x, z, face, sp.W, sp.D);
            return TryHollow(sp.K, sp.Name, x, z, face, sp.W, sp.D, sp.H, sp.Floors, sp.DoorW, sp.Back, sp.RoofH, sp.Hp) != null;
        }

        /// <summary>沿矩形 [x0,x1]×[z0,z1] 的一边排一排房子, face 为门的朝向(也就是靠哪条边: 'N' 靠北边门朝北)。</summary>
        static void Row(float x0, float x1, float z0, float z1, char face, Func<BSpec> pick, float setback = .5f)
        {
            bool alongX = face == 'N' || face == 'S'; float end = alongX ? x1 : z1, cur = (alongX ? x0 : z0) + Rf(.3f, 1.5f);
            for (int guard = 0; guard < 80; guard++)
            {
                var sp = pick(); if (cur + sp.W > end) { if (cur + 7 > end) break; cur += 1.5f; continue; }
                float c = cur + sp.W * .5f, x, z;
                if (face == 'N') { x = c; z = z0 + setback + sp.D * .5f; }
                else if (face == 'S') { x = c; z = z1 - setback - sp.D * .5f; }
                else if (face == 'W') { z = c; x = x0 + setback + sp.D * .5f; }
                else { z = c; x = x1 - setback - sp.D * .5f; }
                if (Place(sp, x, z, face)) cur += sp.W + Rf(1.4f, 3f); else cur += 1.6f;
            }
        }

        /// <summary>
        /// 四合院(多个结构): 院墙 4 面(前墙中间 2.6 米院门)、正房(后部, 门朝院心)、东西厢房(门朝院心)。全部 StructureKind.CourtyardHouse。
        /// </summary>
        static bool Courtyard(float x, float z, char face, float w, float d)
        {
            var f = Foot(x, z, face, w, d, .4f); if (!Free(f)) return false; _occ.Add(f);
            float yaw = YawOf(face), hw = w * .5f, hd = d * .5f, h = 2.6f, t = .5f, gate = 2.6f;
            float side = (w - gate) * .5f;
            WallPiece(StructureKind.CourtyardHouse, "四合院·院墙", x, z, yaw, -hw + side * .5f, hd - t * .5f, side, t, h, 350);
            WallPiece(StructureKind.CourtyardHouse, "四合院·院墙", x, z, yaw, hw - side * .5f, hd - t * .5f, side, t, h, 350);
            WallPiece(StructureKind.CourtyardHouse, "四合院·院墙", x, z, yaw, 0, -hd + t * .5f, w, t, h, 350);
            {   // 左右院墙(局部沿 lz): 用旋转 90° 的长条
                L2W(x, z, yaw, -hw + t * .5f, 0, out float wx, out float wz); Solid(StructureKind.CourtyardHouse, "四合院·院墙", wx, wz, yaw, t, d - 2 * t, h, 350);
                L2W(x, z, yaw, hw - t * .5f, 0, out wx, out wz); Solid(StructureKind.CourtyardHouse, "四合院·院墙", wx, wz, yaw, t, d - 2 * t, h, 350);
            }
            float md = 5.5f; L2W(x, z, yaw, 0, -hd + t + .2f + md * .5f, out float mx, out float mz);
            HollowYaw(StructureKind.CourtyardHouse, "四合院·正房", mx, mz, yaw, w - 2 * t - .6f, md, 4.4f, 1, 2, false, 1.8f, 650);
            float sideLen = d - 2 * t - md - .2f - 4f;
            if (sideLen >= 4.5f)
            {
                float sw = 4f, lz = -hd + t + .2f + md + .4f + sideLen * .5f;
                L2W(x, z, yaw, hw - t - .2f - sw * .5f, lz, out float ex, out float ez); HollowYaw(StructureKind.CourtyardHouse, "四合院·东厢", ex, ez, yaw - MathF.PI * .5f, sideLen, sw, 3.8f, 1, 1.6f, false, 1.5f, 450);
                L2W(x, z, yaw, -hw + t + .2f + sw * .5f, lz, out ex, out ez); HollowYaw(StructureKind.CourtyardHouse, "四合院·西厢", ex, ez, yaw + MathF.PI * .5f, sideLen, sw, 3.8f, 1, 1.6f, false, 1.5f, 450);
            }
            return true;
        }

        enum St { Main, Second, Ring, Alley }
        static Func<BSpec> PickFor(St s, float maxD)
        {
            switch (s)
            {
                case St.Main: return () => Shop();
                case St.Second: return () => R01() < .45f ? Shop() : House(maxD);
                case St.Ring: return () => R01() < .2f && maxD >= 12 ? Court(maxD) : House(maxD);
                default: return () => R01() < .3f && maxD >= 12 ? Court(maxD) : House(maxD);
            }
        }
        static St EdgeType(float v) { float a = MathF.Abs(v); return a < 8 ? St.Main : a > 110 ? St.Ring : St.Second; }

        /// <summary>16 个街坊(东侧两列被河分成两条)。每坊中间一条小巷, 两半各沿外街与小巷排房; 主街一侧优先排商铺。功能区已占的地方自动跳过。</summary>
        static void Residential()
        {
            float[][] xs = { new[] { -120f, -68.5f }, new[] { -61.5f, -7f }, new[] { 7f, 61.5f }, new[] { 68.5f, 90.2f }, new[] { 99.8f, 120f } };
            float[][] zs = { new[] { -120f, -68.5f }, new[] { -61.5f, -6f }, new[] { 6f, 61.5f }, new[] { 68.5f, 120f } };
            foreach (var xr in xs) foreach (var zr in zs)
            {
                float x0 = xr[0], x1 = xr[1], z0 = zr[0], z1 = zr[1];
                bool eastStrip = x0 > 99, westStrip = x0 > 68 && x0 < 69;
                if (eastStrip)
                {   // 河东: 临河货栈(门朝河, 后门朝顺城街) + 顺城街民居
                    Row(x0, x1, z0, z1, 'W', () => new BSpec { K = StructureKind.Warehouse, Name = "货栈", W = Rf(10, 14), D = 9, H = 5, Floors = 1, DoorW = 4, Back = true, RoofH = 2, Hp = 900 }, 3.6f);
                    Row(x0, x1, z0, z1, 'E', PickFor(St.Ring, 6.5f)); continue;
                }
                if (westStrip)
                {   // 次街与河之间的窄条: 面向 x=65 次街一排, 背河一排
                    Row(x0, x1, z0, z1, 'W', PickFor(St.Second, 9)); Row(x0, x1, z0, z1, 'E', PickFor(St.Alley, 7.5f), 1.2f);
                    Row(x0, x1, z0, z1, 'N', PickFor(EdgeType(z0), 8)); Row(x0, x1, z0, z1, 'S', PickFor(EdgeType(z1), 8)); continue;
                }
                bool nearMainNS = MathF.Abs(x1) < 8 || MathF.Abs(x0) < 8;
                if (nearMainNS)
                {   // 小巷南北向: 两半各面向东西两条街
                    float xm = (x0 + x1) * .5f; AddAlley(new TownRect(xm, (z0 + z1) * .5f, 3.5f, z1 - z0));
                    float ha = xm - 1.75f, hb = xm + 1.75f;
                    char outerFace = x0 < 0 ? 'W' : 'E'; float halfD = (x1 - x0) * .5f - 1.75f;
                    // 主街一侧(内侧)先排商铺
                    if (x0 < 0) Row(hb, x1, z0, z1, 'E', PickFor(St.Main, 10)); else Row(x0, ha, z0, z1, 'W', PickFor(St.Main, 10));
                    if (x0 < 0) Row(x0, ha, z0, z1, 'W', PickFor(EdgeType(x0), 9)); else Row(hb, x1, z0, z1, 'E', PickFor(EdgeType(x1), 9));
                    // 面向小巷的背街一排
                    Row(x0, ha, z0, z1, 'E', PickFor(St.Alley, halfD - 11)); Row(hb, x1, z0, z1, 'W', PickFor(St.Alley, halfD - 11));
                    Row(x0, x1, z0, z1, 'N', PickFor(EdgeType(z0), 8)); Row(x0, x1, z0, z1, 'S', PickFor(EdgeType(z1), 8));
                }
                else
                {   // 小巷东西向
                    float zm = (z0 + z1) * .5f; AddAlley(new TownRect((x0 + x1) * .5f, zm, x1 - x0, 3.5f));
                    float ha = zm - 1.75f, hb = zm + 1.75f, halfD = (z1 - z0) * .5f - 1.75f;
                    Row(x0, x1, z0, ha, 'N', PickFor(EdgeType(z0), 10)); Row(x0, x1, hb, z1, 'S', PickFor(EdgeType(z1), 10));
                    Row(x0, x1, z0, ha, 'S', PickFor(St.Alley, halfD - 11)); Row(x0, x1, hb, z1, 'N', PickFor(St.Alley, halfD - 11));
                    Row(x0, x1, z0, z1, 'W', PickFor(EdgeType(x0), 8)); Row(x0, x1, z0, z1, 'E', PickFor(EdgeType(x1), 8));
                }
            }
        }

        /// <summary>小巷穿过功能区(县衙/粮仓/祠堂/客栈等已占地)时不开。</summary>
        static void AddAlley(TownRect a) { foreach (var o in _occ) if (Hit(a, o, 0)) return; Alleys.Add(a); }

        // ---------------- 每坊水井 + 树 ----------------
        static void WellsAndTrees()
        {
            float[][] xs = { new[] { -120f, -68.5f }, new[] { -61.5f, -7f }, new[] { 7f, 61.5f }, new[] { 68.5f, 90.2f }, new[] { 99.8f, 120f } };
            float[][] zs = { new[] { -120f, -68.5f }, new[] { -61.5f, -6f }, new[] { 6f, 61.5f }, new[] { 68.5f, 120f } };
            int bi = 0;
            foreach (var xr in xs) foreach (var zr in zs)
            {
                bi++;
                float cx = (xr[0] + xr[1]) * .5f, cz = (zr[0] + zr[1]) * .5f;
                TryScatter(xr, zr, cx, cz, 2.0f, (x, z) => Solid(StructureKind.Well, "水井", x, z, 0, 1.6f, 1.6f, .8f, 1, false, true));      // 功能区(县衙/寺/仓)的井在各自院里
                int nt = bi % 3 == 0 ? 3 : 2;
                for (int k = 0; k < nt; k++) TryScatter(xr, zr, Rf(xr[0], xr[1]), Rf(zr[0], zr[1]), 1.6f, (x, z) => Solid(StructureKind.Tree, Pick(new[] { "老槐树", "柳树", "榆树", "枣树" }), x, z, 0, 1.0f, 1.0f, 7.5f, 150));
            }
        }
        static bool TryScatter(float[] xr, float[] zr, float cx, float cz, float size, Action<float, float> place)
        {
            for (int ring = 0; ring < 14; ring++)
                for (int k = 0; k < 10; k++)
                {
                    float a = k * .628f + ring * .37f, r = ring * 2.2f, x = cx + MathF.Cos(a) * r, z = cz + MathF.Sin(a) * r;
                    if (x < xr[0] + 1 || x > xr[1] - 1 || z < zr[0] + 1 || z > zr[1] - 1) continue;
                    var f = new TownRect(x, z, size, size); if (!Free(f, .8f)) continue;
                    _occ.Add(f); place(x, z); return true;
                }
            return false;
        }

        // ---------------- 主街摊位(多半翻倒) ----------------
        static void Stalls()
        {
            foreach (float z in new[] { -62f, -56f, -34f, 46f, 54f, 60f, 100f, 108f, -104f, -112f })
                foreach (int sd in new[] { -1, 1 })
                {
                    if (MathF.Abs(z) < 33) continue;
                    bool fallen = R01() < .6f; float x = sd * 5.3f + Rf(-.3f, .3f);
                    Solid(StructureKind.Stall, fallen ? "翻倒的摊位" : "摊位", x, z, fallen ? Rf(-.5f, .5f) : 0, 2.4f, 1.4f, fallen ? .9f : 2.2f, 60);
                }
            foreach (float x in new[] { -112f, -100f, -56f, -46f, 40f, 50f, 58f, 74f, 84f, 108f })
                foreach (int sd in new[] { -1, 1 })
                {
                    bool fallen = R01() < .6f; float z = sd * 4.4f + Rf(-.3f, .3f);
                    Solid(StructureKind.Stall, fallen ? "翻倒的摊位" : (R01() < .5f ? "板车" : "摊位"), x, z, MathF.PI * .5f + (fallen ? Rf(-.5f, .5f) : 0), 2.4f, 1.4f, fallen ? .9f : 2.2f, 60);
                }
        }

        // ---------------- 城外: 农舍、驿亭、坟地、树 ----------------
        static void Countryside()
        {
            var farms = new (float x, float z, char f)[] { (-84, 152, 'E'), (80, 152, 'W'), (-84, -152, 'E'), (80, -152, 'W'), (152, -84, 'S'), (152, 82, 'N'), (-152, -84, 'S'), (-152, 82, 'N'), (-14, -176, 'S'), (176, 14, 'W') };
            int n = 0;
            foreach (var fm in farms)
            {
                var f = Foot(fm.x, fm.z, fm.f, 10, 7); if (!FreeOut(f)) continue; _occ.Add(f);
                Hollow(StructureKind.Farmhouse, "农舍", fm.x, fm.z, fm.f, 10, 7, 4, 1, 1.8f, false, 1.7f, 500); n++;
            }
            {   // 驿亭: 4 柱 + 顶(y 3~3.8), 西门外大路北侧
                float x = -160, z = -10; var b = new List<BoxCol>();
                foreach (float px in new[] { -2.8f, 2.8f }) foreach (float pz in new[] { -2.8f, 2.8f }) b.Add(new BoxCol(x + px, z + pz, .25f, .25f, 0, 0, 3));
                b.Add(new BoxCol(x, z, 3.8f, 3.8f, 0, 3, 3.8f));
                var s = Make(StructureKind.Pavilion, "驿亭", x, z, 0, 7.6f, 7.6f, 3, 400, b); s.RoofH = .8f; _occ.Add(new TownRect(x, z, 8, 8));
            }
            for (int i = 0; i < 6; i++) { float x = -150 + (i % 3) * 4.5f, z = -104 + (i / 3) * 5; Solid(StructureKind.Shrine, "坟冢", x, z, 0, 2, 3, 1.0f, 200); _occ.Add(new TownRect(x, z, 2.5f, 3.5f)); }
            for (int i = 0; i < 12; i++)
            {
                float a = i * .5236f + .2f, r = Rf(150, 175), x = MathF.Cos(a) * r, z = MathF.Sin(a) * r; var f = new TownRect(x, z, 1.4f, 1.4f);
                if (!FreeOut(f, 1.5f)) continue; _occ.Add(f); Solid(StructureKind.Tree, "柳树", x, z, 0, 1, 1, 7.5f, 150);
            }
        }

        // ---------------- 师弟藏身点 / 凡人 ----------------
        /// <summary>废城: 开局过半房屋已倒塌(躲人的几处除外), 另有两段城墙塌成豁口(南墙一段在入城视线里, 东墙一段)。</summary>
        public const float RuinFrac = .55f;
        static readonly string[] RuinWalls = { "城墙·南4", "城墙·东9" };
        static void Ruin()
        {
            var cand = _list.FindAll(s => IsHouse(s) && !HideSpots.Contains(s.Id));
            cand.Sort((a, b) => Hash(a).CompareTo(Hash(b)));
            int n = (int)MathF.Ceiling(cand.Count * RuinFrac);
            for (int i = 0; i < n; i++) Fell(cand[i]);
            foreach (var w in RuinWalls) { var s = _list.Find(x => x.Name == w); if (s != null) Fell(s); }
        }
        static uint Hash(Structure s) { uint v = (uint)s.Seed * 2654435761u; v ^= v >> 15; v *= 2246822519u; v ^= v >> 13; return v; }
        static void Fell(Structure s) { s.State = StructState.Destroyed; s.Hp = 0; s.SetDestroyedBox(); }
        /// <summary>算"房屋"的建筑(不含院墙/围墙/照壁、树、摊、井、坟等)。</summary>
        static bool IsHouse(Structure s)
        {
            if (s.Indestructible || _noDamage.Contains(s) || (s.Name ?? "").Contains("墙") || (s.Name ?? "").Contains("照壁") || (s.Name ?? "").Contains("坟")) return false;
            switch (s.Kind)
            {
                case StructureKind.Dwelling: case StructureKind.CourtyardHouse: case StructureKind.Shop: case StructureKind.Restaurant: case StructureKind.Inn:
                case StructureKind.Yamen: case StructureKind.Temple: case StructureKind.Pagoda: case StructureKind.BellTower: case StructureKind.Granary:
                case StructureKind.Stable: case StructureKind.Smithy: case StructureKind.Workshop: case StructureKind.Shrine: case StructureKind.AncestralHall:
                case StructureKind.Warehouse: case StructureKind.Farmhouse: case StructureKind.Pavilion: return true;
            }
            return false;
        }

        static void PlaceHideSpots()
        {
            var gr = _list.Find(s => s.Name == "常平仓·甲廒"); if (gr != null) AddHide(gr, gr.W * .5f - 1.6f, -(gr.D * .5f - 1.4f));
            var hall = _list.Find(s => s.Name == "大觉寺·大雄宝殿"); if (hall != null) AddHide(hall, 0, -(hall.D * .5f - 1.25f));   // 佛像后
            var home = _list.Find(s => s.Name == "陈家民居") ?? _list.Find(s => s.Kind == StructureKind.Dwelling && s.Hollow && s.X < -68 && s.Z > 68) ?? _list.Find(s => s.Kind == StructureKind.Dwelling && s.Hollow);
            if (home != null) AddHide(home, home.W * .5f - 1.3f, -(home.D * .5f - 1.3f));
        }
        static void AddHide(Structure s, float lx, float lz) { L2W(s.X, s.Z, s.Yaw, lx, lz, out float x, out float z); HideSpots.Add(s.Id); HideSpotPos.Add(new Vec3(x, 0, z)); }

        /// <summary>屋内(底层右半边, 避开楼梯井)随机一点。</summary>
        static Vec3 Inside(Structure s)
        {
            float hw = s.W * .5f, hd = s.D * .5f;
            float lx = Rf(MathF.Min(.4f, hw - 1.4f), MathF.Max(.5f, hw - 1.3f)), lz = Rf(-(hd - 1.3f), hd - 2.0f);
            L2W(s.X, s.Z, s.Yaw, lx, lz, out float x, out float z); return new Vec3(x, 0, z);
        }
        static void PlaceMortals()
        {
            var homes = _list.FindAll(s => s.Hollow && s.State != StructState.Destroyed && s.Floors <= 3 && s.W >= 4 && s.D >= 4 && MathF.Abs(s.X) < 121 && MathF.Abs(s.Z) < 121 &&
                (s.Kind == StructureKind.Dwelling || s.Kind == StructureKind.CourtyardHouse || s.Kind == StructureKind.Shop || s.Kind == StructureKind.Restaurant || s.Kind == StructureKind.Inn || s.Kind == StructureKind.Workshop || s.Kind == StructureKind.Warehouse || s.Kind == StructureKind.AncestralHall));
            homes.RemoveAll(s => HideSpots.Contains(s.Id));
            int inHouse = 30;
            for (int i = 0; i < inHouse && homes.Count > 0; i++)
            {
                var s = homes[Ri(homes.Count)]; homes.Remove(s);
                MortalSpots.Add(new MortalSpot(Inside(s), i % 3 == 2 ? MortalState.Cower : MortalState.Hide, s.Id));
            }
            for (int i = 0; i < 10 && Alleys.Count > 0; i++)
            {
                var a = Alleys[(i * 5 + Ri(3)) % Alleys.Count];
                float x = a.W > a.D ? Rf(a.X - a.W * .45f, a.X + a.W * .45f) : a.X + Rf(-.6f, .6f), z = a.W > a.D ? a.Z + Rf(-.6f, .6f) : Rf(a.Z - a.D * .45f, a.Z + a.D * .45f);
                MortalSpots.Add(new MortalSpot(new Vec3(x, 0, z), MortalState.Cower, 0));
            }
        }
    }
}
