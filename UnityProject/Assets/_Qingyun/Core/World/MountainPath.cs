using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 邪道线第一关「山道截杀」的山间小路: 南来的山道在岔口(0,0)分成两支——北支上坡通往青云山口, 东支下坡通往江边渡口。
    /// 纯函数地形(Core 与外观共用): 路面按路线纵断面取高, 离路越远山坡越陡越高, 形成两侧夹山的谷道。坐标为 Core 坐标(z 向南为正)。
    /// </summary>
    public static class MountainPath
    {
        public struct Node { public float X, Z, H; public Node(float x, float z, float h) { X = x; Z = z; H = h; } }

        /// <summary>南段: 从南边入口到岔口。</summary>
        public static readonly Node[] South = { new Node(4, 150, -2), new Node(-8, 105, 0), new Node(10, 58, 3), new Node(0, 0, 6) };
        /// <summary>北支: 岔口 → 青云山口(上坡)。</summary>
        public static readonly Node[] North = { new Node(0, 0, 6), new Node(-22, -58, 12), new Node(-48, -118, 21), new Node(-38, -178, 31), new Node(-56, -232, 40), new Node(-44, -272, 46) };
        /// <summary>东支: 岔口 → 江边渡口(下坡)。</summary>
        public static readonly Node[] East = { new Node(0, 0, 6), new Node(58, -14, 3), new Node(118, 16, 0), new Node(178, 2, -3), new Node(232, -22, -6), new Node(272, -28, -7) };
        public static readonly Node[][] Routes = { South, North, East };

        public const float PathHalf = 3.2f;          // 路面半宽
        public const float Radius = 330;             // 地图半径(飞行边界)
        public const float WaterY = -8.6f;           // 江面
        public static Vec3 Pass => new Vec3(North[North.Length - 1].X, 0, North[North.Length - 1].Z);
        public static Vec3 Ferry => new Vec3(East[East.Length - 1].X, 0, East[East.Length - 1].Z);
        public static Vec3 Junction => new Vec3(0, 0, 0);

        /// <summary>点到全部路线的最近距离、该处路面高度、以及所在路线(0 南 1 北 2 东)与沿线进度 t(0~1)。</summary>
        public static float Nearest(float x, float z, out float pathH, out int route, out float along)
        {
            float best = float.MaxValue; pathH = 0; route = 0; along = 0;
            for (int r = 0; r < Routes.Length; r++)
            {
                var nodes = Routes[r]; float total = 0, acc = 0; for (int i = 0; i + 1 < nodes.Length; i++) total += Seg(nodes[i], nodes[i + 1]);
                for (int i = 0; i + 1 < nodes.Length; i++)
                {
                    var a = nodes[i]; var b = nodes[i + 1]; float dx = b.X - a.X, dz = b.Z - a.Z, l2 = dx * dx + dz * dz, len = MathF.Sqrt(l2);
                    float t = l2 > 1e-4f ? MathUtil.Clamp(((x - a.X) * dx + (z - a.Z) * dz) / l2, 0, 1) : 0;
                    float px = a.X + dx * t, pz = a.Z + dz * t, d = MathF.Sqrt((x - px) * (x - px) + (z - pz) * (z - pz));
                    if (d < best) { best = d; float s = Smooth(t); pathH = a.H + (b.H - a.H) * s; route = r; along = total > 0 ? (acc + len * t) / total : 0; }
                    acc += len;
                }
            }
            return best;
        }
        static float Seg(Node a, Node b) => MathF.Sqrt((b.X - a.X) * (b.X - a.X) + (b.Z - a.Z) * (b.Z - a.Z));
        static float Smooth(float t) => t * t * (3 - 2 * t);

        /// <summary>地形高度: 路面平整; 离路 5~18 米过渡到山坡; 山坡 = 路面高 + 随距离抬升的山体 + 起伏。东支末端是江。</summary>
        public static float Height(float x, float z)
        {
            float d = Nearest(x, z, out float ph, out int route, out float along);
            float hills = 6f * MathF.Sin(x * .021f + 1.3f) * MathF.Cos(z * .017f - .4f) + 3.2f * MathF.Sin(x * .055f + z * .047f) + 1.4f * MathF.Sin(x * .13f - z * .11f);
            float rise = MathUtil.Clamp((d - 8f) / 70f, 0, 1); float mountain = rise * rise * 62f + rise * 8f;
            // 西北-东南两侧主峰, 让岔口三面环山
            float ridge = 30f * Gauss(x + 110, z + 40, 70) + 36f * Gauss(x - 90, z + 140, 80) + 26f * Gauss(x - 120, z - 110, 70) + 22f * Gauss(x + 120, z - 120, 60);
            float natural = ph + MathF.Max(0, mountain + hills * rise * 1.6f + ridge * rise);
            float blend = Smooth(MathUtil.Clamp((d - PathHalf) / 14f, 0, 1));
            float h = ph + (natural - ph) * blend + (d < PathHalf + 1 ? .0f : hills * .12f * blend);
            // 江: 东支末端往东、渡口一带是宽阔水面(地形低于江面)
            float river = Gauss(x - 300, z + 10, 46) + .6f * Gauss(x - 270, z + 90, 40) + .6f * Gauss(x - 280, z - 70, 40);
            if (river > .05f) h = h + (WaterY - 2.5f - h) * MathUtil.Clamp(river * 1.6f, 0, 1);
            return h;
        }
        static float Gauss(float dx, float dz, float s) => MathF.Exp(-(dx * dx + dz * dz) / (2 * s * s));

        /// <summary>地面单位可走范围: 离路 40 米内的谷地(再远是陡坡, 只能飞)。</summary>
        public static bool Walkable(float x, float z)
        {
            if (x * x + z * z > Radius * Radius) return false;
            return Nearest(x, z, out _, out _, out _) < 40f && Height(x, z) > WaterY - .2f;
        }

        /// <summary>沿某条路线的折线, 从 fromT 走到终点的航点(给逃跑 AI 用)。</summary>
        public static List<Vec3> RouteWaypoints(int route, float fromAlong)
        {
            var nodes = Routes[route]; var list = new List<Vec3>(); float total = 0; for (int i = 0; i + 1 < nodes.Length; i++) total += Seg(nodes[i], nodes[i + 1]);
            float acc = 0;
            for (int i = 0; i < nodes.Length; i++)
            {
                if (i > 0) acc += Seg(nodes[i - 1], nodes[i]);
                if (total > 0 && acc / total < fromAlong - .01f) continue;
                list.Add(new Vec3(nodes[i].X, nodes[i].H, nodes[i].Z));
            }
            return list;
        }

        /// <summary>两旁的大石/山岩碰撞(竖直圆柱), 与外观同源。</summary>
        public static List<Collider> Rocks(int seed)
        {
            var list = new List<Collider>(); var rnd = new System.Random(seed);
            for (int i = 0; i < 70; i++)
            {
                float x = (float)(rnd.NextDouble() * 2 - 1) * 260, z = (float)(rnd.NextDouble() * 2 - 1) * 290;
                float d = Nearest(x, z, out _, out _, out _); if (d < 9 || d > 38) continue;
                float r = 1.4f + (float)rnd.NextDouble() * 2.6f, h = Height(x, z);
                list.Add(new Collider(x, z, r, h - 2, h + r * 1.5f));
            }
            return list;
        }
    }
}
