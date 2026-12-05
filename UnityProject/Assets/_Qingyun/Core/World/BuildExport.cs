using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text;

namespace Qingyun.Core
{
    /// <summary>
    /// 建筑流水线第一步: 把 Core 的部件清单(Structure + 碰撞盒)导出成 JSON, 给网页建模台(Tools/WebLab)读。说明见 Docs/BUILD_KIT.md。
    /// Core 的部件清单是唯一的事实来源: 网页和 Unity 的画面都按它一件件建模(部件 id 一一对应), 这里不含任何外观信息。
    /// 通用部分: Structures()(任何场景的结构表都能用)。每座建筑另写一个 XxxJson() 把本场景的平面常数(院墙范围、层高、楼梯…)一并带上。
    /// 写文件由测试做: CoreTests/Tests/BuildExportTests.cs(QY_EXPORT=1 时重写 Tools/WebLab/data/*.json; 平时校验文件没有过期)。
    /// </summary>
    public static class BuildExport
    {
        static string F(float v) { var s = MathF.Round(v, 4).ToString("0.####", CultureInfo.InvariantCulture); return s == "-0" ? "0" : s; }
        static string Q(string s) => "\"" + (s ?? "").Replace("\\", "\\\\").Replace("\"", "\\\"") + "\"";

        /// <summary>
        /// 结构表 → JSON 数组。每件: id(唯一编号, 外观层按它对应) / kind(StructureKind) / name / x z yaw w d h / hp / solid(不可破坏) /
        /// floor(所在层, floorOf 给) / boxes: [[x, z, 半宽, 半深, yaw, y0, y1], …](碰撞盒 = 这件部件的真实位置尺寸)。
        /// </summary>
        public static void Structures(StringBuilder sb, IEnumerable<Structure> list, Func<Structure, int> floorOf)
        {
            sb.Append("[\n"); bool first = true;
            foreach (var s in list)
            {
                if (!first) sb.Append(",\n"); first = false;
                sb.Append("  {\"id\":").Append(s.Id).Append(",\"kind\":").Append(Q(s.Kind.ToString())).Append(",\"name\":").Append(Q(s.Name))
                  .Append(",\"x\":").Append(F(s.X)).Append(",\"z\":").Append(F(s.Z)).Append(",\"yaw\":").Append(F(s.Yaw)).Append(",\"w\":").Append(F(s.W)).Append(",\"d\":").Append(F(s.D)).Append(",\"h\":").Append(F(s.H))
                  .Append(",\"hp\":").Append(F(s.MaxHp)).Append(",\"solid\":").Append(s.Indestructible ? "true" : "false").Append(",\"floor\":").Append(floorOf != null ? floorOf(s) : 0).Append(",\"boxes\":[");
                for (int i = 0; i < s.Boxes.Count; i++)
                {
                    var b = s.Boxes[i]; if (i > 0) sb.Append(',');
                    sb.Append('[').Append(F(b.X)).Append(',').Append(F(b.Z)).Append(',').Append(F(b.HW)).Append(',').Append(F(b.HD)).Append(',').Append(F(b.Yaw)).Append(',').Append(F(b.Y0)).Append(',').Append(F(b.Y1)).Append(']');
                }
                sb.Append("]}");
            }
            sb.Append("\n]");
        }

        static void Num(StringBuilder sb, string k, float v, bool comma = true) { sb.Append(Q(k)).Append(':').Append(F(v)); if (comma) sb.Append(','); }
        static void V3(StringBuilder sb, Vec3 p) { sb.Append('[').Append(F(p.X)).Append(',').Append(F(p.Y)).Append(',').Append(F(p.Z)).Append(']'); }

        /// <summary>观星楼(正道第六章): 部件清单 + 平面常数 + 站位(网页里摆等身人当尺度参照) + 木梯路点。</summary>
        public static string GuanxingJson()
        {
            var sb = new StringBuilder(1 << 16);
            sb.Append("{\n\"scene\":").Append(Q(GuanxingPlan.Scene)).Append(",\n\"plan\":{");
            Num(sb, "cx0", GuanxingPlan.CX0); Num(sb, "cx1", GuanxingPlan.CX1); Num(sb, "cz0", GuanxingPlan.CZ0); Num(sb, "cz1", GuanxingPlan.CZ1);
            Num(sb, "cWallH", GuanxingPlan.CWallH); Num(sb, "cWallT", GuanxingPlan.CWallT); Num(sb, "gateW", GuanxingPlan.GateW); Num(sb, "gateH", GuanxingPlan.GateH);
            Num(sb, "plazaHX", GuanxingPlan.PlazaHX); Num(sb, "plazaZ1", GuanxingPlan.PlazaZ1);
            Num(sb, "tx", GuanxingPlan.TC.X); Num(sb, "tz", GuanxingPlan.TC.Z); Num(sb, "TH", GuanxingPlan.TH); Num(sb, "SH", GuanxingPlan.SH); Num(sb, "storeys", GuanxingPlan.Storeys);
            Num(sb, "slabT", GuanxingPlan.SlabT); Num(sb, "AH", GuanxingPlan.AH); Num(sb, "wallT", GuanxingPlan.WallT); Num(sb, "doorW", GuanxingPlan.DoorW); Num(sb, "doorH", GuanxingPlan.DoorH);
            Num(sb, "summitY", GuanxingPlan.SummitY);
            Num(sb, "stairN", GuanxingPlan.StairN); Num(sb, "stairW", GuanxingPlan.StairW); Num(sb, "stairRise", GuanxingPlan.StairRise); Num(sb, "stairRun", GuanxingPlan.StairRun); Num(sb, "stairT", GuanxingPlan.StairT);
            Num(sb, "stairX0", GuanxingPlan.StairX0); Num(sb, "stairX1", GuanxingPlan.StairX1); Num(sb, "stairSZ0", GuanxingPlan.StairSZ0); Num(sb, "stairSZ1", GuanxingPlan.StairSZ1); Num(sb, "stairFootX", GuanxingPlan.StairFootX);
            Num(sb, "wellX0", GuanxingPlan.WellX0); Num(sb, "wellX1", GuanxingPlan.WellX1); Num(sb, "wellZ0", GuanxingPlan.WellZ0); Num(sb, "wellZ1", GuanxingPlan.WellZ1);
            sb.Append("\"spawn\":"); V3(sb, GuanxingPlan.Spawn); sb.Append(",\"armillary\":"); V3(sb, GuanxingPlan.Armillary);
            sb.Append("},\n\"stairPaths\":[");
            for (int f = 1; f <= GuanxingPlan.Storeys; f++)
            {
                if (f > 1) sb.Append(','); sb.Append('['); var p = GuanxingPlan.StairPath(f);
                for (int i = 0; i < p.Length; i++) { if (i > 0) sb.Append(','); V3(sb, p[i]); }
                sb.Append(']');
            }
            sb.Append("],\n\"posts\":[");
            var posts = GuanxingPlan.Posts();
            for (int i = 0; i < posts.Count; i++)
            {
                var q = posts[i]; if (i > 0) sb.Append(',');
                sb.Append("{\"role\":").Append(Q(q.R.ToString())).Append(",\"floor\":").Append(q.Floor).Append(",\"x\":").Append(F(q.X)).Append(",\"z\":").Append(F(q.Z)).Append(",\"yaw\":").Append(F(q.Yaw)).Append('}');
            }
            sb.Append("],\n\"parts\":");
            Structures(sb, GuanxingPlan.Build(), GuanxingPlan.PartFloor);
            sb.Append("\n}\n");
            return sb.ToString();
        }

        /// <summary>第五章飞舟「青鸾号」: 部件清单(船体局部坐标) + 船形常数 + 床弩座位与射界 + 桅 + 灵核 + 甲板站位(网页里摆等身人当尺度参照)。</summary>
        public static string RescueShipJson()
        {
            var sb = new StringBuilder(1 << 15);
            sb.Append("{\n\"scene\":\"rescue_ship\",\n\"plan\":{");
            Num(sb, "len", RescueShipPlan.Len); Num(sb, "deckY", RescueShipPlan.DeckY); Num(sb, "deckT", RescueShipPlan.DeckT); Num(sb, "holdY", RescueShipPlan.HoldY);
            Num(sb, "bulH", RescueShipPlan.BulH); Num(sb, "bulT", RescueShipPlan.BulT); Num(sb, "hullT", RescueShipPlan.HullT); Num(sb, "castleY", RescueShipPlan.CastleY); Num(sb, "castleZ", RescueShipPlan.CastleZ);
            Num(sb, "roofT", RescueShipPlan.RoofT); Num(sb, "railH", RescueShipPlan.RailH); Num(sb, "groundY", RescueShipPlan.GroundY);
            Num(sb, "gateZ", RescueShipPlan.GateZ); Num(sb, "gateW", RescueShipPlan.GateW); Num(sb, "doorZ", RescueShipPlan.DoorZ); Num(sb, "doorW", RescueShipPlan.DoorW); Num(sb, "doorTop", RescueShipPlan.DoorTop);
            Num(sb, "platH", RescueShipPlan.PlatH); Num(sb, "bowH", RescueShipPlan.BowH);
            sb.Append("\"stZ\":["); for (int i = 0; i < RescueShipPlan.StZ.Length; i++) { if (i > 0) sb.Append(','); sb.Append(F(RescueShipPlan.StZ[i])); }
            sb.Append("],\"stB\":["); for (int i = 0; i < RescueShipPlan.StB.Length; i++) { if (i > 0) sb.Append(','); sb.Append(F(RescueShipPlan.StB[i])); }
            sb.Append("],\"core\":"); V3(sb, RescueShipPlan.CorePos);
            sb.Append("},\n\"mounts\":[");
            for (int i = 0; i < RescueShipPlan.Mounts.Length; i++)
            {
                var m = RescueShipPlan.Mounts[i]; if (i > 0) sb.Append(',');
                sb.Append("{\"name\":").Append(Q(m.Name)).Append(",\"x\":").Append(F(m.X)).Append(",\"z\":").Append(F(m.Z)).Append(",\"floor\":").Append(F(m.Floor)).Append(",\"face\":").Append(F(m.Face)).Append(",\"arc\":").Append(F(m.Arc)).Append('}');
            }
            sb.Append("],\n\"masts\":[");
            for (int i = 0; i < RescueShipPlan.Masts.Length; i++) { var m = RescueShipPlan.Masts[i]; if (i > 0) sb.Append(','); sb.Append("{\"name\":").Append(Q(m.Name)).Append(",\"z\":").Append(F(m.Z)).Append(",\"top\":").Append(F(m.Top)).Append('}'); }
            sb.Append("],\n\"slots\":[");
            for (int i = 0; i < 26; i++) { if (i > 0) sb.Append(','); V3(sb, SuolongGorge.DeckSlot(i)); }
            sb.Append("],\n\"parts\":");
            Structures(sb, RescueShipPlan.Build(), RescueShipPlan.PartFloor);
            sb.Append("\n}\n");
            return sb.ToString();
        }
    }
}
