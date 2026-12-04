using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Qingyun.Core
{
    /// <summary>NPC 对话选择结果。Trigger=true 表示说完要触发第二章(林霜召唤)。</summary>
    public sealed class TalkPick { public List<DialogueLine> Lines; public bool Trigger; }

    /// <summary>
    /// 开放世界流程状态(journey.js 的 J): 阶段 / 当前地点 / 已游历 / 旗标, 以及存档 qy_journey_v3。
    /// 状态机: menu → exam(第一章) → elder(对白) → map(2D 宗门地图) → town(3D 地点) → ch2 → epilogue → map
    /// </summary>
    public sealed class JourneyState
    {
        public const string SaveKey = "qy_journey_v3";
        public static readonly string[] Order = { "plaza", "hall", "quiet", "herb", "duel", "dock" };
        public static readonly Dictionary<string, string> SiteNames = new Dictionary<string, string>
        { ["plaza"] = "山门广场", ["hall"] = "传功殿", ["quiet"] = "静心院", ["herb"] = "灵药圃", ["duel"] = "问剑台", ["dock"] = "云海渡口" };

        public bool Active; public string Stage = "menu", Site = "plaza"; public bool Busy;
        public int Day = 1;
        public List<string> Manuals = new List<string>();
        public Dictionary<string, int> GongfaLevels = new Dictionary<string, int>();
        public Dictionary<string, int> TimedEvents = new Dictionary<string, int>();
        public Dictionary<string, bool> Visited = new Dictionary<string, bool>();
        /// <summary>旗标: 值为 1/true 才算置位(与网页 truthy 语义一致)</summary>
        public Dictionary<string, JToken> Flags = new Dictionary<string, JToken>();
        public NpcDatabase Npcs;

        public JourneyState(NpcDatabase npcs = null) { Npcs = npcs ?? new NpcDatabase(); }

        public bool Flag(string key) { if (!Flags.TryGetValue(key, out var v) || v == null) return false; switch (v.Type) { case JTokenType.Boolean: return (bool)v; case JTokenType.Integer: return (long)v != 0; case JTokenType.Float: return (double)v != 0; case JTokenType.String: return ((string)v).Length > 0; default: return false; } }
        public void SetFlag(string key) => Flags[key] = new JValue(1);
        public void SetFlagTrue(string key) => Flags[key] = new JValue(true);

        public bool HasManual(string id) => Manuals.Contains(id);
        public bool HasLearned(string id) => GongfaLevels.ContainsKey(id);
        public int LevelOf(string id) => GongfaLevels.TryGetValue(id, out var lv) ? lv : 0;
        public void AddManual(string id) { if (!HasManual(id) && !HasLearned(id)) Manuals.Add(id); }
        public void ScheduleEvent(string id, int daysFromNow) { TimedEvents[id] = Day + Math.Max(1, daysFromNow); }
        public void AdvanceDays(int days)
        {
            Day += Math.Max(0, days);
            var due = new List<string>(); foreach (var e in TimedEvents) if (e.Value <= Day) due.Add(e.Key);
            foreach (var id in due) { TimedEvents.Remove(id); SetFlagTrue(id + "_ready"); }
        }

        /// <summary>
        /// 条件: null/"" 恒真; 数组=全部满足; "flag"=旗标已置位; "!flag"=旗标未置位。
        /// </summary>
        public bool CondOK(IList<string> conds)
        {
            if (conds == null) return true;
            foreach (var c in conds)
            {
                if (string.IsNullOrEmpty(c)) continue;
                if (c[0] == '!') { if (Flag(c.Substring(1))) return false; }
                else if (!Flag(c)) return false;
            }
            return true;
        }

        /// <summary>
        /// 选择 NPC 本次对话: 林霜(lin_shuang)在第二章未完成时恒为召唤(trigger);
        /// 否则取 talk 列表中第一个"未说过(told_NPC_ID) 且 if 条件满足"的条目, 标记已说并设置 set 旗标;
        /// 全部说完则返回 after(缺省 "……")。
        /// </summary>
        public TalkPick PickTalk(NpcDef nd)
        {
            if (nd.Id == "lin_shuang" && !Flag("ch2_done"))
            {
                if (!Flag("lin_invitation_ready")) return new TalkPick { Lines = new List<DialogueLine> { new DialogueLine("林霜", "掌门的调令还没下来。过几日再来问剑台找我。") } };
                return new TalkPick { Lines = Npcs.Script("lin_shuang_call"), Trigger = true };
            }
            foreach (var t in nd.Talk)
            {
                string key = "told_" + nd.Id + "_" + t.Id;
                if (Flag(key) || !CondOK(t.If)) continue;
                SetFlag(key); foreach (var s in t.Set) SetFlag(s);
                return new TalkPick { Lines = t.Lines };
            }
            return new TalkPick { Lines = nd.After != null && nd.After.Count > 0 ? nd.After : new List<DialogueLine> { new DialogueLine(nd.Name, "……") } };
        }

        public string QuestLine()
        {
            if (Stage == "await_deacon") return "找试剑执事报名选拔。";
            if (!Flag("exam_done")) return "";
            if (!Flag("ch2_done")) return Flag("lin_invitation_ready") ? (Site == "duel" && Stage == "town" ? "与林霜师姐交谈。" : "去问剑台，寻林霜师姐。") : "在宗门修行，待调令送到（第" + (TimedEvents.TryGetValue("lin_invitation", out var d) ? d : Day + 1) + "日）。";
            if (!Flag("jindan_breakthrough")) return "闭关冲击结丹：第" + (TimedEvents.TryGetValue("jindan_breakthrough", out var j) ? j : Day + 30) + "日。";
            if (!Flag("town_story_done")) return "回山门广场找试剑执事。";
            if (!Flag("hunt_done")) return "回山门广场找试剑执事，领断云谷的差事。";
            if (!Flag("rescue_done")) return "皇城告急。回山门广场找试剑执事。";      // 第五章 驰援(GameApp.Rescue.cs)
            if (!Flag("guanxing_done")) return "观星楼失陷。回山门广场找试剑执事。";      // 第六章 酣战(GameApp.Guanxing.cs)
            return "皇城之围未解，静候宗门调遣。";
        }
        public int VisitedCount() { int n = 0; foreach (var k in Order) if (Visited.TryGetValue(k, out var v) && v) n++; return n; }

        // ---- 流程钩子 ----
        public void NewGame() { Active = true; Stage = "exam"; Site = "plaza"; Visited = new Dictionary<string, bool>(); Flags = new Dictionary<string, JToken>(); Busy = false; Day = 1; Manuals = new List<string>(); GongfaLevels = new Dictionary<string, int> { ["qingyun"] = 1 }; TimedEvents = new Dictionary<string, int>(); }
        /// <summary>第一章打完: stage=elder, exam_done</summary>
        public List<DialogueLine> OnExamEnd() { Stage = "elder"; SetFlagTrue("exam_done"); AddManual("guanwei"); ScheduleEvent("lin_invitation", 1); return Npcs.Script("elder_after_exam"); }
        /// <summary>第二章打完: stage=epilogue, ch2_done</summary>
        public List<DialogueLine> OnCh2End() { Stage = "epilogue"; SetFlagTrue("ch2_done"); AddManual("juyun"); ScheduleEvent("jindan_breakthrough", 30); return Npcs.Script("ch2_epilogue"); }
        public List<DialogueLine> OnCh3End() { Stage = "epilogue"; SetFlagTrue("town_story_done"); return Npcs.Script("town_epilogue"); }
        /// <summary>第四章(断云谷围猎撼山兕)结束: hunt_done。</summary>
        public void OnCh4End() { Stage = "epilogue"; SetFlagTrue("hunt_done"); }
        /// <summary>第五章(驰援 · 锁龙涧破阵)结束: rescue_done。</summary>
        public void OnCh5End() { Stage = "epilogue"; SetFlagTrue("rescue_done"); }
        /// <summary>林霜召唤说完: lin_called, stage=ch2</summary>
        public void OnLinCalled() { SetFlagTrue("lin_called"); Stage = "ch2"; }
        /// <summary>第二章失败时是否追加「回宗门地图」: 已过第一章且打的是云海群战</summary>
        public bool CanReturnToMapOnDefeat(string fightKind) => Flag("exam_done") && fightKind == "cloudgroup";

        // ---- 存档: v3 兼容扩展: 日历/秘籍/已学层数/定时事件 ----
        public string Save(Actor player)
        {
            if (!Active) return null;
            var o = new JObject
            {
                ["v"] = 3, ["stage"] = Stage, ["site"] = Site,
                ["visited"] = new JObject(), ["flags"] = new JObject(),
                ["pg"] = new JArray(), ["pr"] = player.Realm, ["ps"] = player.Stage,
                ["day"] = Day, ["manuals"] = new JArray(Manuals), ["levels"] = new JObject(), ["events"] = new JObject(),
            };
            foreach (var kv in Visited) ((JObject)o["visited"])[kv.Key] = kv.Value;
            foreach (var kv in Flags) ((JObject)o["flags"])[kv.Key] = kv.Value.DeepClone();
            foreach (var g in player.Gongfa) ((JArray)o["pg"]).Add(new JArray(g.Id, g.Lv));
            foreach (var kv in GongfaLevels) ((JObject)o["levels"])[kv.Key] = kv.Value;
            foreach (var kv in TimedEvents) ((JObject)o["events"])[kv.Key] = kv.Value;
            return o.ToString(Newtonsoft.Json.Formatting.None);
        }

        public sealed class SaveData { public int V, Day; public string Stage, Site; public Dictionary<string, bool> Visited; public Dictionary<string, JToken> Flags; public List<GongfaLv> Gongfa; public List<string> Manuals; public Dictionary<string, int> Levels, Events; public int Realm, PStage; }

        /// <summary>读存档; 版本不为 3 或损坏返回 null(同 readSave)。缺省功法 青云2+观微1, 境界缺省筑基初期。</summary>
        public static SaveData ReadSave(string json)
        {
            try
            {
                if (string.IsNullOrEmpty(json)) return null;
                var o = JObject.Parse(json); if (o["v"] == null || (int)o["v"] != 3) return null;
                var s = new SaveData { V = 3, Stage = (string)o["stage"], Site = (string)o["site"] ?? "plaza", Visited = new Dictionary<string, bool>(), Flags = new Dictionary<string, JToken>(), Gongfa = new List<GongfaLv>(), Manuals = new List<string>(), Levels = new Dictionary<string, int>(), Events = new Dictionary<string, int>(), Day = o["day"] != null ? (int)o["day"] : 1 };
                if (o["visited"] is JObject vo) foreach (var p in vo.Properties()) s.Visited[p.Name] = p.Value.Type == JTokenType.Boolean ? (bool)p.Value : true;
                if (o["flags"] is JObject fo) foreach (var p in fo.Properties()) s.Flags[p.Name] = p.Value.DeepClone();
                if (o["pg"] is JArray pg) foreach (JArray g in pg) s.Gongfa.Add(new GongfaLv((string)g[0], (int)g[1]));
                else { s.Gongfa.Add(new GongfaLv("qingyun", 2)); s.Gongfa.Add(new GongfaLv("guanwei", 1)); }
                if (o["manuals"] is JArray ma) foreach (var m in ma) s.Manuals.Add((string)m);
                if (o["levels"] is JObject le) foreach (var p in le.Properties()) s.Levels[p.Name] = (int)p.Value;
                else foreach (var g in s.Gongfa) if (g.Lv > 0) s.Levels[g.Id] = g.Lv;
                if (o["events"] is JObject ev) foreach (var p in ev.Properties()) s.Events[p.Name] = (int)p.Value;
                s.Realm = o["pr"] != null ? (int)o["pr"] : Tuning.R_JIDI; s.PStage = o["ps"] != null ? (int)o["ps"] : 0;
                return s;
            }
            catch (Exception) { return null; }
        }

        /// <summary>继续游戏: 载入存档到流程状态, 并把功法/境界写回玩家(调用方随后需 ApplyRealm)。stage 固定回到 map。</summary>
        public bool Continue(string json, Actor player)
        {
            var s = ReadSave(json); if (s == null) return false;
            Active = true; Stage = "map"; Site = s.Site; Visited = s.Visited; Flags = s.Flags; Busy = false; Day = Math.Max(1, s.Day); Manuals = s.Manuals; GongfaLevels = s.Levels; TimedEvents = s.Events;
            if (Flag("exam_done") && !Flag("ch2_done") && !Flag("lin_invitation_ready") && !TimedEvents.ContainsKey("lin_invitation")) ScheduleEvent("lin_invitation", 1);
            if (Flag("ch2_done") && !Flag("jindan_breakthrough") && s.Realm >= 2) SetFlagTrue("jindan_breakthrough");
            else if (Flag("ch2_done") && !Flag("jindan_breakthrough") && !Flag("jindan_breakthrough_ready") && !TimedEvents.ContainsKey("jindan_breakthrough")) ScheduleEvent("jindan_breakthrough", 30);
            if (!Flag("exam_started")) Stage = "await_deacon";
            player.Gongfa = new List<GongfaLv>(s.Gongfa); player.Realm = s.Realm; player.Stage = s.PStage;
            return true;
        }
    }
}
