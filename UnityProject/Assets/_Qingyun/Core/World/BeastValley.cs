using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 正道第四章「围猎撼山兕」的断云谷(beast_valley): 南北走向的山谷, 谷底开阔平缓(诱饵与困兽阵在谷心),
    /// 两侧山壁, 南口是众人来路, 北端收成一道峡口, 峡口尽头是撼山兕的兽穴。纯函数地形(Core 与外观共用)。
    /// 坐标为 Core 坐标(z 向南为正; Unity z 取反): 北 = -z。
    /// </summary>
    public static class BeastValley
    {
        /// <summary>地图(飞行)半径。</summary>
        public const float Radius = 215f;
        /// <summary>谷心(诱饵/困兽阵阵心)。</summary>
        public static readonly Vec3 Center = new Vec3(0, 0, 0);
        /// <summary>兽穴洞口(北端峡口尽头): 撼山兕跑到这里 = 逃回兽穴。</summary>
        public static readonly Vec3 Lair = new Vec3(0, 0, -172);
        /// <summary>围猎队伍集结处(南)。</summary>
        public static readonly Vec3 PartySpawn = new Vec3(0, 0, 96);
        /// <summary>撼山兕出场处(北, 已被诱饵引出兽穴, 正走向谷心)。</summary>
        public static readonly Vec3 BeastSpawn = new Vec3(0, 0, -52);

        /// <summary>谷底半宽(随 z 变化): 谷心最宽, 往北收成峡口, 往南收成来路。</summary>
        public static float HalfWidth(float z)
        {
            if (z < -110) return MathUtil.Lerp(70, 34, MathUtil.Clamp((-110 - z) / 50f, 0, 1));
            if (z > 90) return MathUtil.Lerp(84, 46, MathUtil.Clamp((z - 90) / 60f, 0, 1));
            return 84 - 10 * MathF.Abs(z) / 110f * (z < 0 ? 1.4f : 1f);
        }

        static float Smooth(float t) => t * t * (3 - 2 * t);
        static float Gauss(float dx, float dz, float r) => MathF.Exp(-(dx * dx + dz * dz) / (r * r));

        /// <summary>地形高度: 谷底起伏 ±0.6 米(谷心平缓), 出谷底后山壁陡升; 南口缓坡; 北端峡口尽头是崖壁(兽穴开在崖脚)。</summary>
        public static float Height(float x, float z)
        {
            float hw = HalfWidth(z), ax = MathF.Abs(x);
            float floor = .45f * MathF.Sin(x * .05f + 1.1f) * MathF.Cos(z * .043f - .3f) + .25f * MathF.Sin(x * .13f - z * .09f);
            floor *= MathUtil.Clamp((x * x + z * z) / (40f * 40f), .15f, 1f);      // 谷心更平
            float side = MathF.Max(0, ax - hw), wall = side <= 0 ? 0 : side * side * .016f + side * .55f;
            wall += side > 0 ? 6f * MathF.Sin(z * .045f + x * .02f) * MathUtil.Clamp(side / 25f, 0, 1) : 0;
            float south = z > 118 ? (z - 118) * (z - 118) * .012f + (z - 118) * .2f : 0;
            float north = z < -178 ? (-178 - z) * (-178 - z) * .05f + (-178 - z) * 1.2f : 0;
            float peaks = 34f * Gauss(x + 150, z + 40, 60) + 40f * Gauss(x - 150, z + 70, 70) + 26f * Gauss(x + 140, z - 90, 55) + 30f * Gauss(x - 130, z - 110, 55);
            float rise = Smooth(MathUtil.Clamp(side / 30f, 0, 1));
            return floor + MathF.Min(85f, wall + south + north) + peaks * rise;
        }

        /// <summary>地面单位可走: 谷底 + 两侧山脚(山壁过陡处不可走), 南北边界。</summary>
        public static bool Walkable(float x, float z)
        {
            if (z < -190 || z > 150) return false;
            return MathF.Abs(x) < HalfWidth(z) + 22f;
        }

        /// <summary>谷底散落的巨岩(碰撞柱; 外观同一份数据)。避开谷心 62 米(困兽阵与诱饵所在)与北去兽穴的通道。</summary>
        public static List<Collider> Rocks()
        {
            var list = new List<Collider>(); var rnd = new Random(404);
            int guard = 0;
            while (list.Count < 14 && guard++ < 400)
            {
                float z = -150 + (float)rnd.NextDouble() * 260, hw = HalfWidth(z);
                float x = ((float)rnd.NextDouble() * 2 - 1) * (hw - 4);
                if (x * x + z * z < 62 * 62) continue;
                if (MathF.Abs(x) < 16 && z < 0) continue;                // 兽道(谷心 → 兽穴)
                if (MathF.Abs(x - PartySpawn.X) < 14 && MathF.Abs(z - PartySpawn.Z) < 14) continue;
                bool near = false; foreach (var c in list) if ((c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z) < 18 * 18) { near = true; break; }
                if (near) continue;
                float r = 1.8f + (float)rnd.NextDouble() * 2.6f, h = Height(x, z);
                list.Add(new Collider(x, z, r, h - 1, h + r * 1.7f));
            }
            return list;
        }

        /// <summary>谷中树木(纯外观, 不挡人): 沿谷底边缘与山脚成片, 谷心留空。返回 (x, z, 尺度, 种子)。</summary>
        public static List<(float X, float Z, float S, int Seed)> Trees()
        {
            var list = new List<(float, float, float, int)>(); var rnd = new Random(77);
            for (int i = 0; i < 900 && list.Count < 230; i++)
            {
                float z = -175 + (float)rnd.NextDouble() * 320, hw = HalfWidth(z);
                float side = (float)rnd.NextDouble() < .5f ? -1 : 1, off = -18 + (float)rnd.NextDouble() * 52;      // 谷底边缘内 18 米到山坡上 34 米
                float x = side * (hw + off);
                if (x * x + z * z < 70 * 70) continue;
                if (MathF.Abs(x) < 20 && z < -60) continue;
                if (MathF.Abs(x - PartySpawn.X) < 18 && MathF.Abs(z - PartySpawn.Z) < 18) continue;
                list.Add((x, z, .8f + (float)rnd.NextDouble() * .7f, rnd.Next(1, 9999)));
            }
            return list;
        }
    }

    /// <summary>断云谷的世界环境(Core 与外观共用; Game 层 MakeEnv 返回它)。</summary>
    public class ValleyEnv : WorldEnv
    {
        public ValleyEnv()
        {
            Kind = "beast_valley"; AirOnly = false; FlyRadius = BeastValley.Radius;
            SpawnX = BeastValley.PartySpawn.X; SpawnZ = BeastValley.PartySpawn.Z;
            MinFlyY = -6; FallY = -12;
            Colliders.AddRange(BeastValley.Rocks());
        }
        public override float TerrainH(float x, float z) => BeastValley.Height(x, z);
        public override bool Walkable(float x, float z) => BeastValley.Walkable(x, z);
    }
}
