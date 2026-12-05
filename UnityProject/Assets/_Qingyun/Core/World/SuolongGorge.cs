using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 正道第五章「驰援」的锁龙涧(suolong_gorge): 南北走向的深涧, 北通皇城。涧底碎石滩 + 一道浅溪, 两侧绝壁。
    /// 锁龙阵罩以涧心为心、半径 RT.DOME_R; 五个阵眼(金木水火土)散在涧底; 飞舟迫降在涧心偏南。
    /// 纯函数地形(Core 与外观共用)。坐标为 Core 坐标(z 向南为正; Unity z 取反): 北 = -z。设计见 Docs/SETTINGS_正道第五章·驰援.md。
    /// </summary>
    public static class SuolongGorge
    {
        /// <summary>阵罩心(涧心)。</summary>
        public static readonly Vec3 Center = new Vec3(0, 0, 0);
        /// <summary>飞舟迫降处(船底中心, 高度另取地面)。</summary>
        public static readonly Vec3 BoatRest = new Vec3(2, 0, 14);
        /// <summary>落定姿态: 船首朝北偏 .22 弧度; 不倾不仰(甲板是能走的平面, 部件碰撞盒按这个姿态放, 见 RescueShipPlan.World)。</summary>
        public const float BoatRestYaw = MathF.PI + .22f, BoatRestRoll = 0f;
        /// <summary>五个阵眼(金/木/水火/土)。</summary>
        public static readonly string[] EyeNames = { "金眼", "木眼", "水眼", "火眼", "土眼" };
        public static readonly string[] EyeElems = { "金", "木", "水", "火", "土" };
        /// <summary>五行色(0xRRGGBB): 金白 / 青 / 玄蓝 / 赤 / 黄。</summary>
        public static readonly int[] EyeColors = { 0xf2e6b0, 0x58d08a, 0x4a8cff, 0xff5a3a, 0xe0b040 };
        public static readonly Vec3[] EyePos = { new Vec3(0, 0, -100), new Vec3(-46, 0, -42), new Vec3(48, 0, -30), new Vec3(-42, 0, 56), new Vec3(38, 0, 92) };

        /// <summary>溪流中线 x(随 z 蜿蜒)。</summary>
        public static float StreamX(float z) => 9f * MathF.Sin(z * .022f + .6f) + 3f * MathF.Sin(z * .061f);
        /// <summary>涧底半宽(随 z 起伏)。</summary>
        public static float HalfWidth(float z) => 60f + 7f * MathF.Sin(z * .017f + 1.3f) + 4f * MathF.Sin(z * .043f);

        static float Smooth(float t) => t * t * (3 - 2 * t);
        static float Gauss(float dx, float dz, float r) => MathF.Exp(-(dx * dx + dz * dz) / (r * r));

        /// <summary>地形高度: 涧底碎石滩起伏 ±0.6 米, 溪床低 0.9 米; 出涧底后绝壁陡升到 70~95 米; 阵眼石台与飞舟处更平。</summary>
        public static float Height(float x, float z)
        {
            float sx = StreamX(z), hw = HalfWidth(z), off = x - sx * .35f, ax = MathF.Abs(off);
            float floor = .45f * MathF.Sin(x * .07f + 1.1f) * MathF.Cos(z * .05f - .3f) + .25f * MathF.Sin(x * .17f - z * .11f);
            float bed = -.9f * MathF.Exp(-((x - sx) * (x - sx)) / 30f);
            float flat = 1f;
            for (int i = 0; i < EyePos.Length; i++) flat *= 1f - .85f * Gauss(x - EyePos[i].X, z - EyePos[i].Z, 11f);
            flat *= 1f - .8f * Gauss(x - BoatRest.X, z - BoatRest.Z, 22f);
            floor = floor * flat + bed * (1f - .7f * (1f - flat));
            float side = MathF.Max(0, ax - hw);
            float wall = side <= 0 ? 0 : side * side * .03f + side * 1.15f;
            wall += side > 0 ? 7f * MathF.Sin(z * .05f + x * .03f) * MathUtil.Clamp(side / 18f, 0, 1) + 4f * MathF.Sin(z * .13f) * MathUtil.Clamp(side / 10f, 0, 1) : 0;
            float rim = 14f * Gauss(x + 120, z + 30, 50) + 18f * Gauss(x - 125, z - 60, 55) + 12f * Gauss(x + 115, z - 110, 45);
            return floor + MathF.Min(92f, wall) + rim * Smooth(MathUtil.Clamp(side / 40f, 0, 1));
        }

        /// <summary>地面单位可走: 涧底 + 崖脚(阵罩内)。</summary>
        public static bool Walkable(float x, float z)
        {
            if (x * x + z * z > (RT.DOME_R - 2) * (RT.DOME_R - 2)) return false;
            float off = MathF.Abs(x - StreamX(z) * .35f);
            return off < HalfWidth(z) + 9f;
        }

        /// <summary>阵罩半球在水平距离 r 处的高度(罩顶)。</summary>
        public static float DomeTop(float r) { float R = RT.DOME_R; return r >= R ? 0 : MathF.Sqrt(R * R - r * r); }

        /// <summary>涧底散落的巨石(碰撞柱; 外观同一份数据)。避开阵眼、飞舟与溪床。</summary>
        public static List<Collider> Rocks()
        {
            var list = new List<Collider>(); var rnd = new Random(905);
            int guard = 0;
            while (list.Count < 16 && guard++ < 600)
            {
                float z = -125 + (float)rnd.NextDouble() * 250, hw = HalfWidth(z);
                float x = StreamX(z) * .35f + ((float)rnd.NextDouble() * 2 - 1) * (hw - 6);
                if (x * x + z * z > (RT.DOME_R - 12) * (RT.DOME_R - 12)) continue;
                if (MathF.Abs(x - StreamX(z)) < 6) continue;
                bool near = (x - BoatRest.X) * (x - BoatRest.X) + (z - BoatRest.Z) * (z - BoatRest.Z) < 26 * 26;
                foreach (var e in EyePos) if ((x - e.X) * (x - e.X) + (z - e.Z) * (z - e.Z) < 20 * 20) near = true;
                foreach (var c in list) if ((c.X - x) * (c.X - x) + (c.Z - z) * (c.Z - z) < 16 * 16) near = true;
                if (near) continue;
                float r = 1.6f + (float)rnd.NextDouble() * 2.4f, h = Height(x, z);
                list.Add(new Collider(x, z, r, h - 1, h + r * 1.6f));
            }
            return list;
        }

        /// <summary>崖上/涧底的树(纯外观)。返回 (x, z, 尺度, 种子)。</summary>
        public static List<(float X, float Z, float S, int Seed)> Trees()
        {
            var list = new List<(float, float, float, int)>(); var rnd = new Random(52);
            for (int i = 0; i < 1400 && list.Count < 260; i++)
            {
                float z = -260 + (float)rnd.NextDouble() * 520, hw = HalfWidth(z);
                float side = (float)rnd.NextDouble() < .5f ? -1 : 1, off = 2 + (float)rnd.NextDouble() * 70;
                float x = StreamX(z) * .35f + side * (hw + off);
                float h = Height(x, z); if (h > 88) continue;
                list.Add((x, z, .7f + (float)rnd.NextDouble() * .7f, rnd.Next(1, 9999)));
            }
            return list;
        }

        // ================= 飞舟 =================
        /// <summary>
        /// 飞舟姿态。u ∈ [0,1]: 过涧航行(由南向北, 高空滑行); u ∈ [1,2]: 被阵链拽落, 坠进碎石滩(2 = 落定)。
        /// pos = 船底中心(龙骨最低处); yaw 同 Actor.Yaw(船首朝向); pitch 正 = 船首上翘; roll 正 = 右舷下沉。
        /// </summary>
        public static void BoatPose(float u, out Vec3 pos, out float yaw, out float pitch, out float roll)
        {
            var rest = new Vec3(BoatRest.X, Height(BoatRest.X, BoatRest.Z) - .9f, BoatRest.Z);
            if (u <= 1f)
            {
                float k = MathUtil.Clamp(u, 0, 1);
                var a = new Vec3(-6, 66, 300); var b = new Vec3(6, 46, 46);
                pos = a + (b - a) * k; pos.X += 5f * MathF.Sin(k * 5.1f);
                yaw = MathF.PI + .08f * MathF.Cos(k * 5.1f); pitch = .02f; roll = -.05f * MathF.Cos(k * 5.1f);
                return;
            }
            float t = MathUtil.Clamp(u - 1, 0, 1), e = t * t * (3 - 2 * t);
            var from = new Vec3(6, 46, 46);
            pos = from + (rest - from) * e; pos.Y += MathF.Sin(t * MathF.PI) * 4f * (1 - t);
            yaw = MathF.PI + (BoatRestYaw - MathF.PI) * e; pitch = .02f * (1 - e) - .16f * MathF.Sin(t * MathF.PI); roll = BoatRestRoll * e + .18f * MathF.Sin(t * MathF.PI * 2) * (1 - t);
        }

        /// <summary>甲板站位(船体局部: x 右, z 船首向前, 原点 = 船底中心), 共 n 个; 甲板高 DeckY。</summary>
        public const float DeckY = RescueShipPlan.DeckY, BoatLen = RescueShipPlan.Len;
        /// <summary>甲板站位: 四列(避开桅、床弩、艉楼梯)× 七排。</summary>
        static readonly float[] DeckRows = { -10.5f, -8f, -5.5f, -3f, -.5f, 9f, 15.5f };
        public static Vec3 DeckSlot(int i)
        {
            float x = (i % 4 - 1.5f) * 1.6f, z = DeckRows[(i / 4) % DeckRows.Length];
            return new Vec3(x, DeckY, z);
        }
        /// <summary>
        /// 开战时众修士在船外的地面上散开(船体局部): 黄金角绕船一圈的椭圆(两舷离船壳 4~12.8 米, 船首船尾外 3~11.8 米), 同改版前「绕船心散开」的站法 ——
        /// 改版初版是全队在右舷外列成方阵, 实测(主角不在场, 40 个种子)同门一齐出发、破阵 11/40; 散开站 4/40(同改版前)。
        /// </summary>
        public static Vec3 GroundSlot(int i)
        {
            float ang = i * 2.39996f, k = (i % 5) * 2.2f;
            return new Vec3(MathF.Sin(ang) * (RescueShipPlan.StB[2] + 4f + k), RescueShipPlan.GroundY, MathF.Cos(ang) * (RescueShipPlan.Len * .5f + 3f + k));
        }

        /// <summary>船体局部 → 世界(只用 yaw + 高度, 甲板上站人用)。</summary>
        public static Vec3 BoatLocal(Vec3 pos, float yaw, Vec3 l)
        {
            float s = MathF.Sin(yaw), c = MathF.Cos(yaw);
            return new Vec3(pos.X + c * l.X + s * l.Z, pos.Y + l.Y, pos.Z - s * l.X + c * l.Z);
        }
    }

    /// <summary>锁龙涧的世界环境(Core 与外观共用; Game 层 MakeEnv 返回它)。</summary>
    public class GorgeEnv : WorldEnv
    {
        public GorgeEnv()
        {
            Kind = "suolong_gorge"; AirOnly = false; FlyRadius = RT.DOME_R - 1.5f;
            SpawnX = SuolongGorge.BoatRest.X - 10; SpawnZ = SuolongGorge.BoatRest.Z + 4;
            MinFlyY = -6; FallY = -14;
            Colliders.AddRange(SuolongGorge.Rocks());
            // 迫降的飞舟: 分部件的结构(船壳、甲板、舷墙、艉楼、桅、床弩、跳板…), 人能上船、在甲板上走; 部件各有耐久(RescueShipPlan)
            Destructible = true; Structures = RescueShipPlan.World();
        }
        public override float TerrainH(float x, float z) => SuolongGorge.Height(x, z);
        public override bool Walkable(float x, float z) => SuolongGorge.Walkable(x, z);
    }
}
