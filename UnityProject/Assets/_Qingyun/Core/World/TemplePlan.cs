using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 心灯庙(邪道线第二关): 山顶古刹, 坐北朝南(正门朝 +z)。由南向北: 石阶 → 山门 → 天王殿 → 中庭(放生池/香炉/钟鼓楼) → 大雄宝殿(心灯) → 藏经阁;
    /// 西侧塔林, 东侧僧寮, 四面围墙。台地平整(高 0), 台地外是陡坡与悬崖。所有建筑都是可进入、可破坏的 Structure。
    /// </summary>
    public static class TemplePlan
    {
        public const float PlateauHW = 60, PlateauN = -78, PlateauS = 70;     // 台地范围: x ±60, z -78..70
        public const float Radius = 150;
        /// <summary>南侧石阶: 半宽 StepHW, z PlateauS→StepBot 线性下降 StepDrop 米, StepBot→StepFoot 是山脚平台(高 -StepDrop)。Height 与 Walkable 共用这组常量。</summary>
        public const float StepHW = 6.5f, StepBot = 125, StepFoot = 128, StepDrop = 16;
        public static Vec3 LampPos => new Vec3(0, 1.6f, -16);                 // 大殿里的心灯
        public static Vec3 PlayerSpawn => new Vec3(0, -14, 118);              // 山脚石阶起点(往北上山)
        /// <summary>金刚护寺阵(邪道第二章, Sim.EvilTemple.cs): 以大雄宝殿为心的金色半球(半径 WardR, 高 WardH), 由三座护法灯塔供力。</summary>
        public static Vec3 WardC => new Vec3(0, 0, -14);
        public const float WardR = 24, WardH = 18, WardNodeHp = 800;
        /// <summary>护法灯塔(阵眼): 名字含"塔" → TownKit 画成石灯塔; 都在金光外约 4 米。</summary>
        public static readonly (string Name, float X, float Z)[] WardNodes = { ("护法灯塔·南", 0, 14), ("护法灯塔·西", -28, -14), ("护法灯塔·东", 28, -14) };

        /// <summary>台地内平整, 南侧石阶从 z=70 降到 z=125(高 0 → -16), 125~128 为山脚平台, 其余方向是悬崖/陡坡。</summary>
        public static float Height(float x, float z)
        {
            float ax = MathF.Abs(x);
            bool onPlateau = ax <= PlateauHW && z >= PlateauN && z <= PlateauS;
            if (onPlateau) return 0;
            // 石阶 + 山脚平台: 与 Walkable 同一范围(旧版石阶只到 |x|≤6、z≤125, 可走却到 |x|≤6.5、z≤128 → 边缘一步掉进悬崖高度)
            if (ax <= StepHW && z > PlateauS && z <= StepFoot) return -MathF.Min(z - PlateauS, StepBot - PlateauS) / (StepBot - PlateauS) * StepDrop;
            float dx = MathF.Max(0, ax - PlateauHW), dz = z < PlateauN ? PlateauN - z : MathF.Max(0, z - PlateauS);
            float d = MathF.Sqrt(dx * dx + dz * dz);
            float noise = 3f * MathF.Sin(x * .07f + 1.1f) * MathF.Cos(z * .06f) + 1.6f * MathF.Sin(x * .19f - z * .13f);
            if (z < PlateauN - 4) return MathF.Min(0, -d * 1.4f) + noise + 22f * MathF.Max(0, MathF.Min(1, (PlateauN - z - 20) / 30f));   // 北面靠山, 远处山体抬升
            return -MathF.Min(60f, d * 1.8f) + noise * MathF.Min(1, d / 10f);                                                         // 东西南: 悬崖
        }

        public static bool Walkable(float x, float z)
        {
            float ax = MathF.Abs(x);
            if (ax <= PlateauHW && z >= PlateauN && z <= PlateauS) return true;
            return ax <= StepHW && z > PlateauS && z <= StepFoot;
        }

        public static List<Structure> Build()
        {
            var list = new List<Structure>(); int id = 1;
            Structure Add(StructureKind k, string name, float x, float z, float yaw, float w, float d, float h, float hp, List<BoxCol> boxes, bool indestructible = false)
            {
                var s = new Structure { Id = id++, Kind = k, Name = name, X = x, Z = z, Yaw = yaw, W = w, D = d, H = h, MaxHp = hp * Structure.HpK, Hp = hp * Structure.HpK, Indestructible = indestructible, State = StructState.Intact, Boxes = boxes };
                list.Add(s); return s;
            }
            Structure Hollow(StructureKind k, string name, float x, float z, float yaw, float w, float d, float h, int floors, float doorW, bool back, float roofH, float hp)
            {
                var st = Add(k, name, x, z, yaw, w, d, h, hp, BuildingShell.Hollow(x, z, yaw, w, d, h, floors, doorW, back, roofH));
                st.Hollow = true; st.Floors = floors; st.DoorW = doorW; st.BackDoor = back; st.RoofH = roofH; return st;
            }
            // 正门朝南: Yaw=0 时局部 +lz 即世界 +z(南)
            const float S = 0f;
            // 围墙(四面, 南墙留山门, 北墙留后门)
            float wy = 4.2f;
            Add(StructureKind.Wall, "南墙西段", -33.5f, 62, S, 53, 1.4f, wy, 1800, BuildingShell.Solid(-33.5f, 62, S, 53, 1.4f, wy));
            Add(StructureKind.Wall, "南墙东段", 33.5f, 62, S, 53, 1.4f, wy, 1800, BuildingShell.Solid(33.5f, 62, S, 53, 1.4f, wy));
            Add(StructureKind.Wall, "北墙西段", -32, -72, S, 56, 1.4f, wy, 1800, BuildingShell.Solid(-32, -72, S, 56, 1.4f, wy));
            Add(StructureKind.Wall, "北墙东段", 32, -72, S, 56, 1.4f, wy, 1800, BuildingShell.Solid(32, -72, S, 56, 1.4f, wy));
            Add(StructureKind.Wall, "西墙", -59, -5, S, 1.4f, 134, wy, 2600, BuildingShell.Solid(-59, -5, S, 1.4f, 134, wy));
            Add(StructureKind.Wall, "东墙", 59, -5, S, 1.4f, 134, wy, 2600, BuildingShell.Solid(59, -5, S, 1.4f, 134, wy));
            // 中轴
            Hollow(StructureKind.Gate, "山门", 0, 62, S, 14, 7, 6.5f, 1, 4.2f, true, 2.2f, 2200);
            Hollow(StructureKind.Temple, "天王殿", 0, 38, S, 20, 11, 7f, 1, 3.6f, true, 2.6f, 2000);
            Hollow(StructureKind.Temple, "大雄宝殿", 0, -14, S, 32, 22, 10f, 1, 5.0f, true, 4.2f, 4200);
            Hollow(StructureKind.Temple, "藏经阁", 0, -52, S, 22, 13, 2 * BuildingShell.StoryH, 2, 3.0f, false, 2.6f, 2600);
            // 中庭: 钟楼(东) 鼓楼(西) 两层小楼, 香炉, 放生池(不可破坏的池沿不做碰撞)
            Hollow(StructureKind.BellTower, "钟楼", 22, 16, -MathF.PI / 2, 8, 8, 2 * BuildingShell.StoryH, 2, 2.0f, false, 2.2f, 1500);
            Hollow(StructureKind.BellTower, "鼓楼", -22, 16, MathF.PI / 2, 8, 8, 2 * BuildingShell.StoryH, 2, 2.0f, false, 2.2f, 1500);
            { var lu = Add(StructureKind.Shrine, "铜香炉", 0, 18, S, 2.6f, 2.6f, 2.4f, 20000, BuildingShell.Solid(0, 18, S, 2.6f, 2.6f, 2.4f)); lu.Massive = true; lu.RubbleH = .5f; }      // 2026-12-06 起可破坏(敌方寺里的东西): 耐久 6000(大殿的五倍上下), 一般打不翻; 翻了只剩矮矮一堆铜块, 无别的后果
            // 东侧僧寮(两排), 西侧塔林(五座小塔) + 一座五层佛塔
            for (int i = 0; i < 3; i++) Hollow(StructureKind.Dwelling, "僧寮", 40, 30 - i * 22, -MathF.PI / 2, 16, 9, 4.2f, 1, 2.0f, false, 1.6f, 700);
            Add(StructureKind.Pagoda, "心灯塔", -40, -40, S, 8, 8, 5 * 3.4f, 3200, BuildingShell.Pagoda(-40, -40, S, 8, 5));
            for (int i = 0; i < 5; i++) { float x = -50 + (i % 3) * 7, z = 8 + (i / 3) * 9 - 18; Add(StructureKind.Shrine, "灵塔", x, z, S, 2.2f, 2.2f, 4.5f, 260, BuildingShell.Solid(x, z, S, 2.2f, 2.2f, 4.5f)); }
            // 佛像(有耐久)与心灯: 天王殿 弥勒居中、四大天王分立两侧; 大雄宝殿 三世佛坐像 + 佛前心灯
            Add(StructureKind.Statue, "弥勒佛", 0, 35.5f, S, 2.6f, 2.2f, 3.4f, 600, BuildingShell.Solid(0, 35.5f, S, 2.6f, 2.2f, 3.4f));
            float[] kx = { -8, -5, 5, 8 }; string[] kn = { "持国天王", "增长天王", "广目天王", "多闻天王" };
            for (int i = 0; i < 4; i++) Add(StructureKind.Statue, kn[i], kx[i], 36, S, 1.6f, 1.6f, 4.6f, 500, BuildingShell.Solid(kx[i], 36, S, 1.6f, 1.6f, 4.6f));
            float[] bx = { -8, 0, 8 }; string[] bn = { "药师佛", "释迦牟尼佛", "阿弥陀佛" };
            for (int i = 0; i < 3; i++) Add(StructureKind.Statue, bn[i], bx[i], -20, S, 4.2f, 3.6f, i == 1 ? 7.2f : 6.4f, 1400, BuildingShell.Solid(bx[i], -20, S, 4.2f, 3.6f, i == 1 ? 7.2f : 6.4f));
            Add(StructureKind.Lamp, "心灯", LampPos.X, LampPos.Z, S, 1.2f, 1.2f, 1.9f, 900, BuildingShell.Solid(LampPos.X, LampPos.Z, S, 1.0f, 1.0f, 1.9f));
            foreach (var n in WardNodes) Add(StructureKind.Shrine, n.Name, n.X, n.Z, S, 2.0f, 2.0f, 5.2f, WardNodeHp, BuildingShell.Solid(n.X, n.Z, S, 1.8f, 1.8f, 5.2f));      // 护法灯塔(护寺阵阵眼)
            // 古树
            float[,] trees = { { -14, 52 }, { 14, 52 }, { -30, -2 }, { 30, -40 }, { -14, -34 }, { 16, -34 } };
            for (int i = 0; i < trees.GetLength(0); i++) Add(StructureKind.Tree, "古柏", trees[i, 0], trees[i, 1], S, 1.2f, 1.2f, 9, 220, BuildingShell.Solid(trees[i, 0], trees[i, 1], S, 1.0f, 1.0f, 9));
            return list;
        }
    }
}
