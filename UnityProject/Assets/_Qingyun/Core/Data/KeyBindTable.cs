using System;
using System.Collections.Generic;
using System.Text;

namespace Qingyun.Core
{
    /// <summary>按键生效场合: 任何时候 / 只在山门地图(走动) / 只在战斗。只在不同场合生效的两个动作可以共用一个键(如 E: 山门交谈, 战斗以身合剑)。</summary>
    public enum BindCtx { Any, Town, Fight }

    public sealed class BindAction
    {
        public string Id, Name, Page;      // Page: "基础操作" / "法宝神通"
        public BindCtx Ctx; public string[] Default;
    }

    /// <summary>
    /// 可改的键位表(纯 C#, 不依赖 Unity)。键码字符串: Unity Input System 的 Key 枚举名(W/Space/LeftShift/Digit1/Enter...)、
    /// 鼠标 Mouse0-4(左/右/中/后侧键/前侧键)、滚轮 WheelUp/WheelDown。每个动作可有多个键(第一个为主键, 改键只换主键)。
    /// 默认值 = 原 Control.cs 写死的键位。读写/冲突检测在这里, Unity 侧的读键在 Game/KeyBinds.cs。
    /// </summary>
    public sealed class KeyBindTable
    {
        static BindAction A(string id, string name, string page, BindCtx ctx, params string[] keys) => new BindAction { Id = id, Name = name, Page = page, Ctx = ctx, Default = keys };
        const string Base = "基础操作", Fab = "法宝神通";

        public static readonly List<BindAction> Actions = new List<BindAction>
        {
            A("fwd", "前进", Base, BindCtx.Any, "W"), A("back", "后退", Base, BindCtx.Any, "S"),
            A("left", "左移", Base, BindCtx.Any, "A"), A("right", "右移", Base, BindCtx.Any, "D"),
            A("jump", "跳 / 上升", Base, BindCtx.Any, "Space"), A("down", "下降", Base, BindCtx.Any, "C"),
            A("dash", "遁 / 疾行", Base, BindCtx.Any, "LeftShift", "RightShift"),
            A("fly", "腾云 / 落云", Base, BindCtx.Any, "F"),
            A("qichan", "转真气(按住)", Base, BindCtx.Any, "Digit3"),
            A("sense", "神识", Base, BindCtx.Fight, "G"),
            A("lock", "锁定", Base, BindCtx.Fight, "Mouse2"),
            A("interact", "交谈 / 互动", Base, BindCtx.Town, "E", "Enter"),
            A("bag", "背包", Base, BindCtx.Any, "B"),
            A("cultivation", "修行", Base, BindCtx.Any, "I"),
            A("view", "切换视角", Base, BindCtx.Any, "V"),
            A("spar1", "切磋木傀儡 / 认输", Base, BindCtx.Any, "H"), A("spar2", "切磋赵凌 / 认输", Base, BindCtx.Any, "Y"),
            A("bgm", "背景音乐开关", Base, BindCtx.Any, "Digit9"),
            A("lmb", "攻击法宝(长按御剑)", Fab, BindCtx.Fight, "Mouse0"),
            A("rmb", "近身斩 / 随身剑", Fab, BindCtx.Fight, "Mouse1"),
            A("sword", "发剑", Fab, BindCtx.Fight, "J"),
            A("guard", "随身剑(按住)", Fab, BindCtx.Fight, "K"),
            A("jade", "玉盾(按住)", Fab, BindCtx.Fight, "Q"),
            A("qishield", "黑煞真气(按住)", Fab, BindCtx.Fight, "Z"),
            A("blink", "以身合剑 / 飘摇", Fab, BindCtx.Fight, "E"),
            A("wave", "剑气 / 幽冥刺(按住蓄力)", Fab, BindCtx.Fight, "R"),
            A("mist", "聚云 / 调息 / 禅定 / 蛰伏", Fab, BindCtx.Fight, "X"),
            A("spell1", "五行妙诀 / 拈花指", Fab, BindCtx.Fight, "Digit1"),
            A("spell2", "五行掌诀(按住蓄力)", Fab, BindCtx.Fight, "Digit2"),
            A("blood", "汲血", Fab, BindCtx.Fight, "Digit4"),
            A("yudeng", "羽灯", Fab, BindCtx.Fight, "Digit5"),
            A("seal", "镇心印", Fab, BindCtx.Fight, "Digit6"),
            A("roar", "狮子吼", Fab, BindCtx.Fight, "Digit7"),
            A("vajra", "金刚定", Fab, BindCtx.Fight, "Digit8"),
            // 新法宝(Sim.Player.cs 的 KeyXuefu/KeyPanshu/KeyTiyun/KeyJiangang/KeyNizhong; 血蝠分化数由画面层接鼠标滚轮调 Sim.KeyXuefuCount)
            A("xuefu", "血蝠契", Fab, BindCtx.Fight, "U"),
            A("panshu", "判书", Fab, BindCtx.Fight, "P"),
            A("tiyun", "梯云纵(按住下降键=急降)", Fab, BindCtx.Fight, "L"),
            A("jiangang", "护体剑罡(开/关)", Fab, BindCtx.Fight, "Digit0"),
            A("chantui", "蝉蜕衣(被动, 不用按键)", Fab, BindCtx.Fight),
            A("nizhong", "匿众纱", Fab, BindCtx.Fight, "Minus"),
            // 武道(Sim.Wudao.cs: KeyGang / KeyDianxue / KeyChuangong / KeyRanxue / KeyCuigong; 拳罡走左键)
            A("gang", "护体罡气(开/关)", Fab, BindCtx.Fight, "Equals"),
            A("dianxue", "点穴", Fab, BindCtx.Fight, "Semicolon"),
            A("chuangong", "传功", Fab, BindCtx.Fight, "Quote"),
            A("ranxue", "燃血", Fab, BindCtx.Fight, "LeftBracket"),
            A("cuigong", "催功", Fab, BindCtx.Fight, "RightBracket"),
            // 符箓两派(Sim.KeyFuluSummon / KeyFuluTalisman, 见 Sim.Fulu.cs)
            A("fulu_summon", "召将 / 立契(契期内再按收兵)", Fab, BindCtx.Fight, "Period"),
            A("fulu_tal", "五雷符 / 勾魂符", Fab, BindCtx.Fight, "Slash"),
            // 基础五行诀(人人都有, 不占法宝槽; Sim.KeyWxDraw / KeyWxCast / KeyWxImbue, 见 Sim.Wuxing.cs)
            A("wx_draw", "五行·摄取(对准什么摄什么)", Fab, BindCtx.Fight, "T"),
            A("wx_cast", "五行·放", Fab, BindCtx.Fight, "N", "Mouse3"),
            A("wx_imbue", "五行·附(下一次出手)", Fab, BindCtx.Fight, "M", "Mouse4"),
            A("wx_cycle", "切换体内五行(妙诀/掌诀出哪一行)", Fab, BindCtx.Fight, "O"),      // Sim.KeyWxCycle; 风雨楼 风 ↔ 雨
        };

        /// <summary>不能绑定的键: Esc(取消/菜单)、F2(开发面板)、Tab(跳过剧情/观战切换)。</summary>
        public static readonly string[] Reserved = { "Escape", "F2", "Tab" };

        readonly Dictionary<string, List<string>> _b = new Dictionary<string, List<string>>();

        public KeyBindTable() { ResetDefaults(); }

        public static BindAction Find(string id) { foreach (var a in Actions) if (a.Id == id) return a; return null; }

        public void ResetDefaults() { _b.Clear(); foreach (var a in Actions) _b[a.Id] = new List<string>(a.Default); }

        public IReadOnlyList<string> Codes(string id) => _b.TryGetValue(id, out var l) ? l : (IReadOnlyList<string>)Array.Empty<string>();
        public string Primary(string id) { var l = Codes(id); return l.Count > 0 ? l[0] : null; }

        static bool Overlap(BindCtx a, BindCtx b) => a == BindCtx.Any || b == BindCtx.Any || a == b;

        /// <summary>把 code 给 id 时会和哪个动作冲突(同一个键、生效场合重叠); 无冲突返回 null。</summary>
        public string Conflict(string id, string code)
        {
            var me = Find(id); if (me == null) return null;
            foreach (var a in Actions)
                if (a.Id != id && Overlap(me.Ctx, a.Ctx) && _b[a.Id].Contains(code)) return a.Id;
            return null;
        }

        /// <summary>改键(替换主键)。保留副键(如 遁 的右 Shift), 但去掉与新主键重复的。不检查冲突, 调用前先 Conflict。</summary>
        public bool Bind(string id, string code)
        {
            if (Find(id) == null || string.IsNullOrEmpty(code) || Array.IndexOf(Reserved, code) >= 0) return false;
            var l = _b[id]; l.Remove(code);
            if (l.Count == 0) l.Add(code); else l[0] = code;
            return true;
        }

        /// <summary>冲突时「交换」: id 拿到 code, 原来占着 code 的动作拿到 id 的旧主键。</summary>
        public bool Swap(string id, string code)
        {
            string other = Conflict(id, code); string old = Primary(id);
            if (!Bind(id, code)) return false;
            if (other != null)
            {
                var ol = _b[other]; int i = ol.IndexOf(code);
                if (old != null && !ol.Contains(old)) ol[i] = old; else ol.RemoveAt(i);
            }
            return true;
        }

        /// <summary>"id=c1+c2;id2=c3"(只存与默认不同的项)。</summary>
        public string Serialize()
        {
            var sb = new StringBuilder();
            foreach (var a in Actions)
            {
                var l = _b[a.Id]; if (string.Join("+", l) == string.Join("+", a.Default)) continue;
                if (sb.Length > 0) sb.Append(';'); sb.Append(a.Id).Append('=').Append(string.Join("+", l));
            }
            return sb.ToString();
        }

        public static KeyBindTable Parse(string s)
        {
            var t = new KeyBindTable(); if (string.IsNullOrEmpty(s)) return t;
            foreach (var kv in s.Split(';'))
            {
                int e = kv.IndexOf('='); if (e <= 0) continue; string id = kv.Substring(0, e);
                if (Find(id) == null) continue;
                var codes = new List<string>(); foreach (var c in kv.Substring(e + 1).Split('+')) if (c.Length > 0 && Array.IndexOf(Reserved, c) < 0 && !codes.Contains(c)) codes.Add(c);
                t._b[id] = codes;
            }
            return t;
        }

        /// <summary>界面上显示的键名。</summary>
        public static string Label(string code)
        {
            if (string.IsNullOrEmpty(code)) return "—";
            switch (code)
            {
                case "Mouse0": return "左键"; case "Mouse1": return "右键"; case "Mouse2": return "中键";
                case "Mouse3": return "侧键1"; case "Mouse4": return "侧键2";
                case "WheelUp": return "滚轮上"; case "WheelDown": return "滚轮下";
                case "Space": return "空格"; case "LeftShift": return "Shift"; case "RightShift": return "右Shift";
                case "LeftCtrl": return "Ctrl"; case "RightCtrl": return "右Ctrl"; case "LeftAlt": return "Alt"; case "RightAlt": return "右Alt";
                case "Enter": return "回车"; case "Backspace": return "退格"; case "Backquote": return "`"; case "Minus": return "-"; case "Equals": return "="; case "Semicolon": return ";"; case "Quote": return "'"; case "LeftBracket": return "["; case "RightBracket": return "]"; case "Period": return "."; case "Slash": return "/";
                case "LeftArrow": return "←"; case "RightArrow": return "→"; case "UpArrow": return "↑"; case "DownArrow": return "↓";
            }
            if (code.Length == 6 && code.StartsWith("Digit")) return code.Substring(5);
            if (code.StartsWith("Numpad")) return "小键盘" + code.Substring(6);
            return code;
        }

        /// <summary>一个动作的显示: 主键(多键时用 / 连接)。</summary>
        public string LabelOf(string id) { var l = Codes(id); if (l.Count == 0) return "—"; var p = new List<string>(); foreach (var c in l) p.Add(Label(c)); return string.Join("/", p); }
    }
}
