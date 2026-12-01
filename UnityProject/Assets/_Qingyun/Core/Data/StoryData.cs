using System;
using System.Collections.Generic;
using Newtonsoft.Json.Linq;

namespace Qingyun.Core
{
    /// <summary>一句台词 [说话人, 台词]; 说话人为空串 = 旁白。</summary>
    public sealed class DialogueLine
    {
        public string Who, Text;
        public DialogueLine(string who, string text) { Who = who ?? ""; Text = text ?? ""; }
        public string VoiceHash => Voice.Hash(Who, Text);
        public override string ToString() => Who + "：" + Text;
    }

    /// <summary>
    /// 配音文件名哈希: FNV-1a 32 位, 输入为 UTF-16 编码单元序列的 "说话人|台词"(与 voice.js 的 hash、tools/gen_voice.py 的 fnv 一致),
    /// 输出 8 位小写十六进制; 文件为 StreamingAssets/Audio/&lt;hash&gt;.mp3。
    /// </summary>
    public static class Voice
    {
        public static string Hash(string who, string text) => Hash((who ?? "") + "|" + text);

        public static string Hash(string s)
        {
            unchecked
            {
                uint h = 0x811c9dc5;
                for (int i = 0; i < s.Length; i++) { h ^= s[i]; h *= 0x01000193; }
                return h.ToString("x8");
            }
        }
        public static string FileName(string who, string text) => Hash(who, text) + ".mp3";
    }

    /// <summary>story1_lines.json / story2_lines.json: 若干对白段(section → 台词数组) + barks(战斗喊话: key → 台词数组)。</summary>
    public sealed class StoryLines
    {
        public readonly Dictionary<string, List<DialogueLine>> Sections = new Dictionary<string, List<DialogueLine>>();
        public readonly Dictionary<string, List<DialogueLine>> Barks = new Dictionary<string, List<DialogueLine>>();

        public List<DialogueLine> Section(string name) => Sections.TryGetValue(name, out var l) ? l : new List<DialogueLine>();
        public List<DialogueLine> Bark(string key) => Barks.TryGetValue(key, out var l) ? l : null;

        /// <summary>所有台词(段落 + 喊话), 用于配音校验</summary>
        public IEnumerable<DialogueLine> AllLines()
        {
            foreach (var kv in Sections) foreach (var l in kv.Value) yield return l;
            foreach (var kv in Barks) foreach (var l in kv.Value) yield return l;
        }

        public static StoryLines Parse(string json)
        {
            var r = new StoryLines(); var root = JObject.Parse(json);
            foreach (var p in root.Properties())
            {
                if (p.Name == "barks" && p.Value is JObject bo) { foreach (var b in bo.Properties()) r.Barks[b.Name] = Lines(b.Value); }
                else if (p.Value is JArray) r.Sections[p.Name] = Lines(p.Value);
            }
            return r;
        }

        public static List<DialogueLine> Lines(JToken arr)
        {
            var list = new List<DialogueLine>();
            if (arr is JArray a) foreach (var t in a) if (t is JArray pair && pair.Count >= 2) list.Add(new DialogueLine((string)pair[0], (string)pair[1]));
            return list;
        }
    }

    /// <summary>对话条目(npcs.json 的 talk[]): 第一个满足 if 条件且未说过的条目被选中, 说完后设置 set 里的旗标。</summary>
    public sealed class TalkEntry
    {
        public string Id; public List<string> If = new List<string>(); public List<DialogueLine> Lines = new List<DialogueLine>(); public List<string> Set = new List<string>();
    }

    public sealed class NpcDef
    {
        public string Id, Name; public int Spot;
        public Dictionary<string, JToken> Look = new Dictionary<string, JToken>();
        public List<TalkEntry> Talk = new List<TalkEntry>();
        public List<DialogueLine> After = new List<DialogueLine>();
        public DialogueLine Bark;

        public int LookInt(string k, int d = 0) => Look.TryGetValue(k, out var v) && v.Type == JTokenType.Integer ? (int)v : d;
        public float LookFloat(string k, float d = 0) => Look.TryGetValue(k, out var v) && (v.Type == JTokenType.Float || v.Type == JTokenType.Integer) ? (float)v : d;
        public bool LookBool(string k) => Look.TryGetValue(k, out var v) && v.Type == JTokenType.Boolean && (bool)v;
        public string LookStr(string k) => Look.TryGetValue(k, out var v) && v.Type == JTokenType.String ? (string)v : null;
    }

    public sealed class LocationDef
    {
        public string Key, Title; public DialogueLine EnterBark; public List<NpcDef> Npcs = new List<NpcDef>();
    }

    /// <summary>npcs.json: 地点 → NPC → 对话链, 以及剧情台词 lin_shuang_call / elder_after_exam / ch2_epilogue。</summary>
    public sealed class NpcDatabase
    {
        public readonly Dictionary<string, LocationDef> Locations = new Dictionary<string, LocationDef>();
        public readonly Dictionary<string, List<DialogueLine>> Scripts = new Dictionary<string, List<DialogueLine>>();

        public List<DialogueLine> Script(string key) => Scripts.TryGetValue(key, out var l) && l.Count > 0 ? l : (Fallback.TryGetValue(key, out var f) ? f : new List<DialogueLine>());

        /// <summary>journey.js 的内置对白后备(npcs.json 缺项时使用)</summary>
        public static readonly Dictionary<string, List<DialogueLine>> Fallback = new Dictionary<string, List<DialogueLine>>
        {
            ["elder_after_exam"] = new List<DialogueLine> { new DialogueLine("沈长老", "陆沉，你这一手剑，比前几日稳了。"), new DialogueLine("沈长老", "内门名额已定。不过宗门里还有些事，你先去问剑台找林霜师姐，她等你有一阵了。"), new DialogueLine("陆沉", "弟子这就去。") },
            ["lin_shuang_call"] = new List<DialogueLine> { new DialogueLine("林霜", "来了？云海那边出了点事，邪修混在渡口的云雾里。随我走一趟。"), new DialogueLine("陆沉", "弟子领命。") },
            ["ch2_epilogue"] = new List<DialogueLine> { new DialogueLine("林霜", "今日多亏有你。回山再说。") },
            ["town_epilogue"] = new List<DialogueLine> { new DialogueLine("试剑执事", "你救下了城中幸存者。邪修背后还有主使，此事尚未了结。") },
        };

        public IEnumerable<DialogueLine> AllLines()
        {
            foreach (var L in Locations.Values)
            {
                if (L.EnterBark != null) yield return L.EnterBark;
                foreach (var n in L.Npcs)
                {
                    foreach (var t in n.Talk) foreach (var l in t.Lines) yield return l;
                    foreach (var l in n.After) yield return l;
                    if (n.Bark != null) yield return n.Bark;
                }
            }
            foreach (var kv in Scripts) foreach (var l in kv.Value) yield return l;
        }

        public static NpcDatabase Parse(string json)
        {
            var db = new NpcDatabase(); var root = JObject.Parse(json);
            if (root["locations"] is JObject locs)
                foreach (var lp in locs.Properties())
                {
                    var lo = (JObject)lp.Value; var L = new LocationDef { Key = lp.Name, Title = (string)lo["title"] };
                    if (lo["enter_bark"] is JArray eb && eb.Count >= 2) L.EnterBark = new DialogueLine((string)eb[0], (string)eb[1]);
                    if (lo["npcs"] is JArray npcs)
                        foreach (JObject no in npcs)
                        {
                            var n = new NpcDef { Id = (string)no["id"], Name = (string)no["name"], Spot = no["spot"] != null ? (int)no["spot"] : 0 };
                            if (no["look"] is JObject look) foreach (var p in look.Properties()) n.Look[p.Name] = p.Value;
                            if (no["talk"] is JArray talk)
                                foreach (JObject to in talk)
                                {
                                    var t = new TalkEntry { Id = (string)to["id"], Lines = StoryLines.Lines(to["lines"]) };
                                    var cond = to["if"];
                                    if (cond is JArray ca) foreach (var c in ca) t.If.Add((string)c); else if (cond != null && cond.Type == JTokenType.String) t.If.Add((string)cond);
                                    var set = to["set"];
                                    if (set is JArray sa) foreach (var s in sa) t.Set.Add((string)s); else if (set != null && set.Type == JTokenType.String) t.Set.Add((string)set);
                                    n.Talk.Add(t);
                                }
                            n.After = StoryLines.Lines(no["after"]);
                            if (no["bark"] is JArray bk && bk.Count >= 2) n.Bark = new DialogueLine((string)bk[0], (string)bk[1]);
                            L.Npcs.Add(n);
                        }
                    db.Locations[lp.Name] = L;
                }
            foreach (var key in new[] { "lin_shuang_call", "elder_after_exam", "ch2_epilogue", "town_epilogue" })
                if (root[key] is JArray) db.Scripts[key] = StoryLines.Lines(root[key]);
            return db;
        }
    }
}
