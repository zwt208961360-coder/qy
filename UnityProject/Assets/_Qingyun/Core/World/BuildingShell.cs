using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 可进入的建筑外壳: 四面墙(正面留门洞, 两侧可开窗洞) + 屋顶 + 可选楼层楼板与楼梯。全部是有朝向的盒子(BoxCol)。
    /// 局部坐标: 建筑中心为原点, +lz 为正面(门所在面, 朝向 Yaw 方向), lx 为右侧。
    /// 盒子顶面同时充当"地面": 角色可以站在楼板、楼梯、瓦砾上(见 Sim 的 GroundAt)。
    /// </summary>
    public static class BuildingShell
    {
        public const float Wall = .5f;        // 墙厚
        public const float StoryH = 3.6f;     // 层高

        /// <summary>把局部坐标(lx, lz)按建筑朝向转到世界坐标, 产生一个盒子。yaw 与 BoxCol 约定一致。</summary>
        public static BoxCol Box(float cx, float cz, float yaw, float lx, float lz, float hw, float hd, float y0, float y1)
        {
            float c = MathF.Cos(yaw), s = MathF.Sin(yaw);
            // BoxCol.PointInside: local = (dx*c - dz*s, dx*s + dz*c) → 反变换 dx = lx*c + lz*s, dz = -lx*s + lz*c
            return new BoxCol(cx + lx * c + lz * s, cz - lx * s + lz * c, hw, hd, yaw, y0, y1);
        }

        /// <summary>
        /// 生成空心建筑。w 宽(左右) d 深(前后) h 檐高; floors 层数(≥1); doorW 门洞宽; backDoor 后墙也开门。
        /// 返回的盒子: 墙段若干 + 屋顶 1 块 + (floors-1) 块楼板(留楼梯井) + 楼梯台阶。
        /// </summary>
        public static List<BoxCol> Hollow(float cx, float cz, float yaw, float w, float d, float h, int floors = 1, float doorW = 2.2f, bool backDoor = false, float roofH = 1.6f)
        {
            var list = new List<BoxCol>(); float hw = w * .5f, hd = d * .5f, t = Wall * .5f;
            float doorH = MathF.Min(2.8f, h - .4f);
            // 正面: 门洞两侧墙 + 门楣
            FrontWall(list, cx, cz, yaw, hw, hd - t, t, h, doorW, doorH);
            // 背面
            if (backDoor) FrontWall(list, cx, cz, yaw, hw, -(hd - t), t, h, doorW, doorH);
            else list.Add(Box(cx, cz, yaw, 0, -(hd - t), hw, t, 0, h));
            // 左右山墙
            list.Add(Box(cx, cz, yaw, -(hw - t), 0, t, hd, 0, h));
            list.Add(Box(cx, cz, yaw, hw - t, 0, t, hd, 0, h));
            // 楼层: 楼板留出左后角 2.4×(d*.5) 的楼梯井, 楼梯沿左墙从前往后爬升
            for (int f = 1; f < floors; f++)
            {
                float fy = f * StoryH, wellW = 2.4f, wellD = MathF.Min(d * .55f, StoryH / .3f * .28f);
                // 楼板 = 两块: 楼梯井右侧整条 + 楼梯井前方一块
                float rx0 = -hw + Wall + wellW; float rw = (hw - Wall) - rx0;
                list.Add(Box(cx, cz, yaw, rx0 + rw * .5f, 0, rw * .5f, hd - Wall, fy - .3f, fy));
                float fz1 = hd - Wall, fz0 = -hd + Wall + wellD; if (fz1 > fz0) list.Add(Box(cx, cz, yaw, -hw + Wall + wellW * .5f, (fz0 + fz1) * .5f, wellW * .5f, (fz1 - fz0) * .5f, fy - .3f, fy));
                // 楼梯: 在楼梯井里, 从后往前? —— 从前(fz0)往后(-hd)逐级升高, 每级 .3 米
                int steps = (int)MathF.Ceiling(StoryH / .3f); float run = (wellD) / steps;
                for (int k = 0; k < steps; k++)
                {
                    float top = (f - 1) * StoryH + (k + 1) * .3f; float lz = fz0 - (k + .5f) * run;
                    list.Add(Box(cx, cz, yaw, -hw + Wall + wellW * .5f, lz, wellW * .5f, run * .5f + .02f, f == 1 ? 0 : MathF.Max((f - 1) * StoryH, top - .35f), top));   // 二楼以上做薄踏步(不是实心柱), 否则挡住下层楼梯的头顶空间
                }
            }
            // 屋顶: 一整块(飞行时挡住, 从门窗或打出的破洞进出)
            list.Add(Box(cx, cz, yaw, 0, 0, hw + .4f, hd + .4f, h, h + roofH));
            return list;
        }

        static void FrontWall(List<BoxCol> list, float cx, float cz, float yaw, float hw, float lz, float t, float h, float doorW, float doorH)
        {
            float side = (hw * 2 - doorW) * .5f;
            if (side > .05f)
            {
                list.Add(Box(cx, cz, yaw, -hw + side * .5f, lz, side * .5f, t, 0, h));
                list.Add(Box(cx, cz, yaw, hw - side * .5f, lz, side * .5f, t, 0, h));
            }
            list.Add(Box(cx, cz, yaw, 0, lz, doorW * .5f, t, doorH, h));       // 门楣以上
        }

        /// <summary>实心小物(井、香炉、碑、摊位): 一个盒子。</summary>
        public static List<BoxCol> Solid(float cx, float cz, float yaw, float w, float d, float h)
            => new List<BoxCol> { new BoxCol(cx, cz, w * .5f, d * .5f, yaw, 0, h) };

        /// <summary>多层塔: 每层一个空心盒(门朝前) + 中心螺旋台阶, 能一路走到顶层。</summary>
        public static List<BoxCol> Pagoda(float cx, float cz, float yaw, float baseW, int tiers, float tierH = 3.4f)
        {
            var list = new List<BoxCol>();
            for (int i = 0; i < tiers; i++)
            {
                float w = baseW * (1 - i * .08f), y0 = i * tierH, hw = w * .5f, t = Wall * .5f;
                // 墙(正面开门)
                float side = (w - 1.8f) * .5f;
                list.Add(Box(cx, cz, yaw, -hw + side * .5f, hw - t, side * .5f, t, y0, y0 + tierH));
                list.Add(Box(cx, cz, yaw, hw - side * .5f, hw - t, side * .5f, t, y0, y0 + tierH));
                list.Add(Box(cx, cz, yaw, 0, -(hw - t), hw, t, y0, y0 + tierH));
                list.Add(Box(cx, cz, yaw, -(hw - t), 0, t, hw, y0, y0 + tierH));
                list.Add(Box(cx, cz, yaw, hw - t, 0, t, hw, y0, y0 + tierH));
                // 楼板(留中心楼梯井)
                if (i > 0) { float ring = (hw - Wall - 1.2f) * .5f; list.Add(Box(cx, cz, yaw, 0, hw - Wall - ring, hw - Wall, ring, y0 - .3f, y0)); list.Add(Box(cx, cz, yaw, 0, -(hw - Wall - ring), hw - Wall, ring, y0 - .3f, y0)); }
                // 中心台阶: 绕中心螺旋 12 级, 每级 .28 米
                for (int k = 0; k < 12; k++)
                {
                    float a = k * MathF.PI * 2 / 12f, r = .8f, top = y0 + (k + 1) * tierH / 12f;
                    list.Add(Box(cx, cz, yaw + a, r, 0, .55f, .35f, i == 0 ? y0 : MathF.Max(y0, top - .35f), top));   // 上层薄踏步, 不挡下层螺旋梯的头顶
                }
            }
            list.Add(Box(cx, cz, yaw, 0, 0, baseW * .3f, baseW * .3f, tiers * tierH, tiers * tierH + 4));      // 塔刹
            return list;
        }
    }
}
