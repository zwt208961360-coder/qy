using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 正道第六章「酣战」的观星楼(guanxing_tower): 皇城西北角钦天监的星台, 已被魔道占领。设计见 Docs/SETTINGS_正道第六章·酣战.md。
    /// Core 坐标(北 = -z)。由南向北: 门前广场(出生点) → 外院南墙·观星门 → 外院(床弩/盾阵/骑兵) → 楼门 → 四层楼(天井贯通) → 楼顶观星台(浑天仪)。
    /// 没有禁制: 天井上下贯通直通楼顶, 楼外空域不设高度限制, 会飞的人可以直接飞上观星台。
    /// 楼体分部件耐久: 院墙每段、楼墙每段(窗间墙墩/窗槛)、每扇窗、每根大柱、两道门各自有耐久, 打坏哪块哪块消失(碰撞随之去掉), 其余照旧; 不做承重坍塌。
    /// 楼板按柱网分格可破坏; 观星台台沿(凡人的栏杆)、浑天仪、梁架是大体量部件(HpMassive, 2026-12-06 起可破坏)。开局已破损(魔道先前强攻过一轮, Sim.Guanxing GxWreck)。
    /// 阁内(各层室内, Indoor)不能飞; 四层有一根浑天仪机关柱(MarkedPillar)。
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
        public static readonly string[] FloorNames = { "外院", "承露堂", "列宿廊", "璇玑阁", "司天监", "观星台" };
        /// <summary>浑天仪(观星台北侧)。</summary>
        public static readonly Vec3 Armillary = new Vec3(0, SummitY, -37);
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

        /// <summary>部件所在层(导出 / 外观用): 楼外 0; 楼内按最低的盒子底高 1..4(楼板算它上面那层的地面); 观星台台面及台上的东西 5。</summary>
        public static int PartFloor(Structure s)
        {
            if (!InTower(s.X, s.Z, -.5f) || s.Boxes.Count == 0) return 0;
            float y0 = float.MaxValue; foreach (var b in s.Boxes) y0 = MathF.Min(y0, b.Y0);
            return Math.Max(1, Math.Min(Storeys + 1, (int)MathF.Floor((y0 + .9f) / SH) + 1));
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

        // ================= 耐久(楼体各部件的耐久全写在这里) =================
        // 结丹打建筑: 飞剑一击约 200(武器伤害 × Sim.StructDmgK 4 × 结丹境界倍率 3), 剑气约 1000(再 ×2)。凡人的刀箭不伤建筑(GxShots / 近战都不打结构)。
        // 规矩: 不靠血量拖时间 —— 一段墙结丹几剑到十来剑打穿, 柱子粗一些更耐打。数值改这里, 设定文档 §四 有表。
        /// <summary>院墙一段(长 ≤ CourtSeg 米、厚 3 米、高 8 米): 约 10 剑 / 两道剑气。</summary>
        public const float HpCourtWall = 2000;
        /// <summary>楼墙一段(一层每段 12~14 米; 二层起每面四个窗间墙墩, 各约 11 米): 约 8 剑。</summary>
        public const float HpWall = 1600;
        /// <summary>一个窗间的窗下槛墙 + 窗上横墙(宽 5 米), 一层楼门上的门楣: 约 4 剑。</summary>
        public const float HpWindowWall = 800;
        /// <summary>木窗棂(一扇, 5 × 4.3 米): 一两剑。打破了窗洞就能钻。</summary>
        public const float HpWindow = 300;
        /// <summary>大柱(1.6 米见方): 约 12 剑。</summary>
        public const float HpPillar = 2400;
        /// <summary>观星门、楼门: 十几剑或两三道剑气。</summary>
        public const float HpGate = 2600;
        public const float HpBarricade = 700, HpBallista = 900;
        /// <summary>一层的木梯(两跑 + 转角平台 + 栏杆, 整架算一件): 约 6 剑。打坏了禁军改从梯井抛索攀上去(Sim.Guanxing GxClimb)。</summary>
        public const float HpStair = 1200;
        /// <summary>一块楼板 / 观星台台面(按柱网分格, 约 9~10 米见方, 带楞木): 约 8 剑。打坏就是一个洞, 人能上下穿, 站在上面的掉下去; 残骸落在下一层(矮, 跨得过)。梁架、柱脚、梯口那一小块属大体量部件(HpMassive)。</summary>
        public const float HpSlab = 1600;
        /// <summary>
        /// 大体量部件(2026-12-06 起敌方部件一律可破坏, 原来不可破坏的几件): 门楼(院门上的楼) / 梁架(每层柱脚 + 梯口那一小块) / 台沿 / 浑天仪。耐久定成门的十几倍, 一般打不掉。
        /// 打掉之后: 门楼塌成矮瓦砾(院门更宽); 梁架塌了柱脚、梯口没了(站在上面的人掉下去, 凡人兵从那一层的木梯上不去, 会飞的不受影响); 台沿塌了凡人走得下台(会摔); 浑天仪碎了机关同样炸开(只一次)。
        /// </summary>
        public const float HpMassive = 40000;
        /// <summary>院墙分段长度(米)。</summary>
        public const float CourtSeg = 10;
        /// <summary>楼体墙面部件(院墙段 / 楼墙段 / 窗棂): 外观层逐件画、按状态显隐。大柱、门、拒马、床弩另画。</summary>
        public static bool IsWallPart(string n) => n != null && (n.StartsWith("院墙", StringComparison.Ordinal) || n.StartsWith("楼墙", StringComparison.Ordinal) || n.StartsWith("窗·", StringComparison.Ordinal));

        // ================= 结构 =================
        [ThreadStatic] static int _id;      // 并行测试各线程各自建楼
        static Structure S(StructureKind k, string name, float x, float z, float w, float d, float h, float hp, bool indestructible = false)
        {
            return new Structure { Id = IdBase + _id++, Kind = k, Name = name, X = x, Z = z, W = w, D = d, H = h, RoofH = 0, Hp = hp, MaxHp = hp, Indestructible = indestructible, State = StructState.Intact, Seed = _id * 7919 };
        }
        static BoxCol B(float x, float z, float hw, float hd, float y0, float y1) => new BoxCol(x, z, hw, hd, 0, y0, y1);

        /// <summary>
        /// 生成全部结构(每次新建, 耐久满; id 按生成顺序固定, 外观层按 id 对应)。名字带前缀便于查找:
        /// 观星门/楼门/床弩N/拒马/院墙·段·k/楼墙·N层面·k(墩k、窗k、门楣)/窗·N层面·k/大柱·N层k/楼板N/观星台/台沿/浑天仪。
        /// </summary>
        public static List<Structure> Build()
        {
            _id = 0; var L = new List<Structure>();
            float tx = TC.X, tz = TC.Z;
            // —— 外院院墙(墙顶可站人; 每 CourtSeg 米一段, 各自有耐久) ——
            void CWall(string n, float x0, float z0, float x1, float z1)
            {
                bool alongX = MathF.Abs(x1 - x0) >= MathF.Abs(z1 - z0); float a0 = alongX ? x0 : z0, a1 = alongX ? x1 : z1, len = a1 - a0;
                int pieces = Math.Max(1, (int)MathF.Ceiling(len / CourtSeg - .01f)); float step = len / pieces;
                for (int i = 0; i < pieces; i++)
                {
                    float p0 = a0 + i * step, p1 = p0 + step;
                    float sx0 = alongX ? p0 : x0, sx1 = alongX ? p1 : x1, sz0 = alongX ? z0 : p0, sz1 = alongX ? z1 : p1;
                    float cx = (sx0 + sx1) * .5f, cz = (sz0 + sz1) * .5f, hw = MathF.Abs(sx1 - sx0) * .5f, hd = MathF.Abs(sz1 - sz0) * .5f;
                    var s = S(StructureKind.Wall, n + "·" + (i + 1), cx, cz, hw * 2, hd * 2, CWallH, HpCourtWall); s.Boxes.Add(B(cx, cz, hw, hd, 0, CWallH)); L.Add(s);
                }
            }
            float ht = CWallT * .5f;
            CWall("院墙·南西", CX0, CZ1 - ht, -GateW * .5f, CZ1 + ht); CWall("院墙·南东", GateW * .5f, CZ1 - ht, CX1, CZ1 + ht);
            CWall("院墙·北西", CX0, CZ0 - ht, 0, CZ0 + ht); CWall("院墙·北东", 0, CZ0 - ht, CX1, CZ0 + ht);
            CWall("院墙·西南", CX0 - ht, -6, CX0 + ht, CZ1 - ht); CWall("院墙·西北", CX0 - ht, CZ0 + ht, CX0 + ht, -6);
            CWall("院墙·东南", CX1 - ht, -6, CX1 + ht, CZ1 - ht); CWall("院墙·东北", CX1 - ht, CZ0 + ht, CX1 + ht, -6);
            { var s = S(StructureKind.Archway, "门楼", 0, CZ1, GateW + 4, CWallT + 1, CWallH + 4, HpMassive); s.Massive = true; s.RubbleH = .4f; s.Boxes.Add(B(0, CZ1, GateW * .5f + .2f, ht, GateH, CWallH)); L.Add(s); }
            { var s = S(StructureKind.Gate, "观星门", 0, CZ1, GateW, CWallT * .6f, GateH, HpGate); s.Boxes.Add(B(0, CZ1, GateW * .5f, ht * .6f, 0, GateH)); L.Add(s); }
            // —— 外院: 拒马 ——
            foreach (var (x, z) in new[] { (-26f, 30f), (26f, 30f), (-8f, 33f), (8f, 33f), (-44f, 12f), (44f, 12f) }) L.Add(Barricade(x, z, 0, 0));
            // —— 床弩 ——
            for (int i = 0; i < Ballistae.Length; i++)
            {
                var b = Ballistae[i]; float y0 = FloorY(b.Floor);
                var s = S(StructureKind.Workshop, "床弩" + (i + 1), b.X, b.Z, 2.2f, 3.2f, 1.4f, HpBallista); s.Yaw = b.Yaw; s.Boxes.Add(B(b.X, b.Z, 1.1f, 1.6f, y0, y0 + 1.4f)); L.Add(s);
            }
            // —— 楼身: 各层四面墙, 分段各自有耐久(一层只开南门, 每面分 4~5 段; 二层起每面四个窗间墙墩 + 三个窗间(槛墙/横墙) + 三扇木窗棂) ——
            float o = TH - WallT * .5f, hwt = WallT * .5f;
            string[] sideN = { "南", "北", "西", "东" };
            for (int st = 0; st < Storeys; st++)
            {
                float y0 = st * SH, y1 = y0 + SH;
                for (int side = 0; side < 4; side++)
                {
                    bool ns = side < 2; float sg = side == 0 || side == 3 ? 1 : -1;      // 南 +z / 北 -z / 西 -x / 东 +x
                    float fx = ns ? tx : tx + sg * o, fz = ns ? tz + sg * o : tz;
                    string bn = "楼墙·" + (st + 1) + "层" + sideN[side] + "·";
                    // 沿墙的一维区间 [a,b] 一段 → 一个结构(盒子由 Seg 加)
                    Structure Piece(string name, float a, float b, float top, float hp, float hwt0)
                    {
                        float c = (a + b) * .5f, len = b - a;
                        var s = ns ? S(StructureKind.Wall, name, tx + c, fz, len, hwt0 * 2, top, hp) : S(StructureKind.Wall, name, fx, tz + c, hwt0 * 2, len, top, hp);
                        L.Add(s); return s;
                    }
                    void Seg(Structure s, float a, float b, float ya, float yb, float hwt0)
                    {
                        float c = (a + b) * .5f, h = (b - a) * .5f; if (h <= .01f || yb - ya <= .01f) return;
                        s.Boxes.Add(ns ? B(tx + c, fz, h, hwt0, ya, yb) : B(fx, tz + c, hwt0, h, ya, yb));
                    }
                    if (st == 0)
                    {
                        float[] cut = side == 0 ? new[] { -TH, -16f, -DoorW * .5f, DoorW * .5f, 16f, TH } : new[] { -TH, -18f, -6f, 6f, 18f, TH };
                        for (int k = 0, n = 0; k + 1 < cut.Length; k++)
                        {
                            if (side == 0 && k == 2) { var lin = Piece(bn + "门楣", cut[k], cut[k + 1], y1, HpWindowWall, hwt); Seg(lin, cut[k], cut[k + 1], y0 + DoorH, y1, hwt); continue; }
                            var s = Piece(bn + (++n), cut[k], cut[k + 1], y1, HpWall, hwt); Seg(s, cut[k], cut[k + 1], y0, y1, hwt);
                        }
                    }
                    else
                    {
                        float[] piers = { -TH, -18.5f, -13.5f, -2.5f, 2.5f, 13.5f, 18.5f, TH };
                        for (int k = 0; k < piers.Length; k += 2) { var s = Piece(bn + "墩" + (k / 2 + 1), piers[k], piers[k + 1], y1, HpWall, hwt); Seg(s, piers[k], piers[k + 1], y0, y1, hwt); }
                        for (int k = 1; k + 1 < piers.Length; k += 2)
                        {
                            int wi = k / 2 + 1;
                            var s = Piece(bn + "窗" + wi, piers[k], piers[k + 1], y1, HpWindowWall, hwt); Seg(s, piers[k], piers[k + 1], y0, y0 + 1.2f, hwt); Seg(s, piers[k], piers[k + 1], y0 + 5.5f, y1, hwt);
                            var w = Piece("窗·" + (st + 1) + "层" + sideN[side] + "·" + wi, piers[k], piers[k + 1], y0 + 5.5f, HpWindow, hwt * .4f); Seg(w, piers[k], piers[k + 1], y0 + 1.2f, y0 + 5.5f, hwt * .4f);
                        }
                    }
                }
            }
            { var s = S(StructureKind.Gate, "楼门", tx, tz + o, DoorW, WallT, DoorH, HpGate); s.Boxes.Add(B(tx, tz + o, DoorW * .5f, hwt * 1.1f, 0, DoorH)); L.Add(s); }
            // —— 楼板 / 观星台台面: 按柱网分格, 一格一块可破坏(天井、梯井口留洞); 柱脚与梯口的小块连同梁架是大体量部件(HpMassive, 一般打不掉; 柱子、梯口不悬空, 也不做承重坍塌) ——
            float[] grid = { -TH, -21f, -10.5f, 0f, 10.5f, 21f, TH };
            for (int lv = 1; lv <= Storeys; lv++)
            {
                float y = lv * SH, ya = y - SlabT; bool top = lv == Storeys;
                var frame = S(StructureKind.Pavilion, top ? "观星台" : "楼板" + lv, tx, tz, TH * 2, TH * 2, y, HpMassive); frame.Massive = true; frame.RubbleY = ya; frame.RubbleH = .02f; frame.RubbleK = .02f;      // 梁架塌了只是柱脚、梯口那几小块没了(不在楼心堆一座瓦砾)
                foreach (var gx in new[] { -21f, -10.5f, 0f, 10.5f, 21f }) foreach (var gz in new[] { -21f, -10.5f, 0f, 10.5f, 21f })
                    if (IsPillarSpot(gx, gz)) frame.Boxes.Add(B(tx + gx, tz + gz, .95f, .95f, ya, y));
                frame.Boxes.Add(B((StairX0 + StairX1) * .5f, WellZ0 - 1.4f, StairW * .5f, 1.4f, ya, y));      // 梯口(木梯上来踏上楼面的那一小块)
                L.Add(frame);
                for (int i = 0; i < 6; i++) for (int j = 0; j < 6; j++)
                {
                    var rs = new List<(float, float, float, float)> { (tx + grid[i], tx + grid[i + 1], tz + grid[j], tz + grid[j + 1]) };
                    rs = CutRects(rs, tx - AH, tx + AH, tz - AH, tz + AH); rs = CutRects(rs, StairX0, StairX1, WellZ0, WellZ1); if (rs.Count == 0) continue;
                    float cx = tx + (grid[i] + grid[i + 1]) * .5f, cz = tz + (grid[j] + grid[j + 1]) * .5f;
                    var s = S(StructureKind.Pavilion, (top ? "台面·" : "楼面·" + (lv + 1) + "层·") + (j * 6 + i + 1), cx, cz, grid[i + 1] - grid[i], grid[j + 1] - grid[j], y, HpSlab);
                    s.RubbleY = (lv - 1) * SH; s.RubbleH = .5f; s.RubbleK = .3f;
                    foreach (var (x0, x1, z0, z1) in rs) s.Boxes.Add(B((x0 + x1) * .5f, (z0 + z1) * .5f, (x1 - x0) * .5f, (z1 - z0) * .5f, ya, y));
                    L.Add(s);
                }
            }
            // —— 观星台: 台沿矮墙(1.3 米石栏, 凡人走不下台; 会飞的人飞得过去) + 浑天仪 ——
            {
                float y = SummitY, e = TH - .4f; var s = S(StructureKind.Wall, "台沿", tx, tz, TH * 2, TH * 2, 1.3f, HpMassive); s.Massive = true; s.RubbleY = y; s.RubbleH = .02f; s.RubbleK = .02f;
                s.Boxes.Add(B(tx, tz + e, TH, .4f, y, y + 1.3f)); s.Boxes.Add(B(tx, tz - e, TH, .4f, y, y + 1.3f));
                s.Boxes.Add(B(tx + e, tz, .4f, TH, y, y + 1.3f)); s.Boxes.Add(B(tx - e, tz, .4f, TH, y, y + 1.3f)); L.Add(s);
                var a = Armillary; var h = S(StructureKind.Statue, "浑天仪", a.X, a.Z, 7, 7, 8, HpMassive); h.Massive = true; h.RubbleY = y; h.RubbleH = .6f;
                h.Boxes.Add(B(a.X, a.Z, 3.5f, 3.5f, y, y + 1.4f)); h.Boxes.Add(B(a.X, a.Z, 2.4f, 2.4f, y + 1.4f, y + 6.4f)); L.Add(h);
            }
            // —— 柱(每层: 天井四角 + 四边中点 + 外圈四根) ——
            for (int st = 0; st < Storeys; st++)
            {
                float y0 = st * SH, y1 = y0 + SH - SlabT; int k = 0;
                foreach (var (px, pz) in new[] { (-10.5f, -10.5f), (10.5f, -10.5f), (-10.5f, 10.5f), (10.5f, 10.5f), (-10.5f, 0f), (10.5f, 0f), (0f, -10.5f), (0f, 10.5f), (-21f, -21f), (21f, -21f), (-21f, 21f), (21f, 21f) })
                {
                    if (st == 0 && pz > 0 && MathF.Abs(px) < 1) continue;      // 一层楼门正对的中柱让开
                    string pn = "大柱·" + (st + 1) + "层" + (++k); if (pn + MarkTag == MarkedPillar) pn = MarkedPillar;      // 浑天仪机关柱: 名字带标记(外观层据此画记号), 耐久同普通大柱
                    var s = S(StructureKind.Wall, pn, tx + px, tz + pz, 1.6f, 1.6f, y1, HpPillar); s.Boxes.Add(B(tx + px, tz + pz, .8f, .8f, y0, y1)); L.Add(s);
                }
            }
            // —— 木梯(每层西南角一架, 一~四层; 四层的通到观星台): 实体踏步, 凡人一级级走上去 ——
            for (int f = 1; f <= Storeys; f++)
            {
                float y0 = FloorY(f);
                var s = S(StructureKind.Stairs, "木梯·" + f + "层", (StairX0 + StairX1) * .5f, (StairSZ0 + StairSZ1) * .5f, StairW, StairW, y0 + SH, HpStair);      // 占地记在转角平台(残骸堆在墙角, 不挡路)
                foreach (var b in StairBoxes(f)) s.Boxes.Add(b);
                L.Add(s);
            }
            // —— 各层拒马 ——
            for (int f = 1; f <= Storeys; f++)
            {
                float y0 = FloorY(f);
                foreach (var (bx, bz, yaw) in BarricadeSpots(f)) L.Add(Barricade(bx, bz, y0, yaw));
            }
            return L;
        }

        /// <summary>
        /// 浑天仪机关柱(策划定): 顶层的下一层(四层)南侧正中、紧贴天井的那根大柱, 部件名带标记「·机关」(外观层据此画记号)。
        /// 打坏它 → 观星台的浑天仪炸开, 台上所有敌人震荡(Sim.Guanxing GxArmillaryBlast)。耐久同普通大柱(HpPillar), 不加厚; 开局破损不碰它。
        /// </summary>
        public const string MarkTag = "·机关", MarkedPillar = "大柱·4层8" + MarkTag;
        public static bool IsMarked(Structure s) => s != null && s.Name == MarkedPillar;

        /// <summary>
        /// 开局破损(魔道先前强攻过一轮)可以塌掉的楼板: 只在二、三层楼面(四层是守军集结处), 且只取北排 / 东列的外圈格(木梯、梯井在西南角, 绕天井的路线在内圈,
        /// 三层南窗进来的落脚处在南排: 都不碰), 格子里有开场岗位的也不塌。保证禁军上楼、守军上撤的路线都走得通。
        /// </summary>
        public static bool WreckableSlab(Structure s)
        {
            const string pre = "楼面·";
            if (s == null || !s.Name.StartsWith(pre, StringComparison.Ordinal)) return false;
            int f = s.Name[pre.Length] - '0'; if (f < 2 || f > 3) return false;
            int dot = s.Name.LastIndexOf('·'); if (!int.TryParse(s.Name.Substring(dot + 1), out int idx)) return false;
            int i = (idx - 1) % 6, j = (idx - 1) / 6;
            if (!((j == 0 && i >= 1) || (i == 5 && j <= 4))) return false;
            foreach (var p in Posts()) if (p.Floor == f && MathF.Abs(p.X - s.X) < s.W * .5f + 1.5f && MathF.Abs(p.Z - s.Z) < s.D * .5f + 1.5f) return false;
            return true;
        }

        /// <summary>阁内(各层室内, 不含天井、观星台与楼外): 不能飞(策划定, 敌我同规则; Sim.Guanxing GxIndoorRule)。天井上下贯通、露天, 不算室内。</summary>
        public static bool Indoor(Vec3 p) => p.Y > -1 && p.Y < SummitY - .3f && InTower(p.X, p.Z, WallT * .5f + .2f) && !InAtrium(p.X, p.Z);

        /// <summary>柱位(相对楼心): 天井四角 + 四边中点 + 外圈四根。</summary>
        static bool IsPillarSpot(float gx, float gz)
        {
            float ax = MathF.Abs(gx), az = MathF.Abs(gz);
            return (ax == 21f && az == 21f) || (ax == 10.5f && az == 10.5f) || (ax == 10.5f && az == 0) || (ax == 0 && az == 10.5f);
        }
        /// <summary>从一组矩形里挖掉一个矩形洞 (x0,x1,z0,z1)。</summary>
        static List<(float, float, float, float)> CutRects(List<(float, float, float, float)> rs, float hx0, float hx1, float hz0, float hz1)
        {
            var o = new List<(float, float, float, float)>();
            foreach (var (x0, x1, z0, z1) in rs)
            {
                if (hx0 >= x1 - .01f || hx1 <= x0 + .01f || hz0 >= z1 - .01f || hz1 <= z0 + .01f) { o.Add((x0, x1, z0, z1)); continue; }
                if (hx0 > x0 + .01f) o.Add((x0, hx0, z0, z1));
                if (hx1 < x1 - .01f) o.Add((hx1, x1, z0, z1));
                float mx0 = MathF.Max(x0, hx0), mx1 = MathF.Min(x1, hx1);
                if (hz0 > z0 + .01f) o.Add((mx0, mx1, z0, hz0));
                if (hz1 < z1 - .01f) o.Add((mx0, mx1, hz1, z1));
            }
            return o;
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
            // 编制(用户定): 十人一队、队正筑基 —— 共 70 人 7 队: 外院 20(两队), 一~四层、观星台各 10(各一队)
            // 外院(层 0): 南墙墙头弓手 6; 门内盾墙 4; 楼门前枪阵 3; 两翼骑兵 4; 床弩 2; 校尉 1
            foreach (var x in new[] { -40f, -27f, -15f, 15f, 27f, 40f }) L.Add(new Post(Role.Archer, 0, x, CZ1, S0));
            foreach (var x in new[] { -6f, -2f, 2f, 6f }) L.Add(new Post(Role.Shield, 0, x, 44, S0));
            foreach (var x in new[] { -4f, 0f, 4f }) L.Add(new Post(Role.Spear, 0, x, 16, S0));
            L.Add(new Post(Role.Cavalry, 0, -52, 26, S0)); L.Add(new Post(Role.Cavalry, 0, -46, 18, S0)); L.Add(new Post(Role.Cavalry, 0, 52, 26, S0)); L.Add(new Post(Role.Cavalry, 0, 46, 18, S0));
            L.Add(new Post(Role.Ballista, 0, Ballistae[0].X, Ballistae[0].Z - 2.4f, S0, 0)); L.Add(new Post(Role.Ballista, 0, Ballistae[1].X, Ballistae[1].Z - 2.4f, S0, 1));
            L.Add(new Post(Role.Officer, 0, 0, 30, S0));
            // 一层 承露堂: 门内枪 2 + 盾墙 3; 北侧拒马后弓手 4; 校尉
            L.Add(new Post(Role.Spear, 1, -3, 4, S0)); L.Add(new Post(Role.Spear, 1, 3, 4, S0));
            foreach (var x in new[] { -6f, 0f, 6f }) L.Add(new Post(Role.Shield, 1, x, -2, S0));
            foreach (var x in new[] { -14f, -4f, 6f, 16f }) L.Add(new Post(Role.Archer, 1, x, -39, S0));
            L.Add(new Post(Role.Officer, 1, -20, -44, S0));
            // 二层 列宿廊: 四角弓手; 北侧拒马旁盾 2; 天井口枪 2; 床弩; 校尉
            L.Add(new Post(Role.Archer, 2, -24, -44, .6f)); L.Add(new Post(Role.Archer, 2, 24, -44, -.6f)); L.Add(new Post(Role.Archer, 2, -24, 4, N - .6f)); L.Add(new Post(Role.Archer, 2, 24, 4, N + .6f));
            L.Add(new Post(Role.Shield, 2, 15, -38, 0)); L.Add(new Post(Role.Shield, 2, 22, -36, 0));
            L.Add(new Post(Role.Spear, 2, -11, -28, 1.57f)); L.Add(new Post(Role.Spear, 2, 11, -12, -1.57f));
            L.Add(new Post(Role.Ballista, 2, Ballistae[2].X, Ballistae[2].Z - 2.4f, S0, 2));
            L.Add(new Post(Role.Officer, 2, 20, -46, 0));
            // 三层 璇玑阁: 弓手 5 + 盾 3 + 枪 2
            L.Add(new Post(Role.Archer, 3, -24, 6, N)); L.Add(new Post(Role.Archer, 3, -14, 8, N)); L.Add(new Post(Role.Archer, 3, 22, -44, .6f)); L.Add(new Post(Role.Archer, 3, 10, -46, 0)); L.Add(new Post(Role.Archer, 3, 24, 6, N));
            L.Add(new Post(Role.Shield, 3, -18, 2, N)); L.Add(new Post(Role.Shield, 3, -24, 0, N)); L.Add(new Post(Role.Shield, 3, 4, -40, 0));
            L.Add(new Post(Role.Spear, 3, -11, -6, 1.57f)); L.Add(new Post(Role.Spear, 3, 11, -34, -1.57f));
            // 四层 司天监: 弓手 4、盾 3、枪 2、校尉
            L.Add(new Post(Role.Shield, 4, 6, 4, N));
            L.Add(new Post(Role.Archer, 4, 24, 6, N)); L.Add(new Post(Role.Archer, 4, 14, 9, N)); L.Add(new Post(Role.Archer, 4, -20, -45, .4f)); L.Add(new Post(Role.Archer, 4, -8, -45, 0));
            L.Add(new Post(Role.Shield, 4, 16, 2, N)); L.Add(new Post(Role.Shield, 4, 24, -2, N));
            L.Add(new Post(Role.Spear, 4, -11, -6, 1.57f)); L.Add(new Post(Role.Spear, 4, 11, -34, -1.57f));
            L.Add(new Post(Role.Officer, 4, 22, 8, N));
            // 观星台: 台沿四角 + 南北台沿弓手 6、盾 2、枪 2
            L.Add(new Post(Role.Archer, 5, -26, 6, N - .7f)); L.Add(new Post(Role.Archer, 5, 26, 6, N + .7f)); L.Add(new Post(Role.Archer, 5, -26, -46, .7f)); L.Add(new Post(Role.Archer, 5, 26, -46, -.7f));
            L.Add(new Post(Role.Archer, 5, 0, 7, N)); L.Add(new Post(Role.Archer, 5, 0, -47, 0));
            L.Add(new Post(Role.Shield, 5, -8, 4, N)); L.Add(new Post(Role.Shield, 5, 8, 4, N));
            L.Add(new Post(Role.Spear, 5, -22, -20, 1.57f)); L.Add(new Post(Role.Spear, 5, 22, -20, -1.57f));
            return L;
        }

        // ================= 禁军(陆沉带来的凡人军队) =================
        // —— 木梯(楼内西南角, 各层同一位置, 一~四层各一架; 四层的通到观星台): 一座楼里的主楼梯 ——
        // 转角两跑, 梯宽 3.6 米(四人并行): 第一跑贴南墙由东向西上 4.5 米 → 西南角 3.6 米见方的休息平台 → 第二跑贴西墙由南向北再上 4.5 米, 从上一层楼板的梯井口(Well)出来。
        // 每跑 18 级(17 块踏板 + 平台/楼面), 级高 .25、踏面 .40(坡度约 32°)。贴的是两段实墙墩, 不挡窗; 梯井口里、梯脚前都没有站位(三层那架拒马在梯脚北半边, 人走南半边)。
        public const int StairN = 18;
        public const float StairW = 3.6f, StairRise = SH / (StairN * 2), StairRun = .4f, StairT = .3f;
        /// <summary>转角平台与第二跑(贴西墙)的 x 范围; 第一跑(贴南墙)的 z 范围; 第一跑梯脚(最东一级的东沿)的 x。</summary>
        public const float StairX0 = -TH + WallT, StairX1 = StairX0 + StairW, StairSZ1 = -20 + TH - WallT, StairSZ0 = StairSZ1 - StairW, StairFootX = StairX1 + (StairN - 1) * StairRun;
        /// <summary>梯井口(上一层楼板在第二跑上方留的洞): x 同第二跑, z 范围。</summary>
        public const float WellX0 = StairX0, WellX1 = StairX1, WellZ1 = StairSZ0, WellZ0 = StairSZ0 - (StairN - 1) * StairRun;

        /// <summary>一架木梯的碰撞盒(薄踏板, 梯下是空的): 第一跑 17 级 + 转角平台 + 第二跑 17 级。floor 1..4 = 从这一层往上的那架。</summary>
        public static List<BoxCol> StairBoxes(int floor)
        {
            var L = new List<BoxCol>(); float y0 = FloorY(floor), xm = (StairX0 + StairX1) * .5f, zm = (StairSZ0 + StairSZ1) * .5f, hw = StairW * .5f, hr = StairRun * .5f + .01f;
            for (int k = 0; k < StairN - 1; k++) { float top = y0 + (k + 1) * StairRise; L.Add(B(StairFootX - (k + .5f) * StairRun, zm, hr, hw, top - StairT, top)); }
            { float top = y0 + StairN * StairRise; L.Add(B(xm, zm, hw, hw, top - StairT, top)); }
            for (int k = 0; k < StairN - 1; k++) { float top = y0 + (StairN + k + 1) * StairRise; L.Add(B(xm, WellZ1 - (k + .5f) * StairRun, hw, hr, top - StairT, top)); }
            return L;
        }

        /// <summary>凡人上一层楼的路点(floor 1..4): 梯脚东侧候场 → 梯脚 → 转角平台 → 上一层梯口(梯井口北沿外)。</summary>
        public static Vec3[] StairPath(int floor)
        {
            float y0 = FloorY(floor), xm = (StairX0 + StairX1) * .5f, zm = StairSZ1 - .9f;
            return new[] { new Vec3(StairFootX + 4.6f, y0, zm), new Vec3(StairFootX + .6f, y0, zm), new Vec3(xm, y0 + SH * .5f, zm), new Vec3(xm, y0 + SH, WellZ0 - .9f) };
        }
        /// <summary>木梯在 (x,z) 处的踏面高度(相对本层楼面; 不在梯上返回 -1)。Sim 用它判断"人是不是从梯上掉下去了"。</summary>
        public static float StairHeightAt(float x, float z)
        {
            if (x >= StairX0 - .3f && x <= StairX1 + .3f && z >= WellZ0 - 2f && z <= WellZ1 + .1f) return SH * .5f + MathUtil.Clamp((WellZ1 - z) / StairRun, 0, StairN) * StairRise;
            if (z >= StairSZ0 - .3f && z <= StairSZ1 + .3f && x >= StairX0 - .3f && x <= StairFootX + 1.5f) return MathUtil.Clamp((StairFootX - x) / StairRun + 1, 0, StairN) * StairRise;
            return -1;
        }
        /// <summary>梯井口(floor 层楼面上的洞, floor 2..5)。pad &gt; 0 向外扩。</summary>
        public static bool InWell(float x, float z, float pad = 0) => x > WellX0 - pad && x < WellX1 + pad && z > WellZ0 - pad && z < WellZ1 + pad;
        /// <summary>梯脚(floor 1..4: 从这层上楼先走到这里)。</summary>
        public static Vec3 StairFoot(int floor) => StairPath(Math.Max(1, Math.Min(Storeys, floor)))[1];
        /// <summary>梯口(floor 2..5: 从下一层上来踏上本层楼面的地方; 5 = 观星台)。</summary>
        public static Vec3 StairTop(int floor) => StairPath(Math.Max(1, Math.Min(Storeys, floor - 1)))[3];
        /// <summary>楼梯绳索兜底: 木梯被打坏后, 禁军从梯井口正下方抛索攀上去(可见、可被打), 落在梯井东沿外。返回(起攀点, 上层落脚点)。</summary>
        public static (Vec3 From, Vec3 To) StairRope(int floor)
        {
            float y0 = FloorY(floor), z = (WellZ0 + WellZ1) * .5f;
            return (new Vec3(WellX1 - .6f, y0, z), new Vec3(WellX1 + 1.1f, y0 + SH, z));
        }
        /// <summary>楼门内外两个路点(禁军进楼)。</summary>
        public static readonly Vec3 DoorOut = new Vec3(0, 0, TC.Z + TH + 5), DoorIn = new Vec3(0, 0, TC.Z + TH - 7);

        /// <summary>禁军在门前广场列阵(陆沉身后, 面朝北 = Yaw π): 前排盾、次排枪、后排弓, 骑兵在两翼。</summary>
        /// <param name="shieldGap">盾兵横队的间距(Tuning.BODY.ShieldRowSp; 默认 = 旧值 2.4)。</param>
        public static List<Post> AllyPosts(int archers, int shields, int spears, int cavalry, float shieldGap = 2.4f)
        {
            var L = new List<Post>(); const float N = MathF.PI;
            void Row(Role r, int n, float z, float gap) { for (int i = 0; i < n; i++) L.Add(new Post(r, 0, (i - (n - 1) * .5f) * gap, z, N)); }
            Row(Role.Shield, shields, 128, shieldGap); Row(Role.Spear, spears, 131, 2.4f); Row(Role.Archer, archers, 136, 2.2f);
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
