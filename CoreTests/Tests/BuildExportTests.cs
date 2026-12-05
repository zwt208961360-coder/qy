using System;
using System.IO;
using System.Linq;
using Qingyun.Core;
using Xunit;

namespace Qingyun.Core.Tests
{
    /// <summary>
    /// 建筑流水线的导出器(Docs/BUILD_KIT.md 第 2 步): Core 部件清单 → Tools/WebLab/data/*.json。
    ///   重新导出: QY_EXPORT=1 bash qydotnet.sh test --no-build --filter "FullyQualifiedName~BuildExport"
    /// 平时(不带 QY_EXPORT)只校验: 仓库里的 JSON 与当前 Core 一致 —— 改了部件清单忘了重新导出, 这条测试会红。
    /// </summary>
    public class BuildExportTests
    {
        static string Norm(string s) => s.Replace("\r\n", "\n").TrimEnd();

        static void Check(string file, string json)
        {
            string dir = Path.Combine(H.Root(), "Tools", "WebLab", "data"), path = Path.Combine(dir, file);
            if (Environment.GetEnvironmentVariable("QY_EXPORT") == "1") { Directory.CreateDirectory(dir); File.WriteAllText(path, json.Replace("\r\n", "\n")); }
            Assert.True(File.Exists(path), path + " 不存在: 先用 QY_EXPORT=1 导出");
            Assert.True(Norm(File.ReadAllText(path)) == Norm(json), file + " 过期了(Core 的部件清单改过): 用 QY_EXPORT=1 重新导出, 再同步网页与 Unity 的建模");
        }

        [Fact]
        public void Guanxing_json_is_up_to_date() => Check("guanxing.json", BuildExport.GuanxingJson());

        [Fact]
        public void Rescue_ship_json_is_up_to_date() => Check("rescue_ship.json", BuildExport.RescueShipJson());

        [Fact]
        public void Rescue_ship_export_lists_every_part_once()
        {
            var json = BuildExport.RescueShipJson(); var L = RescueShipPlan.Build();
            foreach (var s in L) Assert.Contains("{\"id\":" + s.Id + ",", json);
            Assert.Equal(L.Count, json.Split(new[] { "{\"id\":" }, StringSplitOptions.None).Length - 1);
            Assert.All(L, s => Assert.InRange(RescueShipPlan.PartFloor(s), 0, 2));
            Assert.Equal(2, RescueShipPlan.PartFloor(L.First(s => s.Name == "床弩·艉楼")));
        }

        [Fact]
        public void Guanxing_export_lists_every_part_once_with_its_boxes()
        {
            var json = BuildExport.GuanxingJson(); var L = GuanxingPlan.Build();
            foreach (var s in L) Assert.Contains("{\"id\":" + s.Id + ",", json);
            Assert.Equal(L.Count, json.Split(new[] { "{\"id\":" }, StringSplitOptions.None).Length - 1);
            Assert.Equal(4, L.Count(s => s.Kind == StructureKind.Stairs));
            Assert.All(L, s => Assert.InRange(GuanxingPlan.PartFloor(s), 0, 5));
            Assert.Equal(5, GuanxingPlan.PartFloor(L.First(s => s.Name == "浑天仪")));
            Assert.Equal(2, GuanxingPlan.PartFloor(L.First(s => s.Name == "楼板1")));
        }
    }
}
