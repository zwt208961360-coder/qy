using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 古修洞府(邪道线第三关 evil_palace, 场景 gu_palace): 巨大地下溶洞里的一座金碧辉煌的上古宫阙, 坐北朝南(宫门朝 +z)。
    /// 由南向北: 宫门(z 82) → 金阙牌坊(z 68) → 长庭(金灯 / 镇殿金人) → 东西配殿 + 钟鼓楼 → 灵池与三座白玉桥(z -14) → 太虚正殿(z -44, 殿内供古修遗宝的祭台)。
    /// 东北/西北各一座七层宝塔, 灵池两侧观鱼亭, 四面宫墙; 宫墙外是溶洞地面, 洞壁(r ≈ 115)不可越过。
    /// 宫墙以内地面高 0(建筑盒子都以 y=0 为底), 只有灵池是浅凹; 宫墙外地面向洞壁缓缓抬升(最高约 6)。
    /// </summary>
    public static class PalacePlan
    {
        public const float Radius = 120f;                 // FlyRadius
        public const float CaveR = 115f;                  // 洞壁: 再往外不可走
        public const float WallHW = 56, WallN = -78, WallS = 82;    // 宫墙范围: x ±56, z -78..82
        public const float PoolZ = -14, PoolRX = 20, PoolRZ = 7, PoolDepth = .9f;   // 灵池(椭圆浅凹)
        public const float HallZ = -44, HallW = 36, HallD = 26, HallH = 12;          // 太虚正殿
        /// <summary>正殿禁制: 罩住整座太虚正殿的金色半椭球(中心殿心地面, 水平半轴 X/Z, 高), 耐久 3000。</summary>
        public const float SealRX = 30, SealRZ = 21, SealH = 24, SealMaxHp = 3000;
        public static readonly Vec3 SealC = new Vec3(0, 0, HallZ);
        /// <summary>顾长风夺宝后遁走的去处: 宫门外的洞口(墨寒来路)。</summary>
        public static readonly Vec3 BossExit = new Vec3(0, 0, 108);

        /// <summary>宫门外(往北 -Z 进宫)。</summary>
        public static readonly Vec3 PlayerSpawn = new Vec3(0, Height(0, 95), 95);
        /// <summary>顾长风: 长庭尽头、灵池前。</summary>
        public static readonly Vec3 BossSpawn = new Vec3(0, Height(0, 2), 2);
        /// <summary>正殿祭台上的古修遗宝(祭台中心; 祭台盒子高约 1.2)。</summary>
        public static readonly Vec3 TreasurePos = new Vec3(0, Height(0, -42), -42);

        public static float Height(float x, float z)
        {
            float ax = MathF.Abs(x);
            bool inWalls = ax <= WallHW + 2 && z >= WallN - 2 && z <= WallS + 6;
            if (inWalls)
            {
                float ex = x / PoolRX, ez = (z - PoolZ) / PoolRZ, e = ex * ex + ez * ez;
                if (e < 1) { float k = 1 - e; return -PoolDepth * k * (2 - k); }      // 池沿平滑过渡到池底
                return 0;
            }
            float r = MathF.Sqrt(x * x + z * z);
            float t = MathUtil.Clamp((r - 98) / (CaveR - 98), 0, 1); t = t * t * (3 - 2 * t);
            float dx = MathF.Max(0, ax - (WallHW + 2)), dz = z < WallN - 2 ? WallN - 2 - z : MathF.Max(0, z - (WallS + 6));
            float edge = MathUtil.Clamp(MathF.Sqrt(dx * dx + dz * dz) / 8f, 0, 1);
            float noise = .35f * MathF.Sin(x * .21f + 1.3f) * MathF.Cos(z * .17f) + .2f * MathF.Sin(x * .07f - z * .11f);
            return MathF.Max(0, 6f * t + noise * edge);
        }

        public static bool Walkable(float x, float z) => x * x + z * z <= CaveR * CaveR;

        public static List<Structure> Build()
        {
            var list = new List<Structure>(); int id = 1;
            Structure Add(StructureKind k, string name, float x, float z, float yaw, float w, float d, float h, float hp, List<BoxCol> boxes, bool indestructible = false)
            {
                var s = new Structure { Id = id++, Kind = k, Name = name, X = x, Z = z, Yaw = yaw, W = w, D = d, H = h, MaxHp = hp * Structure.HpK, Hp = hp * Structure.HpK, Indestructible = indestructible, State = StructState.Intact, Boxes = boxes, Seed = id * 7919, Variant = id % 4 };
                list.Add(s); return s;
            }
            Structure Hollow(StructureKind k, string name, float x, float z, float yaw, float w, float d, float h, int floors, float doorW, bool back, float roofH, float hp)
            {
                var st = Add(k, name, x, z, yaw, w, d, h, hp, BuildingShell.Hollow(x, z, yaw, w, d, h, floors, doorW, back, roofH));
                st.Hollow = true; st.Floors = floors; st.DoorW = doorW; st.BackDoor = back; st.RoofH = roofH; return st;
            }
            Structure Solid(StructureKind k, string name, float x, float z, float yaw, float w, float d, float h, float hp, bool indestructible = false)
                => Add(k, name, x, z, yaw, w, d, h, hp, BuildingShell.Solid(x, z, yaw, w, d, h), indestructible);
            const float S = 0f, E = MathF.PI / 2, W = -MathF.PI / 2;      // 门朝 +z / +x / -x

            // —— 宫墙(南墙留宫门) ——
            float wy = 5.2f, wt = 1.6f, half = (WallHW - 8) * .5f;
            Solid(StructureKind.Wall, "宫墙·南西", -(8 + half), WallS, S, WallHW - 8, wt, wy, 2000);
            Solid(StructureKind.Wall, "宫墙·南东", 8 + half, WallS, S, WallHW - 8, wt, wy, 2000);
            Solid(StructureKind.Wall, "宫墙·北", 0, WallN, S, WallHW * 2, wt, wy, 3200);
            Solid(StructureKind.Wall, "宫墙·西", -WallHW, (WallN + WallS) * .5f, S, wt, WallS - WallN, wy, 3600);
            Solid(StructureKind.Wall, "宫墙·东", WallHW, (WallN + WallS) * .5f, S, wt, WallS - WallN, wy, 3600);

            // —— 中轴: 宫门 → 金阙牌坊 → 正殿 ——
            Hollow(StructureKind.Gate, "洞府宫门", 0, WallS, S, 16, 8, 8f, 1, 5f, true, 2.8f, 2600);
            var arch = Add(StructureKind.Archway, "金阙牌坊", 0, 68, S, 13, 1.2f, 9, 900, new List<BoxCol>
            {
                BuildingShell.Box(0, 68, S, -5.5f, 0, .6f, .6f, 0, 9), BuildingShell.Box(0, 68, S, 5.5f, 0, .6f, .6f, 0, 9), BuildingShell.Box(0, 68, S, 0, 0, 6.4f, .5f, 6.8f, 9),
            });
            arch.DoorW = 10;
            Hollow(StructureKind.Temple, "太虚正殿", 0, HallZ, S, HallW, HallD, HallH, 1, 6f, false, 4.6f, 5200);
            Solid(StructureKind.Shrine, "古修祭台", TreasurePos.X, TreasurePos.Z, S, 3f, 2f, 1.2f, 0, true);      // 不可破坏: 遗宝不会被打落
            Solid(StructureKind.Statue, "太虚真人坐像", 0, HallZ - 8, S, 5f, 4f, 8.5f, 1600);
            Solid(StructureKind.Statue, "金甲力士", -9, HallZ + 6, S, 2f, 2f, 5.2f, 700);
            Solid(StructureKind.Statue, "金甲力士", 9, HallZ + 6, S, 2f, 2f, 5.2f, 700);
            for (int i = 0; i < 2; i++) { float sx = i == 0 ? -1 : 1; Solid(StructureKind.Lamp, "长明金灯", sx * 4.5f, TreasurePos.Z + 1, S, .9f, .9f, 2.2f, 220); }

            // —— 长庭: 两列金灯 + 镇殿金人 ——
            for (int i = 0; i < 4; i++)
            {
                float z = 58 - i * 12;
                Solid(StructureKind.Lamp, "金灯", -9, z, S, 1f, 1f, 2.6f, 240);
                Solid(StructureKind.Lamp, "金灯", 9, z, S, 1f, 1f, 2.6f, 240);
            }
            Solid(StructureKind.Statue, "镇殿金人", -15, 52, E, 2.2f, 2.2f, 5.6f, 600);
            Solid(StructureKind.Statue, "镇殿金人", 15, 52, W, 2.2f, 2.2f, 5.6f, 600);
            Solid(StructureKind.Statue, "玉麒麟", -15, 28, E, 3f, 1.8f, 3.2f, 500);
            Solid(StructureKind.Statue, "玉麒麟", 15, 28, W, 3f, 1.8f, 3.2f, 500);

            // —— 东西配殿(门朝长庭) + 钟鼓楼 ——
            Hollow(StructureKind.Temple, "西配殿·丹房", -36, 40, E, 22, 12, 7.5f, 1, 3.6f, false, 2.6f, 2000);
            Hollow(StructureKind.Temple, "东配殿·器阁", 36, 40, W, 22, 12, 7.5f, 1, 3.6f, false, 2.6f, 2000);
            Hollow(StructureKind.BellTower, "鼓楼", -26, 6, E, 8, 8, 2 * BuildingShell.StoryH, 2, 2.2f, false, 2.2f, 1500);
            Hollow(StructureKind.BellTower, "钟楼", 26, 6, W, 8, 8, 2 * BuildingShell.StoryH, 2, 2.2f, false, 2.2f, 1500);

            // —— 灵池: 三座白玉桥(不可破坏, 拱形 5 级) + 两侧观鱼亭 ——
            foreach (var (bx, bw, nm) in new[] { (0f, 6f, "白玉桥"), (-12f, 3.6f, "西玉桥"), (12f, 3.6f, "东玉桥") })
            {
                var b = new List<BoxCol>(); float[] tops = { .3f, .6f, .9f, .6f, .3f }; float len = 2 * PoolRZ + 3, run = len / 5;
                for (int k = 0; k < 5; k++) b.Add(new BoxCol(bx, PoolZ - len * .5f + (k + .5f) * run, bw * .5f, run * .5f, 0, -PoolDepth, tops[k]));
                Add(StructureKind.Bridge, nm, bx, PoolZ, S, bw, len, .9f, 1, b, true);
            }
            Hollow(StructureKind.Pavilion, "西观鱼亭", -31, PoolZ, E, 7, 7, 4.2f, 1, 4.6f, true, 2f, 700);
            Hollow(StructureKind.Pavilion, "东观鱼亭", 31, PoolZ, W, 7, 7, 4.2f, 1, 4.6f, true, 2f, 700);

            // —— 后苑: 双塔 + 后殿两侧偏殿 ——
            Add(StructureKind.Pagoda, "镇岳塔", -42, -58, S, 8, 8, 7 * 3.4f, 3400, BuildingShell.Pagoda(-42, -58, S, 8, 7));
            Add(StructureKind.Pagoda, "藏星塔", 42, -58, S, 8, 8, 7 * 3.4f, 3400, BuildingShell.Pagoda(42, -58, S, 8, 7));
            Hollow(StructureKind.Pavilion, "西偏殿·书阁", -38, -26, E, 12, 10, 6f, 1, 3f, false, 2.2f, 1200);
            Hollow(StructureKind.Pavilion, "东偏殿·琴台", 38, -26, W, 12, 10, 6f, 1, 3f, false, 2.2f, 1200);
            return list;
        }
    }
}
