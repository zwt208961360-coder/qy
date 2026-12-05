using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 第五章飞舟「青鸾号」的部件表(建筑流水线见 Docs/BUILD_KIT.md; 玩法见 Docs/SETTINGS_正道第五章·驰援.md 第七节)。
    /// 楼船样式: 长 46 米、宽约 11.6 米, 平底方头; 舱底(龙骨, 人可站) + 主甲板 + 艉楼(两层高, 顶上一座床弩)。
    /// Build() 给船体局部坐标(x 右舷为正, z 船首为正, y 从船底起; 原点 = 船底中心), World() 按迫降姿态换成 Core 世界坐标放进 GorgeEnv.Structures。
    /// 网页(Tools/WebLab/ship.js 读 data/rescue_ship.json)与 Unity(Game/RescueShipModel.cs 读 Build())都按它逐件建模, 部件 id 一一对应。
    /// </summary>
    public static class RescueShipPlan
    {
        public const int IdBase = 7000;
        /// <summary>船长 / 甲板面高 / 甲板厚 / 舱底面高 / 舷墙高 / 舷墙厚 / 船壳厚 / 艉楼顶面高 / 艉楼顶厚 / 艉楼栏高 / 艉楼前壁 z / 船外地面约高(迫降时船底埋进碎石滩 .9 米)。</summary>
        public const float Len = 46f, DeckY = 5f, DeckT = .3f, HoldY = 1.4f, BulH = 1.2f, BulT = .3f, HullT = .5f, CastleY = 8.4f, RoofT = .3f, RailH = 1f, CastleZ = -13f, GroundY = .9f;
        /// <summary>船壳分段的站位(z)与该处半宽(船壳外皮)。第 0 段(-23..-13)上面是艉楼; 船首是 6 米宽的方头。</summary>
        public static readonly float[] StZ = { -23f, -13f, -5f, 3f, 11f, 17f, 23f };
        public static readonly float[] StB = { 4.4f, 5.6f, 5.8f, 5.8f, 5.5f, 4.6f, 3.0f };
        public static int Segs => StZ.Length - 1;
        /// <summary>z 处船壳外皮半宽(分段线性)。</summary>
        public static float HalfBeam(float z)
        {
            if (z <= StZ[0]) return StB[0];
            for (int i = 0; i < Segs; i++) if (z <= StZ[i + 1]) return StB[i] + (StB[i + 1] - StB[i]) * (z - StZ[i]) / (StZ[i + 1] - StZ[i]);
            return StB[Segs];
        }

        // ---- 舷门 / 跳板 / 艉楼梯 / 舱门 ----
        /// <summary>右舷舷门(舷墙在此断开, 接跳板)的中心 z 与宽。</summary>
        public const float GateZ = -5f, GateW = 1.4f;
        /// <summary>跳板: 顶平台在舷门外, 沿右舷船壳往船首方向一级级降到地面(级高 .25、级深 .45、宽 1.3)。</summary>
        public const int GangN = 16; public const float GangRise = .25f, GangRun = .45f, GangW = 1.3f;
        /// <summary>艉楼梯: 贴着艉楼前壁, 从甲板中线往右舷一级级升到艉楼顶(14 级, 级深 .3, 宽 .9)。</summary>
        public const int CStairN = 14; public const float CStairRun = .3f, CStairX0 = .1f, CStairZ0 = -12.45f, CStairZ1 = -11.55f;
        /// <summary>左舷舱门(通灵核舱): 中心 z、宽、门洞顶高。</summary>
        public const float DoorZ = -1f, DoorW = 1.6f, DoorTop = 3.8f;
        /// <summary>灵核(舱底中段; 是一个不走 AI 的 Actor, 不是结构)的位置(船体局部, 脚底)。</summary>
        public static readonly Vec3 CorePos = new Vec3(0, HoldY, -1f);
        /// <summary>灵核舱两道隔舱壁的 z(与第 2 段船壳同长: 舱门开在两壁之间)。</summary>
        public const float ChamberZ0 = -5f, ChamberZ1 = 3f;

        // ---- 桅 ----
        public static readonly (string Name, float Z, float Top)[] Masts = { ("桅·主", 2.5f, 25f), ("桅·前", 13.5f, 19f) };

        // ---- 床弩(器械): 弩台高 .55(一步跨上), 操弩手站在台尾; 弩身在台前 ----
        public struct Mount
        {
            public string Name; public float X, Z, Floor, Face, Arc;
            public Mount(string n, float x, float z, float floor, float face, float arc) { Name = n; X = x; Z = z; Floor = floor; Face = face; Arc = arc; }
        }
        /// <summary>弩台高(操弩手站在上面, 胸口高出舷墙) / 弩台向前伸 / 向后伸 / 半宽; 弩身前后位置与半宽、高。</summary>
        public const float PlatH = .55f, PlatFwd = 2f, PlatBack = .7f, PlatHW = .9f, BowZ0 = .5f, BowZ1 = 2f, BowHW = 1.1f, BowH = .9f;
        /// <summary>四座床弩: 名字 / 座位(船体局部) / 所在面高 / 朝向(船体局部 yaw: 0 船首, ±π/2 两舷, π 船尾) / 射界半角(弧度)。</summary>
        public static readonly Mount[] Mounts =
        {
            new Mount("床弩·艏", 0f, 19.5f, DeckY, 0f, 1.9f),
            new Mount("床弩·左舷", -3.3f, 6f, DeckY, -MathF.PI / 2, 1.4f),
            new Mount("床弩·右舷", 3.3f, 6f, DeckY, MathF.PI / 2, 1.4f),
            new Mount("床弩·艉楼", 0f, -18.5f, CastleY, MathF.PI, 1.9f),
        };
        /// <summary>床弩座位(操弩手脚底, 船体局部)。</summary>
        public static Vec3 Seat(Mount m) => new Vec3(m.X, m.Floor + PlatH, m.Z);

        // ================= 耐久(全写在这里; 设定文档第七节有表) =================
        // 结丹打建筑: 飞剑一击约 200(武器伤害 × Sim.StructDmgK 4 × 结丹境界倍率 3), 筑基约 70。凡人的刀箭不伤结构。不靠血量拖时间: 结丹三五剑到十来剑。
        /// <summary>船壳一段(长 6~10 米、高 5 米): 约 7 剑。打穿了从地面能钻进舱底, 压在上面的舷墙(艉楼段: 艉楼侧壁)跟着塌。</summary>
        public const float HpHull = 1400;
        /// <summary>一块甲板(半边一段): 约 4~5 剑。打坏就是一个洞, 站在上面的人掉进舱底; 架在上面的床弩跟着掉。</summary>
        public const float HpDeck = 900;
        /// <summary>舷墙一段: 两三剑。没了就没有掩护。</summary>
        public const float HpBul = 450;
        /// <summary>艉楼四壁: 约 5~6 剑。塌掉两面艉楼顶就落架(顶上的床弩、栏杆一起塌)。</summary>
        public const float HpCastleWall = 1100;
        public const float HpRoof = 800, HpRail = 300;
        /// <summary>桅(带望斗): 约 5 剑。两根桅都断了, 床弩没人瞭望, 只看得见凡人目力内(MortalTune.Sense)的敌人。</summary>
        public const float HpMast = 1000;
        /// <summary>左舷舱门: 一两剑。</summary>
        public const float HpDoor = 350;
        /// <summary>床弩: 约 3 剑(筑基约 9 剑或几记近身斩)。</summary>
        public const float HpBallista = 600;
        /// <summary>灵核舱隔舱壁。</summary>
        public const float HpChamber = 900;

        // ================= 结构 =================
        [ThreadStatic] static int _id;
        static Structure S(StructureKind k, string name, float x, float z, float yaw, float w, float d, float h, float hp, bool solid = false)
            => new Structure { Id = IdBase + _id++, Kind = k, Name = name, X = x, Z = z, Yaw = yaw, W = w, D = d, H = h, RoofH = 0, Hp = hp, MaxHp = hp, Indestructible = solid, State = StructState.Intact, Seed = _id * 7919 };
        static BoxCol B(float x, float z, float hw, float hd, float yaw, float y0, float y1) => new BoxCol(x, z, hw, hd, yaw, y0, y1);

        /// <summary>沿 (x0,z0)→(x1,z1) 的一道墙(厚 t, 往 inward 一侧偏 off): 盒子的 z 轴顺着墙走。</summary>
        static BoxCol Along(float x0, float z0, float x1, float z1, float t, float off, float y0, float y1, float ext = .05f)
        {
            float dx = x1 - x0, dz = z1 - z0, L = MathF.Sqrt(dx * dx + dz * dz), ux = dx / L, uz = dz / L;
            float nx = -uz, nz = ux;      // 左法线; 调用方用 off 的正负选内侧
            float cx = (x0 + x1) * .5f + nx * off, cz = (z0 + z1) * .5f + nz * off;
            return B(cx, cz, t * .5f, L * .5f + ext, MathF.Atan2(dx, dz), y0, y1);
        }
        /// <summary>右舷(s=+1)/左舷(-1)第 i 段船壳外皮线上的点(t ∈ [0,1])。</summary>
        static void Line(int i, int s, float t, out float x, out float z) { z = StZ[i] + (StZ[i + 1] - StZ[i]) * t; x = s * (StB[i] + (StB[i + 1] - StB[i]) * t); }
        /// <summary>沿船壳线、向内偏 off 的墙(off&gt;0 往船里)。</summary>
        static BoxCol Side(int i, int s, float t0, float t1, float th, float off, float y0, float y1, float ext = .05f)
        {
            Line(i, s, t0, out float x0, out float z0); Line(i, s, t1, out float x1, out float z1);
            return Along(x0, z0, x1, z1, th, s > 0 ? off : -off, y0, y1, ext);      // 右舷线朝 +z 走时左法线指向 -x(船里)
        }
        static string Sd(int s) => s < 0 ? "左" : "右";

        /// <summary>
        /// 生成全部部件(每次新建, 耐久满; id 按生成顺序固定, 外观层按 id 对应)。船体局部坐标。名字:
        /// 龙骨 / 船壳·左1..6 · 右1..6 · 艉 · 艏 / 甲板·左1..6 · 右1..6 / 舷墙·左2..6 · 右2..6 · 艏 / 艉楼墙·左 右 后 前 / 艉楼顶·左 右 / 艉楼栏·左 右 后 /
        /// 艉楼梯 / 跳板 / 桅·主 桅·前 / 床弩·艏 左舷 右舷 艉楼 / 灵核舱 / 舱门·左舷。
        /// </summary>
        public static List<Structure> Build()
        {
            _id = 0; var L = new List<Structure>();
            int n = Segs;
            // —— 龙骨 + 舱底(不可破坏, 人可站; 每段一块) ——
            var keel = S(StructureKind.Bridge, "龙骨", 0, 0, 0, StB[2] * 2, Len, HoldY, 1, true);
            for (int i = 0; i < n; i++) { float hw = MathF.Min(StB[i], StB[i + 1]) - HullT + .05f; keel.Boxes.Add(B(0, (StZ[i] + StZ[i + 1]) * .5f, hw, (StZ[i + 1] - StZ[i]) * .5f + .02f, 0, 0, HoldY)); }
            L.Add(keel);
            // —— 船壳: 每舷六段(左3 开舱门) + 艉板 + 艏板 ——
            for (int si = 0; si < 2; si++)
            {
                int s = si == 0 ? -1 : 1;
                for (int i = 0; i < n; i++)
                {
                    Line(i, s, .5f, out float mx, out float mz); float len = StZ[i + 1] - StZ[i];
                    var h = S(StructureKind.Wall, "船壳·" + Sd(s) + (i + 1), mx - s * HullT * .5f, mz, 0, HullT, len, DeckY, HpHull);
                    if (s < 0 && i == 2)
                    {   // 舱门洞: 门两侧两块 + 门槛(舱底高) + 门楣
                        float t0 = (DoorZ - DoorW * .5f - StZ[i]) / len, t1 = (DoorZ + DoorW * .5f - StZ[i]) / len;
                        h.Boxes.Add(Side(i, s, 0, t0, HullT, HullT * .5f, 0, DeckY, .02f));
                        h.Boxes.Add(Side(i, s, t1, 1, HullT, HullT * .5f, 0, DeckY, .02f));
                        h.Boxes.Add(Side(i, s, t0, t1, HullT, HullT * .5f, 0, HoldY, .02f));
                        h.Boxes.Add(Side(i, s, t0, t1, HullT, HullT * .5f, DoorTop, DeckY, .02f));
                    }
                    else h.Boxes.Add(Side(i, s, 0, 1, HullT, HullT * .5f, 0, DeckY));
                    h.Yaw = h.Boxes[0].Yaw; h.X = h.Boxes[0].X; h.Z = h.Boxes[0].Z; if (h.Boxes.Count > 1) { h.X = mx - s * HullT * .5f; h.Z = mz; }
                    L.Add(h);
                }
            }
            var stern = S(StructureKind.Wall, "船壳·艉", 0, StZ[0] + HullT * .5f, 0, StB[0] * 2, HullT, DeckY, HpHull);
            stern.Boxes.Add(B(0, StZ[0] + HullT * .5f, StB[0], HullT * .5f, 0, 0, DeckY)); L.Add(stern);
            var bow = S(StructureKind.Wall, "船壳·艏", 0, StZ[n] - HullT * .5f, 0, StB[n] * 2, HullT, DeckY, HpHull);
            bow.Boxes.Add(B(0, StZ[n] - HullT * .5f, StB[n], HullT * .5f, 0, 0, DeckY)); L.Add(bow);
            // —— 甲板: 每段左右两半; 每半 = 中间一块方板 + 顺着船壳的一条边板(船壳斜收处也铺满) ——
            for (int si = 0; si < 2; si++)
            {
                int s = si == 0 ? -1 : 1;
                for (int i = 0; i < n; i++)
                {
                    float z0 = StZ[i], z1 = StZ[i + 1], c = MathF.Max(StB[i], StB[i + 1]) - 1.8f, zc = (z0 + z1) * .5f, hd = (z1 - z0) * .5f;
                    var d = S(StructureKind.Bridge, "甲板·" + Sd(s) + (i + 1), s * c * .5f, zc, 0, c, z1 - z0, DeckT, HpDeck);
                    d.Boxes.Add(B(s * c * .5f, zc, c * .5f + .01f, hd + .01f, 0, DeckY - DeckT, DeckY));
                    d.Boxes.Add(Side(i, s, 0, 1, 1.6f, .3f + .8f, DeckY - DeckT, DeckY, .02f));
                    d.RubbleY = HoldY; d.RubbleH = .4f;
                    L.Add(d);
                }
            }
            // —— 舷墙: 第 1..5 段左右 + 船首; 右舷在舷门处断开 ——
            for (int si = 0; si < 2; si++)
            {
                int s = si == 0 ? -1 : 1;
                for (int i = 1; i < n; i++)
                {
                    float len = StZ[i + 1] - StZ[i], t0 = 0, t1 = 1;
                    if (s > 0 && MathF.Abs(StZ[i + 1] - GateZ) < .01f) t1 = (GateZ - GateW * .5f - StZ[i]) / len;
                    if (s > 0 && MathF.Abs(StZ[i] - GateZ) < .01f) t0 = (GateZ + GateW * .5f - StZ[i]) / len;
                    var bx = Side(i, s, t0, t1, BulT, BulT * .5f, DeckY, DeckY + BulH, t0 > 0 || t1 < 1 ? 0 : .05f);
                    var w = S(StructureKind.Wall, "舷墙·" + Sd(s) + (i + 1), bx.X, bx.Z, bx.Yaw, BulT, bx.HD * 2, BulH, HpBul);
                    w.Boxes.Add(bx); w.RubbleY = DeckY; w.RubbleH = .3f; L.Add(w);
                }
            }
            var bb = S(StructureKind.Wall, "舷墙·艏", 0, StZ[n] - BulT * .5f, 0, StB[n] * 2, BulT, BulH, HpBul);
            bb.Boxes.Add(B(0, StZ[n] - BulT * .5f, StB[n], BulT * .5f, 0, DeckY, DeckY + BulH)); bb.RubbleY = DeckY; bb.RubbleH = .3f; L.Add(bb);
            // —— 艉楼: 两侧壁(压在第 0 段船壳上) + 后壁 + 前壁; 顶两半; 顶上三面栏杆 ——
            for (int si = 0; si < 2; si++)
            {
                int s = si == 0 ? -1 : 1; var bx = Side(0, s, 0, 1, .4f, .2f, DeckY, CastleY);
                var w = S(StructureKind.Wall, "艉楼墙·" + Sd(s), bx.X, bx.Z, bx.Yaw, .4f, bx.HD * 2, CastleY - DeckY, HpCastleWall); w.Boxes.Add(bx); w.RubbleY = DeckY; w.RubbleH = .6f; L.Add(w);
            }
            var cb = S(StructureKind.Wall, "艉楼墙·后", 0, StZ[0] + .2f, 0, StB[0] * 2, .4f, CastleY - DeckY, HpCastleWall);
            cb.Boxes.Add(B(0, StZ[0] + .2f, StB[0] - .1f, .2f, 0, DeckY, CastleY)); cb.RubbleY = DeckY; cb.RubbleH = .6f; L.Add(cb);
            var cf = S(StructureKind.Wall, "艉楼墙·前", 0, CastleZ + .25f, 0, StB[1] * 2, .5f, CastleY - DeckY, HpCastleWall);
            cf.Boxes.Add(B(0, CastleZ + .25f, StB[1] - .3f, .25f, 0, DeckY, CastleY)); cf.RubbleY = DeckY; cf.RubbleH = .6f; L.Add(cf);
            for (int si = 0; si < 2; si++)
            {
                int s = si == 0 ? -1 : 1; float z0 = StZ[0] - .3f, z1 = CastleZ + .5f;
                var r = S(StructureKind.Bridge, "艉楼顶·" + Sd(s), s * 2.45f, (z0 + z1) * .5f, 0, 4.9f, z1 - z0, RoofT, HpRoof);
                r.Boxes.Add(B(s * 2.45f, (z0 + z1) * .5f, 2.46f, (z1 - z0) * .5f, 0, CastleY - RoofT, CastleY)); r.RubbleY = DeckY; r.RubbleH = .5f; L.Add(r);
            }
            for (int si = 0; si < 2; si++)
            {
                int s = si == 0 ? -1 : 1; float z0 = StZ[0] - .3f, z1 = CastleZ - .3f;
                var r = S(StructureKind.Wall, "艉楼栏·" + Sd(s), s * 4.75f, (z0 + z1) * .5f, 0, .2f, z1 - z0, RailH, HpRail);
                r.Boxes.Add(B(s * 4.75f, (z0 + z1) * .5f, .1f, (z1 - z0) * .5f, 0, CastleY, CastleY + RailH)); r.RubbleY = DeckY; r.RubbleH = .3f; L.Add(r);
            }
            var rb = S(StructureKind.Wall, "艉楼栏·后", 0, StZ[0] - .2f, 0, 9.7f, .2f, RailH, HpRail);
            rb.Boxes.Add(B(0, StZ[0] - .2f, 4.85f, .1f, 0, CastleY, CastleY + RailH)); rb.RubbleY = DeckY; rb.RubbleH = .3f; L.Add(rb);
            // —— 艉楼梯(不可破坏): 一级一个盒子 ——
            var cs = S(StructureKind.Stairs, "艉楼梯", CStairX0 + CStairN * CStairRun * .5f, (CStairZ0 + CStairZ1) * .5f, 0, CStairN * CStairRun, CStairZ1 - CStairZ0, CastleY - DeckY, 1, true);
            float rise = (CastleY - DeckY) / CStairN;
            for (int k = 1; k <= CStairN; k++) cs.Boxes.Add(B(CStairX0 + (k - .5f) * CStairRun, (CStairZ0 + CStairZ1) * .5f, CStairRun * .5f + .005f, (CStairZ1 - CStairZ0) * .5f, 0, DeckY, DeckY + k * rise));
            L.Add(cs);
            // —— 跳板(不可破坏): 舷门外的顶平台 + 16 级 ——
            float gb = HalfBeam(GateZ), gx = gb + .05f + GangW * .5f;
            var gp = S(StructureKind.Stairs, "跳板", gx, GateZ + GangN * GangRun * .5f, 0, GangW, GateW + GangN * GangRun, DeckY, 1, true);
            gp.Boxes.Add(B(gx, GateZ, GangW * .5f, GateW * .5f, 0, 0, DeckY));
            for (int k = 1; k <= GangN; k++) gp.Boxes.Add(B(gx, GateZ + GateW * .5f + (k - .5f) * GangRun, GangW * .5f, GangRun * .5f + .005f, 0, 0, DeckY - k * GangRise));
            L.Add(gp);
            // —— 桅(带望斗) ——
            foreach (var m in Masts)
            {
                var ms = S(StructureKind.Pavilion, m.Name, 0, m.Z, 0, .7f, .7f, m.Top - HoldY, HpMast);
                ms.Boxes.Add(B(0, m.Z, .35f, .35f, 0, HoldY, m.Top)); ms.RubbleY = DeckY; ms.RubbleH = .7f; ms.RubbleK = .9f; L.Add(ms);
            }
            // —— 床弩: 弩台 + 弩身(两个盒子都随朝向转) ——
            foreach (var m in Mounts)
            {
                float sf = MathF.Sin(m.Face), cf2 = MathF.Cos(m.Face);
                float pc = (PlatFwd - PlatBack) * .5f, bc = (BowZ0 + BowZ1) * .5f;
                var st = S(StructureKind.Stall, m.Name, m.X + sf * pc, m.Z + cf2 * pc, m.Face, PlatHW * 2, PlatFwd + PlatBack, PlatH + BowH, HpBallista);
                st.Boxes.Add(B(m.X + sf * pc, m.Z + cf2 * pc, PlatHW, (PlatFwd + PlatBack) * .5f, m.Face, m.Floor, m.Floor + PlatH));
                st.Boxes.Add(B(m.X + sf * bc, m.Z + cf2 * bc, BowHW, (BowZ1 - BowZ0) * .5f, m.Face, m.Floor + PlatH, m.Floor + PlatH + BowH));
                st.RubbleY = m.Floor; st.RubbleH = .4f; L.Add(st);
            }
            // —— 灵核舱: 前后两道隔舱壁(舱底到甲板下) ——
            float chw = StB[2] - HullT - .02f;
            var ch = S(StructureKind.Wall, "灵核舱", 0, (ChamberZ0 + ChamberZ1) * .5f, 0, chw * 2, ChamberZ1 - ChamberZ0, DeckY - DeckT - HoldY, HpChamber);
            ch.Boxes.Add(B(0, ChamberZ0 + .15f, chw, .15f, 0, HoldY, DeckY - DeckT)); ch.Boxes.Add(B(0, ChamberZ1 - .15f, chw, .15f, 0, HoldY, DeckY - DeckT));
            ch.RubbleY = HoldY; ch.RubbleH = .4f; L.Add(ch);
            // —— 左舷舱门 ——
            float dx = -(StB[2] - HullT * .5f);
            var door = S(StructureKind.Gate, "舱门·左舷", dx, DoorZ, 0, HullT, DoorW, DoorTop - HoldY, HpDoor);
            door.Boxes.Add(B(dx, DoorZ, HullT * .5f - .05f, DoorW * .5f, 0, HoldY, DoorTop)); door.RubbleY = HoldY; door.RubbleH = .3f; L.Add(door);
            return L;
        }

        /// <summary>部件所在层(导出用): 0 船体 / 舱底, 1 主甲板, 2 艉楼顶。</summary>
        public static int PartFloor(Structure s)
        {
            var n = s.Name;
            if (n.StartsWith("艉楼顶", StringComparison.Ordinal) || n.StartsWith("艉楼栏", StringComparison.Ordinal) || n == "床弩·艉楼") return 2;
            if (n.StartsWith("甲板", StringComparison.Ordinal) || n.StartsWith("舷墙", StringComparison.Ordinal) || n.StartsWith("床弩", StringComparison.Ordinal) || n.StartsWith("艉楼", StringComparison.Ordinal) || n.StartsWith("桅", StringComparison.Ordinal)) return 1;
            return 0;
        }

        // ================= 局部 ↔ 世界 =================
        /// <summary>船体局部 → 世界(只转 yaw; 同 SuolongGorge.BoatLocal)。</summary>
        public static Vec3 ToWorld(Vec3 pos, float yaw, Vec3 l)
        {
            float s = MathF.Sin(yaw), c = MathF.Cos(yaw);
            return new Vec3(pos.X + c * l.X + s * l.Z, pos.Y + l.Y, pos.Z - s * l.X + c * l.Z);
        }
        /// <summary>世界 → 船体局部。</summary>
        public static Vec3 ToLocal(Vec3 pos, float yaw, Vec3 w)
        {
            float s = MathF.Sin(yaw), c = MathF.Cos(yaw), dx = w.X - pos.X, dz = w.Z - pos.Z;
            return new Vec3(dx * c - dz * s, w.Y - pos.Y, dx * s + dz * c);
        }
        /// <summary>迫降姿态(BoatPose(2): 船底中心 + 船首朝向; 落定时不倾不仰)。</summary>
        public static void RestPose(out Vec3 pos, out float yaw) { SuolongGorge.BoatPose(2f, out pos, out yaw, out _, out _); }

        /// <summary>部件表换成世界坐标(新建, 耐久满)。</summary>
        public static List<Structure> World()
        {
            RestPose(out var pos, out float yaw); var L = Build();
            foreach (var s in L)
            {
                var c = ToWorld(pos, yaw, new Vec3(s.X, 0, s.Z)); s.X = c.X; s.Z = c.Z; s.Yaw += yaw; s.RubbleY += pos.Y;
                for (int i = 0; i < s.Boxes.Count; i++)
                {
                    var b = s.Boxes[i]; var p = ToWorld(pos, yaw, new Vec3(b.X, 0, b.Z));
                    s.Boxes[i] = new BoxCol(p.X, p.Z, b.HW, b.HD, b.Yaw + yaw, b.Y0 + pos.Y, b.Y1 + pos.Y);
                }
            }
            return L;
        }

        /// <summary>主甲板 / 艉楼顶上能站人的范围(船体局部; 凡人船员不越出, 免得从舷门、梯边掉下去)。level: 1 甲板 / 2 艉楼顶。</summary>
        public static bool OnDeckArea(Vec3 l, int level)
        {
            if (l.X > CStairX0 - .3f && l.X < CStairX0 + CStairN * CStairRun + .2f && l.Z > CStairZ0 - .1f && l.Z < CStairZ1 + .4f) return true;      // 艉楼梯上
            if (level == 2) return l.Z < CastleZ + .3f && l.Z > StZ[0] + .4f && MathF.Abs(l.X) < 4.25f;
            return l.Z > CastleZ + .9f && l.Z < StZ[StZ.Length - 1] - .9f && MathF.Abs(l.X) < HalfBeam(l.Z) - BulT - .55f;
        }
    }
}
