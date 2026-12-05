using System;
using System.Collections.Generic;
using System.Text;

namespace Qingyun.Net.Wire
{
    public enum SlotKind : byte { Attack = 0, Defense = 1, Func = 2, Spell = 3 }

    public sealed class ItemDef
    {
        public string Key;        // matches Core Loadout / web FABAO key
        public string Name;
        public SlotKind Slot;
        public int MinRealm;
        public ItemDef(string key, string name, SlotKind slot, int minRealm) { Key = key; Name = name; Slot = slot; MinRealm = minRealm; }
    }

    /// <summary>
    /// Static catalog mirroring web game.js REALMS / STAGES / GONGFA / SLOTS (and Core Tuning).
    /// The Game layer may replace the stat computation through StatPreview.Override (use Core's real calcStats).
    /// </summary>
    public static class Catalog
    {
        // ---- slots (= Core Tuning.SLOTS) ----
        public static int SlotSword = 3, SlotDefense = 2, SlotFunc = 1, SlotSpell = 4, SlotGongfa = 4;

        public static readonly string[] RealmNames = { "凡人", "筑基", "结丹", "元婴", "阳神" };
        public static readonly string[] StageNames = { "初期", "中期", "后期", "圆满" };
        public static readonly float[] StageK = { 1f, 1.04f, 1.08f, 1.12f };
        public static readonly float[] RealmHp = { 30f, 60f, 180f, 540f, 1620f };
        public static readonly float[] RealmLing = { 12f, 100f, 200f, 400f, 800f };
        public static readonly float[] RealmQi = { 6f, 30f, 90f, 270f, 810f };
        public static readonly float[] RealmSpd = { .7f, 1f, 1.5f, 2.2f, 3.2f };
        public static readonly bool[] RealmFly = { false, true, true, true, true };

        public static string RealmLabel(int realm, int stage)
        {
            if (realm <= 0) return RealmNames[0];
            if (realm >= RealmNames.Length) realm = RealmNames.Length - 1;
            if (stage < 0) stage = 0;
            if (stage >= StageNames.Length) stage = StageNames.Length - 1;
            return RealmNames[realm] + StageNames[stage];
        }

        // ---- 法宝 ----
        public static readonly ItemDef[] Items =
        {
            new ItemDef("sword", "飞剑", SlotKind.Attack, 0),
            new ItemDef("orb", "控水珠", SlotKind.Attack, 1),
            new ItemDef("guard", "随身剑", SlotKind.Defense, 0),
            new ItemDef("jade", "玉盾", SlotKind.Defense, 0),
            new ItemDef("qi", "黑煞真气", SlotKind.Defense, 1),
            new ItemDef("blink", "人剑合一", SlotKind.Func, 1),
            new ItemDef("wave", "剑气", SlotKind.Spell, 1),
            new ItemDef("mist", "聚云", SlotKind.Spell, 1),
            new ItemDef("pofog", "五行妙诀", SlotKind.Spell, 1),
            new ItemDef("palm", "五行掌诀", SlotKind.Spell, 2),
            new ItemDef("blood", "汲血", SlotKind.Spell, 1)
        };

        public static ItemDef Item(string key)
        {
            for (int i = 0; i < Items.Length; i++) if (Items[i].Key == key) return Items[i];
            return null;
        }

        // ---- 功法 (index = wire id) ----
        public static readonly string[] GongfaIds = { "qingyun", "duanti", "guanwei", "juyun", "jiuyou", "xuesha", "wudu" };
        public static readonly string[] GongfaNames = { "青云心法", "青云锻体诀", "观微诀", "聚云诀", "九幽雾诀", "血煞诀", "雾都心法" };
        public static readonly string[] GongfaDesc =
        {
            "飞剑威力、气血", "气血(体术)", "神识、辅助瞄准", "聚云半径/持续", "聚云半径、气血", "飞剑威力", "遁速、聚云、控水"
        };
        public static readonly int[] GongfaMinRealm = { 0, 0, 1, 1, 1, 1, 1 };
        public const int GongfaMaxLv = 3;

        public static int GongfaIndex(string id)
        {
            for (int i = 0; i < GongfaIds.Length; i++) if (GongfaIds[i] == id) return i;
            return -1;
        }

        // ---- 门派 (index = wire id; 与 Core Sects.Ids 同序, 见 Docs/SETTINGS_邪道线·风雨楼·心灯庙.md 第 6 节) ----
        public static readonly string[] SectIds = { "qingyun", "xindeng", "wudu", "fengyu" };
        public static readonly string[] SectNames = { "青云", "心灯庙", "雾都", "风雨楼" };
        public static readonly string[] SectDesc =
        {
            "飞剑 随身剑 玉盾 剑气 乾坤梭 以身合剑; 青云心法 观微诀",
            "降魔杵 随身剑 玉盾 传灯手 镇心印 狮子吼 金刚定; 心灯录 明镜台",
            "控水珠 随身剑 黑煞真气 乾坤梭 聚云 五行掌诀 汲血 羽灯; 雾都心法 九幽雾诀",
            "控水珠 随身剑 黑煞真气 飘摇 幽冥刺 聚云 五行掌诀 汲血 羽灯; 雾都心法 九幽雾诀"
        };
        public const byte DefaultSect0 = 0;     // 青云
        public const byte DefaultSect1 = 2;     // 雾都
        public static bool SectValid(int s) { return s >= 0 && s < SectIds.Length; }
        public static string SectId(int s) { return SectValid(s) ? SectIds[s] : SectIds[0]; }
        public static string SectName(int s) { return SectValid(s) ? SectNames[s] : SectNames[0]; }
        public static bool SectEvil(int s) { return s == 2 || s == 3; }

        /// <summary>队伍显示名: 门派名; 双方同门时加 甲/乙 区分。</summary>
        public static string TeamLabel(RoomOptions o, int team)
        {
            string n = SectName(o.SectOf(team));
            return o.Sect0 == o.Sect1 ? (team == 0 ? "甲方·" : "乙方·") + n : n;
        }

        public struct Mods { public float Sw, Hp, Mist, MDur, Spd, Water; }

        public static Mods GongfaMods(Loadout l)
        {
            Mods m = new Mods();
            for (int i = 0; i < l.Gongfa.Count; i++)
            {
                int lv = l.Gongfa[i].Lv;
                if (lv <= 0) continue;
                switch (l.Gongfa[i].Id)
                {
                    case 0: m.Sw += .10f + .05f * (lv - 1); m.Hp += .10f + .06f * (lv - 1); break;
                    case 1: m.Hp += .12f + .08f * (lv - 1); break;
                    case 3: m.Mist += .15f * (lv - 1); m.MDur += lv - 1; break;
                    case 4: m.Hp += .08f * lv; m.Mist += .25f * lv; break;
                    case 5: m.Sw += .15f * lv; break;
                    case 6: m.Hp += .08f * lv; m.Mist += .25f * lv; m.Spd += .2f + .1f * (lv - 1); m.Water += .15f * lv; break;
                }
            }
            return m;
        }
    }

    public struct StatPreview
    {
        public float Hp, Ling, Qi, Spd, SwordK, MistK;
        public bool CanFly;
        public string Label;

        /// <summary>Game layer hook: return Core's real numbers for a loadout (null result = use the mirror below).</summary>
        public static Func<Loadout, StatPreview?> Override;

        private static float RoundHalfUp(float v) { return (float)Math.Floor(v + 0.5f); }

        /// <summary>Mirror of web calcStats (game.js) for the room's live stat card.</summary>
        public static StatPreview Compute(Loadout l)
        {
            if (Override != null)
            {
                StatPreview? o = Override(l);
                if (o.HasValue) return o.Value;
            }
            int r = l.Realm < 0 ? 0 : (l.Realm >= Catalog.RealmNames.Length ? Catalog.RealmNames.Length - 1 : l.Realm);
            int st = l.Stage < 0 ? 0 : (l.Stage >= Catalog.StageNames.Length ? Catalog.StageNames.Length - 1 : l.Stage);
            float s = Catalog.StageK[st];
            Catalog.Mods gm = Catalog.GongfaMods(l);
            StatPreview p = new StatPreview();
            p.Hp = RoundHalfUp(Catalog.RealmHp[r] * (1f + gm.Hp));
            p.Ling = Catalog.RealmLing[r] * s;
            p.Qi = RoundHalfUp(Catalog.RealmQi[r] * s * 10f) / 10f;
            p.Spd = Catalog.RealmSpd[r] * (1f + (s - 1f) * .6f) * (1f + gm.Spd);
            p.SwordK = 1f + gm.Sw;
            p.MistK = 1f + gm.Mist;
            p.CanFly = Catalog.RealmFly[r];
            p.Label = Catalog.RealmLabel(r, st);
            return p;
        }
    }

    public static class LoadoutRules
    {
        public static bool IsValid(Loadout l)
        {
            List<string> e = new List<string>();
            List<string> w = new List<string>();
            return Validate(l, e, w);
        }

        /// <summary>
        /// Slot limits (= game SLOTS) + realm gating. Returns true when there are no errors.
        /// Warnings are advisory (shown in yellow in the room UI, never block starting).
        /// </summary>
        public static bool Validate(Loadout l, List<string> errors, List<string> warnings)
        {
            if (l.Realm >= Catalog.RealmNames.Length) errors.Add("境界无效");
            if (l.Stage >= Catalog.StageNames.Length) errors.Add("小境界无效");
            if (errors.Count > 0) return false;

            if (l.AttackCount > Catalog.SlotSword) errors.Add("攻击法宝位最多 " + Catalog.SlotSword + " (飞剑/控水珠合计)");
            if (l.DefenseCount > Catalog.SlotDefense) errors.Add("防御法宝位最多 " + Catalog.SlotDefense + " (随身剑/玉盾/黑煞真气)");
            if (l.SpellCount > Catalog.SlotSpell) errors.Add("神通位最多 " + Catalog.SlotSpell + " (剑气/聚云/五行妙诀/五行掌诀)");
            if (l.Gongfa.Count > Catalog.SlotGongfa) errors.Add("功法栏最多 " + Catalog.SlotGongfa + " 项");

            bool[] seen = new bool[Catalog.GongfaIds.Length];
            for (int i = 0; i < l.Gongfa.Count; i++)
            {
                GongfaLv g = l.Gongfa[i];
                if (g.Id >= Catalog.GongfaIds.Length) { errors.Add("未知功法"); continue; }
                if (seen[g.Id]) errors.Add("功法重复: " + Catalog.GongfaNames[g.Id]);
                seen[g.Id] = true;
                if (g.Lv < 1 || g.Lv > Catalog.GongfaMaxLv) errors.Add(Catalog.GongfaNames[g.Id] + " 层数需为 1-" + Catalog.GongfaMaxLv);
                if (Catalog.GongfaMinRealm[g.Id] > l.Realm)
                    errors.Add(Catalog.GongfaNames[g.Id] + " 需要 " + Catalog.RealmNames[Catalog.GongfaMinRealm[g.Id]] + " 以上境界");
            }

            CheckItem(l, "sword", l.Swords > 0, errors);
            CheckItem(l, "orb", l.Orbs > 0, errors);
            CheckItem(l, "guard", l.Guard, errors);
            CheckItem(l, "jade", l.Jade, errors);
            CheckItem(l, "qi", l.Qi, errors);
            CheckItem(l, "blink", l.Blink, errors);
            CheckItem(l, "wave", l.Wave, errors);
            CheckItem(l, "mist", l.Mist, errors);
            CheckItem(l, "pofog", l.Pofog, errors);
            CheckItem(l, "palm", l.Palm, errors);
            CheckItem(l, "blood", l.Blood, errors);

            // ---- warnings ----
            if (!Catalog.RealmFly[l.Realm]) warnings.Add("凡人不能腾空/施法: 无法聚云、腾云与御剑, 在空战地图上极其吃亏");
            if (l.Swords > 0 && l.Orbs > 0) warnings.Add("飞剑与控水珠同时携带时只使用飞剑, 控水珠不会生效");
            if (l.AttackCount == 0) warnings.Add("没有攻击法宝 (飞剑/控水珠)");
            if (l.DefenseCount == 0) warnings.Add("没有防御法宝");
            if (l.Mist && l.GongfaLevel(3) == 0 && l.GongfaLevel(6) == 0 && l.GongfaLevel(4) == 0)
                warnings.Add("未修聚云诀/雾都心法/九幽雾诀, 无法施放聚云");
            if (l.Palm && !l.Pofog) warnings.Add("五行掌诀通常与五行妙诀搭配");
            return errors.Count == 0;
        }

        private static void CheckItem(Loadout l, string key, bool has, List<string> errors)
        {
            if (!has) return;
            ItemDef d = Catalog.Item(key);
            if (d != null && d.MinRealm > l.Realm)
                errors.Add(d.Name + " 需要 " + Catalog.RealmNames[d.MinRealm] + " 以上境界");
        }

        /// <summary>Clamp numbers and drop duplicate / invalid gongfa so a hostile or stale client cannot crash anything. Does NOT fix slot errors.</summary>
        public static void Normalize(Loadout l)
        {
            if (l.Realm >= Catalog.RealmNames.Length) l.Realm = (byte)(Catalog.RealmNames.Length - 1);
            if (l.Stage >= Catalog.StageNames.Length) l.Stage = (byte)(Catalog.StageNames.Length - 1);
            if (l.Swords > 3) l.Swords = 3;
            if (l.Orbs > 3) l.Orbs = 3;
            List<GongfaLv> keep = new List<GongfaLv>();
            bool[] seen = new bool[Catalog.GongfaIds.Length];
            for (int i = 0; i < l.Gongfa.Count; i++)
            {
                GongfaLv g = l.Gongfa[i];
                if (g.Id >= Catalog.GongfaIds.Length || seen[g.Id]) continue;
                seen[g.Id] = true;
                if (g.Lv < 1) g.Lv = 1;
                if (g.Lv > Catalog.GongfaMaxLv) g.Lv = Catalog.GongfaMaxLv;
                keep.Add(g);
            }
            l.Gongfa.Clear();
            l.Gongfa.AddRange(keep);
        }

        /// <summary>Remove everything the realm cannot use (used when the host switches the unified realm).</summary>
        public static void StripGated(Loadout l)
        {
            if (l.Orbs > 0 && Catalog.Item("orb").MinRealm > l.Realm) l.Orbs = 0;
            if (l.Qi && Catalog.Item("qi").MinRealm > l.Realm) l.Qi = false;
            if (l.Blink && Catalog.Item("blink").MinRealm > l.Realm) l.Blink = false;
            if (l.Wave && Catalog.Item("wave").MinRealm > l.Realm) l.Wave = false;
            if (l.Mist && Catalog.Item("mist").MinRealm > l.Realm) l.Mist = false;
            if (l.Pofog && Catalog.Item("pofog").MinRealm > l.Realm) l.Pofog = false;
            if (l.Palm && Catalog.Item("palm").MinRealm > l.Realm) l.Palm = false;
            if (l.Blood && Catalog.Item("blood").MinRealm > l.Realm) l.Blood = false;
            for (int i = l.Gongfa.Count - 1; i >= 0; i--)
                if (Catalog.GongfaMinRealm[l.Gongfa[i].Id] > l.Realm) l.Gongfa.RemoveAt(i);
        }

        /// <summary>One-line chips for seat cards, e.g. "飞剑×3 随身剑 玉盾 人剑合一 剑气 聚云".</summary>
        public static List<string> Chips(Loadout l)
        {
            List<string> c = new List<string>();
            if (l.Swords > 0) c.Add("飞剑×" + l.Swords);
            if (l.Orbs > 0) c.Add("控水珠×" + l.Orbs);
            if (l.Guard) c.Add("随身剑");
            if (l.Jade) c.Add("玉盾");
            if (l.Qi) c.Add("黑煞真气");
            if (l.Blink) c.Add("人剑合一");
            if (l.Wave) c.Add("剑气");
            if (l.Mist) c.Add("聚云");
            if (l.Pofog) c.Add("五行妙诀");
            if (l.Palm) c.Add("五行掌诀");
            if (l.Blood) c.Add("汲血");
            for (int i = 0; i < l.Gongfa.Count; i++)
                if (l.Gongfa[i].Id < Catalog.GongfaNames.Length) c.Add(Catalog.GongfaNames[l.Gongfa[i].Id] + l.Gongfa[i].Lv);
            return c;
        }
    }

    /// <summary>Quick-fill role presets (parity rule: every preset obeys the same slot limits as a custom loadout).</summary>
    public static class LoadoutTable
    {
        public const int PresetCount = 3;
        private static readonly string[] ZhengNames = { "剑修", "守御", "游走" };
        private static readonly string[] XieNames = { "控水", "雾遁", "五行妙诀" };
        private static readonly string[] ZhengDesc = { "飞剑×3 随身剑+玉盾 剑气 聚云; 青云心法2", "飞剑×2 随身剑+玉盾; 青云锻体诀2 厚血", "飞剑×3 随身剑 人剑合一; 青云心法2 聚云诀2" };
        private static readonly string[] XieDesc = { "控水珠×3 玉盾+黑煞真气 五行妙诀 聚云; 雾都心法2", "控水珠×2 玉盾+黑煞真气 五行妙诀 聚云; 雾都心法2 九幽雾诀", "控水珠×2 黑煞真气 五行妙诀+五行掌诀 聚云; 雾都心法2" };

        public static string PresetName(byte team, int preset)
        {
            if (preset < 0 || preset >= PresetCount) return "自定义";
            return team == TeamId.Xie ? XieNames[preset] : ZhengNames[preset];
        }

        public static string PresetDesc(byte team, int preset)
        {
            if (preset < 0 || preset >= PresetCount) return "自由配置";
            return team == TeamId.Xie ? XieDesc[preset] : ZhengDesc[preset];
        }

        public static Loadout Get(byte team, int preset, int realm, int stage)
        {
            if (preset < 0 || preset >= PresetCount) preset = 0;
            Loadout l = new Loadout();
            l.Realm = (byte)realm; l.Stage = (byte)stage;
            l.Swords = 0; l.Orbs = 0;
            if (team == TeamId.Xie)
            {
                l.Blink = true; l.Pofog = true; l.Mist = true; l.Blood = true;
                l.Gongfa.Add(new GongfaLv(6, 2));
                l.Gongfa.Add(new GongfaLv(2, 1));
                if (preset == 0) { l.Orbs = 3; l.Jade = true; l.Qi = true; }
                else if (preset == 1) { l.Orbs = 2; l.Jade = true; l.Qi = true; l.Gongfa.Add(new GongfaLv(4, 1)); }
                else { l.Orbs = 2; l.Qi = true; l.Palm = true; }
            }
            else
            {
                l.Blink = true; l.Wave = true; l.Mist = true; l.Guard = true;
                if (preset == 0) { l.Swords = 3; l.Jade = true; l.Gongfa.Add(new GongfaLv(0, 2)); l.Gongfa.Add(new GongfaLv(2, 1)); l.Gongfa.Add(new GongfaLv(3, 1)); }
                else if (preset == 1) { l.Swords = 2; l.Jade = true; l.Gongfa.Add(new GongfaLv(1, 2)); l.Gongfa.Add(new GongfaLv(0, 1)); l.Gongfa.Add(new GongfaLv(2, 1)); l.Gongfa.Add(new GongfaLv(3, 1)); }
                else { l.Swords = 3; l.Gongfa.Add(new GongfaLv(0, 2)); l.Gongfa.Add(new GongfaLv(2, 1)); l.Gongfa.Add(new GongfaLv(3, 2)); }
            }
            LoadoutRules.StripGated(l);
            return l;
        }
    }

    public static class AiTier
    {
        public static readonly byte[] Values = { 20, 50, 70, 85, 95 };
        public static readonly string[] Names = { "新手", "普通", "熟练", "精英", "宗师" };

        public static byte Clamp(int pct) { return (byte)(pct < 10 ? 10 : (pct > 100 ? 100 : pct)); }

        public static string NameOf(int pct)
        {
            for (int i = 0; i < Values.Length; i++) if (Math.Abs(Values[i] - pct) <= 2) return Names[i];
            return "自定义";
        }

        public static string Label(int pct) { return NameOf(pct) + " " + (pct / 100f).ToString("0.00"); }
    }

    public static class AiNames
    {
        public static readonly string[] List =
        {
            "云岫", "青岚", "白素衣", "墨尘", "玄机子", "苏沐雪", "凌虚", "顾长歌", "洛无忧", "叶孤城",
            "沈清秋", "楚天阔", "李慕白", "燕归尘", "夜寒霜", "柳如烟", "萧逸风", "秦若水", "陆星河", "江月白",
            "幽昙", "赤霄", "千机", "惊鸿", "傀儡师", "幽冥客", "雾隐", "黑煞", "寒潭", "苍梧"
        };

        public static string Pick(Random rng, List<string> used)
        {
            for (int tries = 0; tries < 60; tries++)
            {
                string n = List[rng.Next(List.Length)];
                if (used == null || !used.Contains(n)) return n;
            }
            return List[rng.Next(List.Length)] + rng.Next(2, 99);
        }
    }

    public static class RoomRules
    {
        // ---- tunables ----
        public static byte[] ZhengAiSkill = { 80, 70, 60 };
        public static byte[] XieAiSkill = { 85, 75, 65 };
        public static int MaxPalmPerTeam = 0;       // 0 = 不限: 破雾掌是正邪通用功法(青云为对抗雾都所创, 多年交战双方皆已习得)
        public static int MinRoundSeconds = 60, MaxRoundSeconds = 900;

        public static byte DefaultAiSkill(byte team, int idx)
        {
            byte[] t = team == TeamId.Xie ? XieAiSkill : ZhengAiSkill;
            return t[idx < 0 ? 0 : (idx >= t.Length ? t.Length - 1 : idx)];
        }

        public static bool BalanceOk(int humansZheng, int humansXie, bool aiFill)
        {
            return true;      // 双方人数不限, 不再要求平衡
        }

        /// <summary>
        /// Win rules: first team to eliminate the other wins; on timeout the higher total hp% wins (equal = draw).
        /// aliveZ/aliveX count fighters still "in play" (alive or able to respawn).
        /// </summary>
        public static bool Decide(int aliveZ, int aliveX, bool timeUp, float hpZ, float hpX, out byte winner, out byte reason)
        {
            winner = MatchResultMsg.Draw;
            reason = MatchResultMsg.ReasonElimination;
            if (aliveZ <= 0 && aliveX <= 0) return true;
            if (aliveX <= 0) { winner = TeamId.Zheng; return true; }
            if (aliveZ <= 0) { winner = TeamId.Xie; return true; }
            if (!timeUp) return false;
            reason = MatchResultMsg.ReasonTimeUp;
            if (hpZ > hpX + 1e-4f) winner = TeamId.Zheng;
            else if (hpX > hpZ + 1e-4f) winner = TeamId.Xie;
            return true;
        }
    }

    public static class ChatText
    {
        /// <summary>Strip control characters, trim, cap to 120 chars. Returns null when nothing is left.</summary>
        public static string Sanitize(string s)
        {
            if (s == null) return null;
            StringBuilder sb = new StringBuilder();
            for (int i = 0; i < s.Length && sb.Length < ChatMsg.MaxChars; i++)
            {
                char c = s[i];
                if (char.IsControl(c)) continue;
                sb.Append(c);
            }
            string r = sb.ToString().Trim();
            return r.Length == 0 ? null : r;
        }
    }

    /// <summary>Sliding-window chat rate limit: at most MaxMessages per WindowSeconds per sender.</summary>
    public sealed class ChatLimiter
    {
        public int MaxMessages = 3;
        public double WindowSeconds = 5.0;
        private readonly Dictionary<ulong, List<double>> _times = new Dictionary<ulong, List<double>>();

        public bool Allow(ulong sender, double now)
        {
            List<double> l;
            if (!_times.TryGetValue(sender, out l)) { l = new List<double>(); _times[sender] = l; }
            for (int i = l.Count - 1; i >= 0; i--) if (now - l[i] > WindowSeconds) l.RemoveAt(i);
            if (l.Count >= MaxMessages) return false;
            l.Add(now);
            return true;
        }

        public void Forget(ulong sender) { _times.Remove(sender); }
    }
}
