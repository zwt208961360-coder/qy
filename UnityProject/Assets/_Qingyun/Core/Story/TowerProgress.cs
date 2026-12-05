using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Qingyun.Core
{
    /// <summary>
    /// 试剑塔进度(与旅程存档分开, 由 Game 层存进 PlayerPrefs 的 SaveKey): 最高通关层数、每层最快通关秒数(不分门派)、
    /// 每个门派各自的最高层数(塔门选门派时显示)。见 Docs/SETTINGS_试剑塔.md。
    /// </summary>
    public sealed class TowerProgress
    {
        public const string SaveKey = "qy_tower_v1";
        /// <summary>已通关的最高层(0 = 一层未过)。只用于显示「已通关」, 不再当门槛。</summary>
        public int Highest;
        public readonly Dictionary<int, float> Best = new Dictionary<int, float>();
        public readonly Dictionary<string, int> SectHighest = new Dictionary<string, int>();

        /// <summary>所有关卡默认全开放: 十二层任一层都可直接挑战, 不需先过前一层。</summary>
        public bool Unlocked(int floor) => floor >= 1 && floor <= Sim.TowerFloorCount;
        /// <summary>第 n 层是否通关过(按每层最快记录, 跳层打的也算)。</summary>
        public bool ClearedFloor(int floor) => Best.ContainsKey(floor);
        public float BestOf(int floor) => Best.TryGetValue(floor, out var t) ? t : -1;
        public int SectBest(string sect) => sect != null && SectHighest.TryGetValue(sect, out var n) ? n : 0;

        /// <summary>记一次通关; 返回 true = 刷新了该层最快时间。</summary>
        public bool Clear(int floor, float seconds, string sect)
        {
            if (floor < 1 || floor > Sim.TowerFloorCount) return false;
            Highest = Math.Max(Highest, floor);
            if (!string.IsNullOrEmpty(sect)) SectHighest[sect] = Math.Max(SectBest(sect), floor);
            float old = BestOf(floor); if (old >= 0 && old <= seconds) return false;
            Best[floor] = seconds; return true;
        }

        public string Save()
        {
            var o = new JObject { ["v"] = 1, ["hi"] = Highest, ["best"] = new JObject(), ["sect"] = new JObject() };
            foreach (var kv in Best) ((JObject)o["best"])[kv.Key.ToString()] = Math.Round(kv.Value, 2);
            foreach (var kv in SectHighest) ((JObject)o["sect"])[kv.Key] = kv.Value;
            return o.ToString(Newtonsoft.Json.Formatting.None);
        }

        /// <summary>读进度; 空串或损坏返回全新进度(不抛异常)。</summary>
        public static TowerProgress Load(string json)
        {
            var p = new TowerProgress();
            if (string.IsNullOrEmpty(json)) return p;
            try
            {
                var o = JObject.Parse(json); if (o["v"] == null || (int)o["v"] != 1) return p;
                p.Highest = Math.Max(0, Math.Min(Sim.TowerFloorCount, (int)(o["hi"] ?? 0)));
                if (o["best"] is JObject b) foreach (var pr in b.Properties()) if (int.TryParse(pr.Name, out int f)) p.Best[f] = (float)pr.Value;
                if (o["sect"] is JObject s) foreach (var pr in s.Properties()) p.SectHighest[pr.Name] = (int)pr.Value;
            }
            catch (Exception) { return new TowerProgress(); }
            return p;
        }
    }
}
