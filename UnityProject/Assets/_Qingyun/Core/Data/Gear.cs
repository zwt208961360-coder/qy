using System;
using System.Collections.Generic;
using System.Text;

namespace Qingyun.Core
{
    /// <summary>背包的槽位(上限见 Tuning.SLOTS; Free = 现有规则不计槽位的神通/法宝)。</summary>
    public enum GearSlot { Attack, Defense, Func, Spell, Free }

    /// <summary>背包里的一件法宝/神通: 对应 Loadout 的一个(或一组)字段。说明与数值取 FABAO[Fabao], 不另写文案。</summary>
    public sealed class GearItem
    {
        public string Id, Fabao, Action, Excl;      // Excl: 互斥组(占同一个键/同一个位, 装上一件会卸下组内另一件)
        public GearSlot Slot;
        public bool Stack;                          // 可叠加(飞剑/控水珠): 每件占一个槽位
        public Func<Loadout, int> Get;              // 当前件数(非叠加的 >0 即视为已装)
        public Action<Loadout, int> Set;
        public int Units(Loadout L) { int n = Get(L); return Stack ? n : (n > 0 ? 1 : 0); }
    }

    /// <summary>
    /// 背包与房间座位共用的装备规则(纯 C#)。槽位上限沿用 SLOTS 与原 RoomConfig.ValidateSeat 的计数方式:
    /// 攻击 = 飞剑(含金刚杵)+控水珠 ≤ SLOTS.Sword; 防御 = 随身剑+玉盾+黑煞 ≤ SLOTS.Defense; 神通 = 剑气/幽冥刺 + 聚云 + 破雾/拈花指 + 破雾掌 ≤ SLOTS.Spell;
    /// 身法 = 以身合剑/飘摇 ≤ SLOTS.Func; 心法 ≤ SLOTS.Gongfa。替代关系(飘摇替以身合剑、幽冥刺替剑气、拈花指替破雾、金刚杵替飞剑)按互斥组处理。
    /// 汲血/羽灯/镇心印/狮子吼/金刚定 现有规则不计槽位, 记为 Free。
    /// 装备只决定带了什么, 不改任何数值(数值仍由 Sim.CalcStats/FABAO 决定)。
    /// </summary>
    public static class Gear
    {
        static GearItem B(string id, string fab, GearSlot slot, string act, Func<Loadout, bool> get, Action<Loadout, bool> set, string excl = null)
            => new GearItem { Id = id, Fabao = fab, Slot = slot, Action = act, Excl = excl, Get = L => get(L) ? 1 : 0, Set = (L, n) => set(L, n > 0) };

        /// <summary>全部可装备件(新法宝: 在 Loadout 加字段, FABAO 加表项, 这里加一行)。</summary>
        public static readonly List<GearItem> Items = new List<GearItem>
        {
            new GearItem { Id = "sword", Fabao = "sword", Slot = GearSlot.Attack, Action = "lmb", Excl = "atk1", Stack = true,
                Get = L => L.Pestle ? 0 : L.Swords, Set = (L, n) => { if (n > 0) { L.Swords = n; L.Pestle = false; } else if (!L.Pestle) L.Swords = 0; } },
            new GearItem { Id = "pestle", Fabao = "pestle", Slot = GearSlot.Attack, Action = "lmb", Excl = "atk1",
                Get = L => L.Pestle && L.Swords > 0 ? 1 : 0, Set = (L, n) => { if (n > 0) { L.Pestle = true; L.Swords = 1; } else if (L.Pestle) { L.Pestle = false; L.Swords = 0; } } },
            new GearItem { Id = "orb", Fabao = "orb", Slot = GearSlot.Attack, Action = "lmb", Stack = true, Get = L => L.Orb, Set = (L, n) => L.Orb = n },
            B("guard", "guard", GearSlot.Defense, "rmb", L => L.Guard, (L, v) => L.Guard = v),
            B("jade", "jade", GearSlot.Defense, "jade", L => L.Jade, (L, v) => L.Jade = v),
            B("qi", "qi", GearSlot.Defense, "qishield", L => L.Qi, (L, v) => L.Qi = v),
            B("blink", "blink", GearSlot.Func, "blink", L => L.Blink && !L.Piaoyao, (L, v) => { L.Blink = v; if (v) L.Piaoyao = false; }, "E"),
            B("piaoyao", null, GearSlot.Func, "blink", L => L.Piaoyao, (L, v) => { L.Piaoyao = v; if (v) L.Blink = false; }, "E"),
            B("wave", "wave", GearSlot.Spell, "wave", L => L.Wave && !L.Youming, (L, v) => { L.Wave = v; if (v) L.Youming = false; }, "R"),
            B("youming", null, GearSlot.Spell, "wave", L => L.Youming, (L, v) => { L.Youming = v; if (v) L.Wave = false; }, "R"),
            B("mist", "mist", GearSlot.Spell, "mist", L => L.Mist, (L, v) => L.Mist = v),
            new GearItem { Id = "pofog", Fabao = "pofog", Slot = GearSlot.Spell, Action = "spell1", Excl = "1",
                Get = L => L.Nianhua ? 0 : L.Pofog, Set = (L, n) => { L.Pofog = n; if (n > 0) L.Nianhua = false; } },
            B("nianhua", "nianhua", GearSlot.Spell, "spell1", L => L.Nianhua, (L, v) => { L.Nianhua = v; if (v) L.Pofog = 0; }, "1"),
            B("palm", "palm", GearSlot.Spell, "spell2", L => L.Palm, (L, v) => L.Palm = v),
            B("blood", null, GearSlot.Free, "blood", L => L.Blood, (L, v) => L.Blood = v),
            B("yudeng", null, GearSlot.Free, "yudeng", L => L.Yudeng, (L, v) => { L.Yudeng = v; if (v) L.Nizhong = false; }, "yd"),
            B("seal", null, GearSlot.Free, "seal", L => L.Seal, (L, v) => L.Seal = v),
            B("roar", null, GearSlot.Free, "roar", L => L.Roar, (L, v) => L.Roar = v),
            B("vajra", null, GearSlot.Free, "vajra", L => L.Vajra, (L, v) => L.Vajra = v),
            // 武道(玄岳 / 修罗场, Sim.Wudao.cs; 只有武者的门派默认带)
            B("quan", "quan", GearSlot.Attack, "lmb", L => L.Quan, (L, v) => L.Quan = v),
            B("gang", "gang", GearSlot.Defense, "gang", L => L.Gang, (L, v) => L.Gang = v),
            B("dianxue", "dianxue", GearSlot.Spell, "dianxue", L => L.Dianxue, (L, v) => L.Dianxue = v),
            B("cuigong", "cuigong", GearSlot.Spell, "cuigong", L => L.Cuigong, (L, v) => L.Cuigong = v),
            B("chuangong", "chuangong", GearSlot.Free, "chuangong", L => L.Chuangong, (L, v) => L.Chuangong = v),
            B("ranxue", "ranxue", GearSlot.Free, "ranxue", L => L.Ranxue, (L, v) => L.Ranxue = v),
            // 新法宝(Sim.NewFabao.cs; 门派默认不带, 从 Sects.PoolOf 的「门派可用法宝」装上)
            B("xuefu", "xuefu", GearSlot.Spell, "xuefu", L => L.Xuefu, (L, v) => L.Xuefu = v),
            B("panshu", "panshu", GearSlot.Free, "panshu", L => L.Panshu, (L, v) => L.Panshu = v),      // 只配合幽冥刺, 不单独出手: 不占位
            B("tiyun", "tiyun", GearSlot.Func, "tiyun", L => L.Tiyun, (L, v) => { L.Tiyun = v; if (v) { L.Blink = false; L.Piaoyao = false; } }, "E"),      // 身法位只有 1: 替以身合剑/飘摇
            B("jiangang", "jiangang", GearSlot.Defense, "jiangang", L => L.Jiangang, (L, v) => L.Jiangang = v),
            B("chantui", "chantui", GearSlot.Defense, "chantui", L => L.Chantui, (L, v) => L.Chantui = v),
            B("nizhong", "nizhong", GearSlot.Free, "nizhong", L => L.Nizhong, (L, v) => { L.Nizhong = v; if (v) L.Yudeng = false; }, "yd"),      // 替羽灯
            // 符箓两派(Sim.Fulu.cs): 召兵之符不占位(同羽灯), 符占神通位; 召将与立契互斥(同一个键)
            B("zhaojiang", null, GearSlot.Free, "fulu_summon", L => L.Zhaojiang, (L, v) => { L.Zhaojiang = v; if (v) L.Liqi = false; }, "fl"),
            B("liqi", null, GearSlot.Free, "fulu_summon", L => L.Liqi, (L, v) => { L.Liqi = v; if (v) L.Zhaojiang = false; }, "fl"),
            B("wulei", null, GearSlot.Spell, "fulu_tal", L => L.Wulei, (L, v) => { L.Wulei = v; if (v) L.Gouhun = false; }, "fs"),
            B("gouhun", null, GearSlot.Spell, "fulu_tal", L => L.Gouhun, (L, v) => { L.Gouhun = v; if (v) L.Wulei = false; }, "fs"),
        };

        /// <summary>FABAO 表里没有的件的名字(飘摇/幽冥刺/汲血/羽灯/心灯庙三神通在各自的 Sim.*.cs 里定数值)。</summary>
        static readonly Dictionary<string, string> ExtraNames = new Dictionary<string, string>
        { ["piaoyao"] = "飘摇", ["youming"] = "幽冥刺", ["blood"] = "汲血", ["yudeng"] = "羽灯", ["seal"] = "镇心印", ["roar"] = "狮子吼", ["vajra"] = "金刚定",
          ["zhaojiang"] = "都功印·召将", ["liqi"] = "黄铜瓶·立契", ["wulei"] = "五雷符", ["gouhun"] = "勾魂符" };

        public static GearItem Find(string id) { foreach (var it in Items) if (it.Id == id) return it; return null; }
        public static string Name(GearItem it, Tuning T)
            => it.Fabao != null && T.FABAO.TryGetValue(it.Fabao, out var f) ? f.Name : ExtraNames.TryGetValue(it.Id, out var n) ? n : it.Id;
        public static string SlotName(GearSlot s) => s == GearSlot.Attack ? "攻击" : s == GearSlot.Defense ? "防御" : s == GearSlot.Func ? "身法" : s == GearSlot.Spell ? "神通" : "神通·不占位";
        public static int Cap(Tuning T, GearSlot s) => s == GearSlot.Attack ? T.SLOTS.Sword : s == GearSlot.Defense ? T.SLOTS.Defense : s == GearSlot.Func ? T.SLOTS.Func : s == GearSlot.Spell ? T.SLOTS.Spell : int.MaxValue;
        public static int Use(Loadout L, GearSlot s) { int n = 0; foreach (var it in Items) if (it.Slot == s) n += it.Units(L); return n; }

        /// <summary>槽位校验(房间座位 RoomConfig.ValidateSeat 与背包共用)。</summary>
        public static void SlotErrors(Loadout L, int gongfaCount, Tuning T, List<string> errors, string who = "")
        {
            string p = who.Length > 0 ? who + ": " : "";
            if (L.Swords < 0 || L.Orb < 0 || L.Pofog < 0 || L.Pofog > 2) errors.Add(p + "法宝数量非法");
            if (Use(L, GearSlot.Attack) > T.SLOTS.Sword) errors.Add(p + "攻击法宝(飞剑+控水珠)超过 " + T.SLOTS.Sword);
            if (Use(L, GearSlot.Defense) > T.SLOTS.Defense) errors.Add(p + "防御法宝超过 " + T.SLOTS.Defense);
            if (Use(L, GearSlot.Spell) > T.SLOTS.Spell) errors.Add(p + "神通超过 " + T.SLOTS.Spell);
            if (Use(L, GearSlot.Func) > T.SLOTS.Func) errors.Add(p + "身法超过 " + T.SLOTS.Func);
            if (gongfaCount > T.SLOTS.Gongfa) errors.Add(p + "功法超过 " + T.SLOTS.Gongfa);
        }

        /// <summary>什么都不带(注意 new Loadout() 默认带飞剑×3/随身剑/玉盾/以身合剑/剑气)。</summary>
        public static Loadout Empty() { var L = new Loadout(); foreach (var it in Items) it.Set(L, 0); L.Swords = 0; L.Pestle = false; return L; }

        /// <summary>拥有的件: 件 id → 件数。用字典而不是 Loadout, 因为互斥的两件(如飞剑与金刚杵)可以同时拥有。</summary>
        public static Dictionary<string, int> Owned(params Loadout[] ls)
        {
            var r = new Dictionary<string, int>();
            foreach (var L in ls) if (L != null) foreach (var it in Items) { int n = it.Get(L); if (n > 0) r[it.Id] = Math.Max(n, Have(r, it.Id)); }
            foreach (var L in ls) if (L != null && L.Pool != null) foreach (var it in Items) { int n = it.Get(Sects.PoolOf(L.Pool)); if (n > 0) r[it.Id] = Math.Max(n, Have(r, it.Id)); }      // 门派可用法宝(新法宝): 同门派都算已有
            return r;
        }
        public static int Have(Dictionary<string, int> owned, string id) => owned != null && owned.TryGetValue(id, out var n) ? n : 0;

        /// <summary>把想要的配置限制在拥有的范围内(没有的件去掉, 叠加件不超过拥有数)。</summary>
        public static Loadout Restrict(Loadout want, Dictionary<string, int> owned)
        {
            var r = Empty();
            foreach (var it in Items) { int n = Math.Min(it.Get(want), Have(owned, it.Id)); if (n > 0 && (it.Excl == null || !ExclTaken(r, it))) it.Set(r, n); }
            return r;
        }

        static bool ExclTaken(Loadout L, GearItem it) { foreach (var o in Items) if (o != it && o.Excl == it.Excl && o.Get(L) > 0) return true; return false; }

        /// <summary>装上一件(叠加件 +1)。同组互斥件会被换下; 超过槽位上限返回 null 并给出原因。</summary>
        public static Loadout TryEquip(Loadout cur, Dictionary<string, int> owned, string id, Tuning T, out string err)
        {
            err = null; var it = Find(id); if (it == null) { err = "未知法宝 " + id; return null; }
            int have = Have(owned, id), now = it.Get(cur);
            if (have <= 0) { err = "尚未拥有"; return null; }
            if (it.Stack ? now >= have : now > 0) { err = "已全部装备"; return null; }
            var t = cur.Clone();
            if (it.Excl != null) foreach (var o in Items) if (o != it && o.Excl == it.Excl && o.Get(t) > 0) o.Set(t, 0);
            it.Set(t, it.Stack ? now + 1 : have);
            if (Use(t, it.Slot) > Cap(T, it.Slot)) { err = SlotName(it.Slot) + "槽已满(上限 " + Cap(T, it.Slot) + "), 先卸下一件"; return null; }
            var e = new List<string>(); SlotErrors(t, 0, T, e); if (e.Count > 0) { err = e[0]; return null; }
            return t;
        }

        /// <summary>卸下一件(叠加件 -1)。</summary>
        public static Loadout Unequip(Loadout cur, string id)
        {
            var it = Find(id); var t = cur.Clone(); if (it == null) return t;
            int n = it.Get(t); it.Set(t, it.Stack ? Math.Max(0, n - 1) : 0); return t;
        }

        /// <summary>存档字符串: "sword=3;guard=1;...|gf=juyun,duanti"(gf 列的是卸下的心法, 新学的心法默认装上)。</summary>
        public static string Serialize(Loadout L, IEnumerable<string> offGongfa)
        {
            var sb = new StringBuilder();
            foreach (var it in Items) { if (sb.Length > 0) sb.Append(';'); sb.Append(it.Id).Append('=').Append(it.Get(L)); }
            sb.Append("|gf="); if (offGongfa != null) sb.Append(string.Join(",", offGongfa));
            return sb.ToString();
        }

        public static Loadout Parse(string s, List<string> offGongfa)
        {
            if (string.IsNullOrEmpty(s)) return null;
            try
            {
                var parts = s.Split('|'); var L = Empty();
                foreach (var kv in parts[0].Split(';'))
                {
                    int e = kv.IndexOf('='); if (e <= 0) continue; var it = Find(kv.Substring(0, e)); if (it == null) continue;
                    int n = int.Parse(kv.Substring(e + 1)); if (n > 0 && (it.Excl == null || !ExclTaken(L, it))) it.Set(L, n);
                }
                if (offGongfa != null && parts.Length > 1 && parts[1].StartsWith("gf="))
                    foreach (var g in parts[1].Substring(3).Split(',')) if (g.Length > 0) offGongfa.Add(g);
                return L;
            }
            catch (FormatException) { return null; }
        }
    }
}
