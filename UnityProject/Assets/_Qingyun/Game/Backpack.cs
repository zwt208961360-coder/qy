using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 背包(B, 原「功法」面板的键): 左「已有」、右「已装备」(按 攻击/防御/身法/神通/心法 分栏), 自由搭配; 每件旁边可改键; 「基础操作」分页改移动等键位。
    /// 规则与房间座位共用 Core/Data/Gear.cs。换装只在非战斗时(山门/地图/备战倒计时), 战斗中只能查看与改键; 联机对局按房间门派统一配置, 本局固定。
    /// 配置按角色(门派)存 PlayerPrefs「qy.bag.v1.门派」; 游戏给角色换了一套新配置(进章节/开战)时, 拥有 = 该配置 ∪ 门派配置, 再套用存档里的自由搭配(只取拥有的件)。
    /// </summary>
    public partial class GameApp
    {
        public const string BagPrefPrefix = "qy.bag.v1.";
        bool _bagOpen, _bagWasLocked; int _bagTab; Vector2 _bagScrollL, _bagScrollR, _bagScrollK;
        Actor _bagActor; Loadout _bagSeen; Dictionary<string, int> _bagOwned = new Dictionary<string, int>();
        readonly List<GongfaLv> _bagOwnedG = new List<GongfaLv>(); readonly HashSet<string> _bagOffG = new HashSet<string>(); bool _bagMistOff;
        string _bagMsg = ""; float _bagMsgT; string _bagHover = "";
        string _capAct, _capPending, _capConflict; bool _capArmed;
        GUIStyle _bagS, _bagM, _bagL;

        public bool BagOpen => _bagOpen;
        static string BagKey(Actor P) => BagPrefPrefix + (!string.IsNullOrEmpty(P.Sect) ? P.Sect : P.Evil ? "evil" : "qingyun");

        /// <summary>不能换装的原因(null = 可以换)。</summary>
        string BagLockReason()
        {
            if (Phase == Phase.Net) return "联机对局按房间门派统一配置，本局固定";
            if (LocalOverride != null) return "当前操控的不是主角，本场固定";
            if ((Sim.Mode == GameMode.Fight && Sim.Ready <= 0) || Sim.Mode == GameMode.Dead) return "战斗中不能换装（可查看、可改键）；山门、地图或开战倒计时时可换";
            return null;
        }

        void BagSay(string m) { _bagMsg = m; _bagMsgT = 3.5f; }

        public void BagToggle() { if (_bagOpen) BagClose(); else BagOpenNow(); }
        void BagOpenNow()
        {
            if (Phase == Phase.Title || Local == null) return;
            _bagOpen = true; _bagWasLocked = Ctl.CursorLocked; Ctl.BagOpen = true; Ctl.SetCursor(false); _capAct = null; _capPending = null;
            var P = Local; if (P != null) Sim.ReleaseAll(P);
        }
        void BagClose()
        {
            _bagOpen = false; Ctl.BagOpen = false; _capAct = null; _capPending = null;
            bool fighting = Sim.Mode == GameMode.Fight, town = Sim.Mode == GameMode.Town && Phase == Phase.Town;
            if (_bagWasLocked && (fighting || town)) Ctl.SetCursor(true);
        }

        /// <summary>每帧(Ctl.Poll 之后): 跟踪「拥有」、套用存档配置、开关背包、改键捕获。</summary>
        void BagTick(float dt)
        {
            if (_bagMsgT > 0) _bagMsgT -= dt;
            var P = Local;
            if (P == null || Phase == Phase.Title) { if (_bagOpen) BagClose(); return; }
            if (P != _bagActor || !ReferenceEquals(P.Loadout, _bagSeen)) BagOnNewBase(P);
            // 心法: 新学的/游戏补上的自动算拥有并视为装上
            for (int i = 0; i < P.Gongfa.Count; i++)
            {
                var g = P.Gongfa[i]; int k = _bagOwnedG.FindIndex(x => x.Id == g.Id);
                if (k < 0) _bagOwnedG.Add(g); else if (_bagOwnedG[k].Lv < g.Lv) _bagOwnedG[k] = g;
                _bagOffG.Remove(g.Id);
            }
            if (_bagMistOff && P.Loadout.Mist) P.Loadout.Mist = false;      // ApplyRealm 会按功法重新打开 X 位
            if (_bagOpen && Ctl.CursorLocked) Ctl.SetCursor(false);
            if (_capAct != null) { BagCapture(); return; }
            bool canOpen = !Ctl.Typing && !Hud.InDialogue && _choice == null && !(Dev != null && Dev.Open) && !_cultivationOpen;
            if (KeyBinds.Pressed("bag") && (canOpen || _bagOpen)) BagToggle();
            else if (_bagOpen && UnityEngine.InputSystem.Keyboard.current != null && UnityEngine.InputSystem.Keyboard.current[UnityEngine.InputSystem.Key.Escape].wasPressedThisFrame) BagClose();
            if (_bagOpen && !canOpen && !Ctl.Typing) BagClose();
        }

        /// <summary>游戏给角色换了一套配置: 重算拥有, 套用存档里的自由搭配。</summary>
        void BagOnNewBase(Actor P)
        {
            _bagActor = P; _bagMistOff = false; _bagOffG.Clear(); _bagOwnedG.Clear(); _bagOwnedG.AddRange(P.Gongfa);
            Loadout sect = !string.IsNullOrEmpty(P.Sect) ? Sects.LoadoutOf(P.Sect) : !P.Evil ? Sects.LoadoutOf("qingyun") : null;
            _bagOwned = Gear.Owned(P.Loadout, sect);
            string saved = ""; try { saved = PlayerPrefs.GetString(BagKey(P), ""); } catch (Exception) { }
            var off = new List<string>(); var want = Phase == Phase.Net || LocalOverride != null ? null : Gear.Parse(saved, off);
            if (want != null)
            {
                var L = Gear.Restrict(want, _bagOwned); var e = new List<string>();
                var gf = new List<GongfaLv>(); foreach (var g in P.Gongfa) if (!off.Contains(g.Id) && gf.Count < Sim.T.SLOTS.Gongfa) gf.Add(g); else _bagOffG.Add(g.Id);
                Gear.SlotErrors(L, gf.Count, Sim.T, e);
                if (e.Count == 0) { Sim.ApplyGear(P, L, gf); _bagMistOff = !want.Mist; }
                else _bagOffG.Clear();
            }
            _bagSeen = P.Loadout;
        }

        void BagSave(Actor P)
        {
            var L = P.Loadout.Clone(); if (!_bagMistOff && Gear.Have(_bagOwned, "mist") > 0) L.Mist = true;
            try { PlayerPrefs.SetString(BagKey(P), Gear.Serialize(L, _bagOffG)); PlayerPrefs.Save(); } catch (Exception) { }
        }

        void BagSet(Actor P, Loadout L, List<GongfaLv> gf)
        {
            Sim.ApplyGear(P, L, gf); if (_bagMistOff) P.Loadout.Mist = false; _bagSeen = P.Loadout; BagSave(P);
        }

        /// <summary>装上(叠加件 +1)。返回失败原因或 null。</summary>
        public string BagEquip(string id)
        {
            var P = Local; if (P == null) return "无角色"; string why = BagLockReason(); if (why != null) return why;
            if (id.StartsWith("gf:"))
            {
                string g = id.Substring(3); int k = _bagOwnedG.FindIndex(x => x.Id == g); if (k < 0) return "尚未习得";
                if (P.Gongfa.Exists(x => x.Id == g)) return "已装备";
                if (P.Gongfa.Count >= Sim.T.SLOTS.Gongfa) return "心法槽已满(上限 " + Sim.T.SLOTS.Gongfa + ")，先卸下一门";
                var gl = new List<GongfaLv>(P.Gongfa) { _bagOwnedG[k] }; _bagOffG.Remove(g); BagSet(P, P.Loadout, gl); return null;
            }
            string err; var L = Gear.TryEquip(P.Loadout, _bagOwned, id, Sim.T, out err); if (L == null) return err;
            if (id == "mist") { _bagMistOff = false; L.Mist = true; }
            BagSet(P, L, null);
            if (id == "mist" && !P.Loadout.Mist) return "未习得可用的心法(如聚云诀)，X 位暂不可用";
            return null;
        }

        public string BagUnequip(string id)
        {
            var P = Local; if (P == null) return "无角色"; string why = BagLockReason(); if (why != null) return why;
            if (id.StartsWith("gf:"))
            {
                string g = id.Substring(3); var gl = new List<GongfaLv>(P.Gongfa); if (gl.RemoveAll(x => x.Id == g) == 0) return "未装备";
                _bagOffG.Add(g); BagSet(P, P.Loadout, gl); return null;
            }
            if (id == "mist") _bagMistOff = true;
            BagSet(P, Gear.Unequip(P.Loadout, id), null); return null;
        }

        /// <summary>全部已学心法(含卸下的), 存旅程存档用: 卸下心法不能让存档丢掉它。</summary>
        public List<GongfaLv> BagAllGongfa(Actor P)
        {
            var r = new List<GongfaLv>(P.Gongfa);
            if (P == _bagActor) foreach (var g in _bagOwnedG) if (_bagOffG.Contains(g.Id) && !r.Exists(x => x.Id == g.Id)) r.Add(g);
            return r;
        }

        // ------------------------------------------------------------ 改键
        void BagBeginCapture(string act) { _capAct = act; _capArmed = false; _capPending = null; _capConflict = null; }

        void BagCapture()
        {
            if (_capPending != null) return;      // 等玩家点「交换 / 取消」
            if (!_capArmed) { if (!KeyBinds.AnyMouseHeld() && KeyBinds.CaptureAny() == null) _capArmed = true; return; }
            string code = KeyBinds.CaptureAny(); if (code == null) return;
            BagTryBind(_capAct, code);
        }

        /// <summary>把 code 绑给 act: 无冲突直接绑; 冲突时等待「交换 / 取消」。Esc = 取消。</summary>
        public string BagTryBind(string act, string code)
        {
            if (code == "Escape") { _capAct = null; BagSay("已取消改键"); return "cancel"; }
            if (Array.IndexOf(KeyBindTable.Reserved, code) >= 0) { BagSay(KeyBindTable.Label(code) + " 是保留键，不能绑定"); return "reserved"; }
            var t = KeyBinds.Table; string other = t.Conflict(act, code);
            if (other == null) { t.Bind(act, code); KeyBinds.Save(); BagSay("「" + KeyBindTable.Find(act).Name + "」改为 " + KeyBindTable.Label(code)); _capAct = null; return "ok"; }
            _capAct = act; _capPending = code; _capConflict = other; return "conflict:" + other;
        }
        public void BagResolve(bool swap)
        {
            if (_capPending != null && swap) { KeyBinds.Table.Swap(_capAct, _capPending); KeyBinds.Save(); BagSay("已交换: 「" + KeyBindTable.Find(_capAct).Name + "」" + KeyBinds.Table.LabelOf(_capAct) + "，「" + KeyBindTable.Find(_capConflict).Name + "」" + KeyBinds.Table.LabelOf(_capConflict)); }
            else BagSay("已取消改键");
            _capAct = null; _capPending = null; _capConflict = null;
        }

        // ------------------------------------------------------------ 绘制
        bool BagBtn(Rect r, string t, Color c, bool enabled = true)
        {
            var e = Event.current; bool hov = enabled && r.Contains(e.mousePosition);
            Hud.Box(r, hov ? new Color(.28f, .2f, .08f, .95f) : new Color(.08f, .08f, .1f, .9f)); Hud.Frame(r, enabled ? c : new Color(.4f, .4f, .4f), hov ? 2f : 1f);
            Hud.Text(r, t, _bagS, enabled ? new Color(1f, .93f, .78f) : new Color(.5f, .5f, .5f), TextAnchor.MiddleCenter);
            if (hov && e.type == EventType.MouseDown && e.button == 0) { e.Use(); if (Audio != null) Audio.Play("cue", .4f); return true; }
            return false;
        }

        static Color SlotColor(GearSlot s) => s == GearSlot.Attack ? new Color(.95f, .45f, .35f) : s == GearSlot.Defense ? new Color(.45f, .7f, 1f) : s == GearSlot.Func ? new Color(.55f, 1f, .6f) : s == GearSlot.Spell ? new Color(.85f, .6f, 1f) : new Color(1f, .8f, .4f);
        static readonly Color GfColor = new Color(.95f, .9f, .55f);

        string BagItemName(GearItem it, Actor P)
        {
            if (it.Id == "mist") { int x = Sim.XSkill(P); return x == 1 ? "调息" : x == 2 ? "禅定" : x == 3 ? "蛰伏" : Gear.Name(it, Sim.T); }
            if (it.Id == "guard") return Sects.GuardName(P);
            if (it.Id == "blink" && P.Evil) return "血遁";
            return Gear.Name(it, Sim.T);
        }
        string BagNums(GearItem it)
        {
            if (it.Fabao == null || !Sim.T.FABAO.TryGetValue(it.Fabao, out var f)) return "";
            var s = new List<string>();
            if (f.Dmg > 0) s.Add("伤害 " + f.Dmg.ToString("0.#")); if (f.Cost > 0) s.Add("法力 " + f.Cost.ToString("0.#")); if (f.Cd > 0) s.Add("冷却 " + f.Cd.ToString("0.##") + "秒");
            if (f.BlockK > 0) s.Add("挡伤 ×" + f.BlockK.ToString("0.##"));
            return string.Join("  ", s.ToArray());
        }
        string BagTag(GearItem it) => it.Fabao != null && Sim.T.FABAO.TryGetValue(it.Fabao, out var f) && !string.IsNullOrEmpty(f.Tag) ? f.Tag : "";

        void DrawBag()
        {
            if (!_bagOpen || Local == null) return;
            var P = Local; float W = Screen.width, H = Screen.height, s = Mathf.Clamp(H / 900f, .7f, 1.5f);
            if (_bagS == null) { _bagS = new GUIStyle(Hud.Small); _bagM = new GUIStyle(Hud.Label); _bagL = new GUIStyle(Hud.Title); }
            _bagS.fontSize = Mathf.RoundToInt(13 * s); _bagM.fontSize = Mathf.RoundToInt(15 * s); _bagL.fontSize = Mathf.RoundToInt(22 * s); _bagS.wordWrap = true;
            Hud.Box(new Rect(0, 0, W, H), new Color(0, 0, 0, .45f));
            var r = new Rect(W * .5f - 560 * s, H * .5f - 380 * s, 1120 * s, 760 * s); Hud.Box(r, new Color(.05f, .05f, .07f, .96f)); Hud.Frame(r, new Color(.86f, .7f, .3f), 2);
            Hud.Text(new Rect(r.x, r.y + 10 * s, r.width, 30 * s), "背包", _bagL, new Color(1f, .9f, .55f), TextAnchor.MiddleCenter);
            Hud.Text(new Rect(r.xMax - 260 * s, r.y + 12 * s, 244 * s, 24 * s), KeyBinds.Label("bag") + " / Esc 关闭", _bagS, new Color(.75f, .8f, .85f), TextAnchor.MiddleRight);
            Hud.Text(new Rect(r.x + 16 * s, r.y + 12 * s, 400 * s, 24 * s), P.Name + " · " + Sim.RealmLabel(P), _bagM, new Color(.85f, .9f, 1f));
            string lockWhy = BagLockReason();
            Hud.Text(new Rect(r.x + 16 * s, r.y + 46 * s, r.width - 32 * s, 22 * s), lockWhy == null ? "可以换装：点左边「已有」装上，点右边「卸下」卸下；点按键可改键。装备只决定带什么，不改数值。" : lockWhy, _bagS, lockWhy == null ? new Color(.6f, 1f, .7f) : new Color(1f, .7f, .4f));
            float ty = r.y + 74 * s;
            if (BagBtn(new Rect(r.x + 16 * s, ty, 140 * s, 30 * s), (_bagTab == 0 ? "● " : "") + "法宝神通", new Color(.86f, .7f, .3f))) _bagTab = 0;
            if (BagBtn(new Rect(r.x + 164 * s, ty, 140 * s, 30 * s), (_bagTab == 1 ? "● " : "") + "基础操作", new Color(.86f, .7f, .3f))) _bagTab = 1;
            if (BagBtn(new Rect(r.xMax - 176 * s, ty, 160 * s, 30 * s), "恢复默认按键", new Color(.9f, .5f, .4f))) { KeyBinds.Table.ResetDefaults(); KeyBinds.Save(); BagSay("按键已恢复默认"); }
            var body = new Rect(r.x + 16 * s, ty + 42 * s, r.width - 32 * s, r.height - (ty + 42 * s - r.y) - 70 * s);
            _bagHover = "";
            if (_bagTab == 0) DrawBagGear(P, body, s, lockWhy == null); else DrawBagKeys(body, s);
            // 底部: 悬停说明 / 提示
            var foot = new Rect(r.x + 16 * s, r.yMax - 62 * s, r.width - 32 * s, 52 * s); Hud.Box(foot, new Color(1, 1, 1, .04f));
            string ft = _bagMsgT > 0 ? _bagMsg : _bagHover; Hud.Text(new Rect(foot.x + 8 * s, foot.y + 4 * s, foot.width - 16 * s, foot.height - 8 * s), ft, _bagS, _bagMsgT > 0 ? new Color(1f, .9f, .5f) : new Color(.82f, .86f, .88f));
            if (_capAct != null) DrawBagCapture(s);
        }

        void DrawBagGear(Actor P, Rect body, float s, bool canChange)
        {
            float colW = body.width * .46f, gap = body.width * .04f, rh = 30 * s;
            var left = new Rect(body.x, body.y, colW, body.height); var right = new Rect(body.x + colW + gap, body.y, body.width - colW - gap, body.height);
            Hud.Text(new Rect(left.x, left.y, left.width, 24 * s), "已有", _bagM, new Color(1f, .9f, .6f));
            Hud.Text(new Rect(right.x, right.y, right.width, 24 * s), "已装备", _bagM, new Color(1f, .9f, .6f));
            // 左: 已有
            var lv = new Rect(left.x, left.y + 28 * s, left.width, left.height - 28 * s);
            int nL = 0; foreach (var it in Gear.Items) if (Gear.Have(_bagOwned, it.Id) > 0) nL++; nL += _bagOwnedG.Count;
            _bagScrollL = GUI.BeginScrollView(lv, _bagScrollL, new Rect(0, 0, lv.width - 18 * s, Mathf.Max(lv.height, nL * (rh + 4 * s))));
            float y = 0;
            foreach (var it in Gear.Items)
            {
                int have = Gear.Have(_bagOwned, it.Id); if (have <= 0) continue; int on = it.Get(P.Loadout);
                var row = new Rect(0, y, lv.width - 20 * s, rh); bool full = it.Stack ? on >= have : on > 0;
                Hud.Box(row, row.Contains(Event.current.mousePosition) ? new Color(.2f, .16f, .08f, .9f) : new Color(1, 1, 1, .04f));
                Hud.Box(new Rect(row.x + 4 * s, row.y + 6 * s, 6 * s, rh - 12 * s), SlotColor(it.Slot));
                string nm = BagItemName(it, P) + (it.Stack ? " ×" + have : "");
                Hud.Text(new Rect(row.x + 16 * s, row.y, 150 * s, rh), nm, _bagM, full ? new Color(.6f, .6f, .6f) : new Color(1f, .95f, .82f), TextAnchor.MiddleLeft);
                Hud.Text(new Rect(row.x + 160 * s, row.y, 60 * s, rh), Gear.SlotName(it.Slot), _bagS, SlotColor(it.Slot), TextAnchor.MiddleLeft);
                Hud.Text(new Rect(row.x + 222 * s, row.y, row.width - 222 * s, rh), it.Stack ? "已装 " + on + "/" + have : on > 0 ? "已装备" : BagNums(it), _bagS, new Color(.78f, .82f, .85f), TextAnchor.MiddleLeft);
                if (row.Contains(Event.current.mousePosition)) _bagHover = BagItemName(it, P) + "  [" + Gear.SlotName(it.Slot) + "]  " + BagNums(it) + (BagTag(it).Length > 0 ? "\n" + BagTag(it) : "");
                if (canChange && !full && Event.current.type == EventType.MouseDown && Event.current.button == 0 && row.Contains(Event.current.mousePosition)) { Event.current.Use(); var e = BagEquip(it.Id); BagSay(e ?? "装上 " + BagItemName(it, P)); }
                y += rh + 4 * s;
            }
            foreach (var g in _bagOwnedG)
            {
                Sim.T.GONGFA.TryGetValue(g.Id, out var d); bool on = P.Gongfa.Exists(x => x.Id == g.Id);
                var row = new Rect(0, y, lv.width - 20 * s, rh);
                Hud.Box(row, row.Contains(Event.current.mousePosition) ? new Color(.2f, .16f, .08f, .9f) : new Color(1, 1, 1, .04f));
                Hud.Box(new Rect(row.x + 4 * s, row.y + 6 * s, 6 * s, rh - 12 * s), GfColor);
                Hud.Text(new Rect(row.x + 16 * s, row.y, 150 * s, rh), (d != null ? d.Name : g.Id) + " " + g.Lv + "层", _bagM, on ? new Color(.6f, .6f, .6f) : new Color(1f, .95f, .82f), TextAnchor.MiddleLeft);
                Hud.Text(new Rect(row.x + 160 * s, row.y, 60 * s, rh), "心法", _bagS, GfColor, TextAnchor.MiddleLeft);
                Hud.Text(new Rect(row.x + 222 * s, row.y, row.width - 222 * s, rh), on ? "已装备" : d != null ? d.Kind : "", _bagS, new Color(.78f, .82f, .85f), TextAnchor.MiddleLeft);
                if (row.Contains(Event.current.mousePosition) && d != null) _bagHover = d.Name + " " + g.Lv + "层 [" + d.Kind + "]  " + d.Desc + (string.IsNullOrEmpty(d.Perf) ? "" : "\n" + d.Perf);
                if (canChange && !on && Event.current.type == EventType.MouseDown && Event.current.button == 0 && row.Contains(Event.current.mousePosition)) { Event.current.Use(); var e = BagEquip("gf:" + g.Id); BagSay(e ?? "装上 " + (d != null ? d.Name : g.Id)); }
                y += rh + 4 * s;
            }
            GUI.EndScrollView();
            // 右: 已装备(按槽位)
            var rv = new Rect(right.x, right.y + 28 * s, right.width, right.height - 28 * s);
            _bagScrollR = GUI.BeginScrollView(rv, _bagScrollR, new Rect(0, 0, rv.width - 18 * s, Mathf.Max(rv.height, 26 * (rh + 4 * s))));
            y = 0; float rw = rv.width - 20 * s;
            foreach (GearSlot sl in new[] { GearSlot.Attack, GearSlot.Defense, GearSlot.Func, GearSlot.Spell, GearSlot.Free })
            {
                int cap = Gear.Cap(Sim.T, sl), use = Gear.Use(P.Loadout, sl);
                Hud.Text(new Rect(0, y, rw, 22 * s), Gear.SlotName(sl) + (sl == GearSlot.Free ? "（现有规则不计槽位）" : "  " + use + " / " + cap), _bagS, SlotColor(sl)); y += 22 * s;
                foreach (var it in Gear.Items)
                {
                    if (it.Slot != sl) continue; int on = it.Get(P.Loadout); if (on <= 0) continue;
                    var row = new Rect(0, y, rw, rh); Hud.Box(row, new Color(1, 1, 1, .05f)); Hud.Box(new Rect(row.x + 4 * s, row.y + 6 * s, 6 * s, rh - 12 * s), SlotColor(sl));
                    Hud.Text(new Rect(row.x + 16 * s, row.y, 170 * s, rh), BagItemName(it, P) + (it.Stack ? " ×" + on : ""), _bagM, new Color(1f, .95f, .82f), TextAnchor.MiddleLeft);
                    if (row.Contains(Event.current.mousePosition)) _bagHover = BagItemName(it, P) + "  " + BagNums(it) + (BagTag(it).Length > 0 ? "\n" + BagTag(it) : "") + "\n按键：" + KeyBindTable.Find(it.Action).Name + " = " + KeyBinds.Table.LabelOf(it.Action);
                    if (BagBtn(new Rect(row.xMax - 200 * s, row.y + 3 * s, 100 * s, rh - 6 * s), _capAct == it.Action ? "按新键…" : KeyBinds.Label(it.Action), new Color(.5f, .8f, 1f))) BagBeginCapture(it.Action);
                    if (BagBtn(new Rect(row.xMax - 92 * s, row.y + 3 * s, 88 * s, rh - 6 * s), "卸下", new Color(.9f, .5f, .4f), canChange)) { var e = BagUnequip(it.Id); BagSay(e ?? "卸下 " + BagItemName(it, P)); }
                    y += rh + 4 * s;
                }
                y += 4 * s;
            }
            Hud.Text(new Rect(0, y, rw, 22 * s), "心法  " + P.Gongfa.Count + " / " + Sim.T.SLOTS.Gongfa, _bagS, GfColor); y += 22 * s;
            foreach (var g in new List<GongfaLv>(P.Gongfa))
            {
                Sim.T.GONGFA.TryGetValue(g.Id, out var d);
                var row = new Rect(0, y, rw, rh); Hud.Box(row, new Color(1, 1, 1, .05f)); Hud.Box(new Rect(row.x + 4 * s, row.y + 6 * s, 6 * s, rh - 12 * s), GfColor);
                Hud.Text(new Rect(row.x + 16 * s, row.y, 260 * s, rh), (d != null ? d.Name : g.Id) + " " + g.Lv + "层", _bagM, new Color(1f, .95f, .82f), TextAnchor.MiddleLeft);
                if (row.Contains(Event.current.mousePosition) && d != null) _bagHover = d.Name + " [" + d.Kind + "]  " + d.Desc;
                if (BagBtn(new Rect(row.xMax - 92 * s, row.y + 3 * s, 88 * s, rh - 6 * s), "卸下", new Color(.9f, .5f, .4f), canChange)) { var e = BagUnequip("gf:" + g.Id); BagSay(e ?? "卸下 " + (d != null ? d.Name : g.Id)); }
                y += rh + 4 * s;
            }
            GUI.EndScrollView();
        }

        void DrawBagKeys(Rect body, float s)
        {
            float rh = 30 * s, colW = (body.width - 24 * s) * .5f;
            var view = new Rect(body.x, body.y, body.width, body.height);
            int n0 = 0, n1 = 0; foreach (var a in KeyBindTable.Actions) if (a.Page == "基础操作") n0++; else n1++;
            _bagScrollK = GUI.BeginScrollView(view, _bagScrollK, new Rect(0, 0, view.width - 18 * s, Mathf.Max(view.height, (Mathf.Max(n0, n1) + 1) * (rh + 4 * s))));
            for (int c = 0; c < 2; c++)
            {
                string page = c == 0 ? "基础操作" : "法宝神通"; float x = c * (colW + 24 * s), y = 0;
                Hud.Text(new Rect(x, y, colW, 24 * s), page + (c == 0 ? "" : "（也可在「法宝神通」页每件旁边改）"), _bagS, new Color(1f, .9f, .6f)); y += 26 * s;
                foreach (var a in KeyBindTable.Actions)
                {
                    if (a.Page != page) continue;
                    var row = new Rect(x, y, colW - 20 * s, rh); Hud.Box(row, new Color(1, 1, 1, .04f));
                    Hud.Text(new Rect(row.x + 8 * s, row.y, row.width - 150 * s, rh), a.Name + (a.Ctx == BindCtx.Town ? "  · 山门" : a.Ctx == BindCtx.Fight ? "  · 战斗" : ""), _bagM, new Color(1f, .95f, .82f), TextAnchor.MiddleLeft);
                    if (BagBtn(new Rect(row.xMax - 136 * s, row.y + 3 * s, 132 * s, rh - 6 * s), _capAct == a.Id ? "按新键…" : KeyBinds.Table.LabelOf(a.Id), new Color(.5f, .8f, 1f))) BagBeginCapture(a.Id);
                    y += rh + 4 * s;
                }
            }
            GUI.EndScrollView();
            _bagHover = "改键：点按键，再按键盘键、鼠标键(左/右/中/侧键)或滚动滚轮；Esc 取消。只在山门生效与只在战斗生效的操作可以共用一个键。Esc、F2、Tab 为保留键。御剑调速固定用滚轮、方向键转视角，不可改。";
        }

        void DrawBagCapture(float s)
        {
            float W = Screen.width, H = Screen.height; var a = KeyBindTable.Find(_capAct); if (a == null) { _capAct = null; return; }
            var r = new Rect(W * .5f - 260 * s, H * .5f - 80 * s, 520 * s, 160 * s); Hud.Box(r, new Color(.04f, .04f, .06f, .98f)); Hud.Frame(r, new Color(.5f, .8f, 1f), 2);
            if (_capPending == null)
            {
                Hud.Text(new Rect(r.x, r.y + 20 * s, r.width, 30 * s), "为「" + a.Name + "」按下新键", _bagL, new Color(.85f, .95f, 1f), TextAnchor.MiddleCenter);
                Hud.Text(new Rect(r.x, r.y + 70 * s, r.width, 50 * s), "当前：" + KeyBinds.Table.LabelOf(a.Id) + "\n键盘 / 鼠标键 / 滚轮均可，Esc 取消", _bagS, new Color(.8f, .85f, .9f), TextAnchor.MiddleCenter);
            }
            else
            {
                var o = KeyBindTable.Find(_capConflict);
                Hud.Text(new Rect(r.x + 12 * s, r.y + 14 * s, r.width - 24 * s, 56 * s), KeyBindTable.Label(_capPending) + " 已被「" + (o != null ? o.Name : _capConflict) + "」占用。\n交换：「" + (o != null ? o.Name : "") + "」改用 " + KeyBinds.Label(a.Id), _bagM, new Color(1f, .85f, .6f), TextAnchor.MiddleCenter);
                if (BagBtn(new Rect(r.x + 60 * s, r.yMax - 54 * s, 160 * s, 38 * s), "交换", new Color(.5f, .8f, 1f))) BagResolve(true);
                if (BagBtn(new Rect(r.xMax - 220 * s, r.yMax - 54 * s, 160 * s, 38 * s), "取消", new Color(.9f, .5f, .4f))) BagResolve(false);
            }
        }

        /// <summary>AutoShot「bag ...」: open / close / tab N / equip id / unequip id(心法用 gf:id) / bind 动作 键码 / capture 动作 / swap / cancel / reset / info。</summary>
        public string BagShot(string[] a)
        {
            string c = a.Length > 1 ? a[1] : "info", res = "";
            if (c == "open") { if (!_bagOpen) BagOpenNow(); }
            else if (c == "close") { if (_bagOpen) BagClose(); }
            else if (c == "tab") _bagTab = int.Parse(a[2]);
            else if (c == "equip") res = BagEquip(a[2]) ?? "ok";
            else if (c == "unequip") res = BagUnequip(a[2]) ?? "ok";
            else if (c == "bind") res = BagTryBind(a[2], a[3]);
            else if (c == "capture") BagBeginCapture(a[2]);
            else if (c == "swap") BagResolve(true);
            else if (c == "cancel") BagResolve(false);
            else if (c == "reset") { KeyBinds.Table.ResetDefaults(); KeyBinds.Save(); }
            else if (c == "act") { res = Ctl.OnAct != null ? "net" : "none"; Ctl.OnAct?.Invoke(a[2]); }      // 模拟 Control.Do 发出的联机动作(如 wave+ / wave- / spell2+ / spell2-)
            else if (c == "do") { var Q = Local; if (Q != null) switch (a[2]) { case "xuefu": Sim.KeyXuefu(Q); break; case "xfn+": Sim.KeyXuefuCount(Q, 1); break; case "xfn-": Sim.KeyXuefuCount(Q, -1); break; case "panshu": Sim.KeyPanshu(Q); break; case "tiyun": Sim.KeyTiyun(Q); break; case "tiyundown": Q.Input.Down = true; Sim.KeyTiyun(Q); Q.Input.Down = false; break; case "jiangang": Sim.KeyJiangang(Q); break; case "nizhong": Sim.KeyNizhong(Q); break; case "hit": Sim.HurtActor(Q, Q.MaxHp * .5f, Q.Pos + new Vec3(0, 0, 5)); break; case "ling": Q.Ling = Q.MaxLing; break; case "gear": { var LL = Q.Loadout; LL.Xuefu = LL.Panshu = LL.Tiyun = LL.Jiangang = LL.Chantui = LL.Nizhong = true; LL.Blink = false; } break; case "ready": Sim.Ready = 0; break; case "lock": Sim.LockPress(Q); break; } res = "do " + a[2]; }      // 测试: 直接调 Sim 入口(单机), hit = 挨一下重击(试蝉蜕衣)
            else if (c == "nf") { var Q = Local; if (Q != null) { int bats = 0; foreach (var w in Sim.Weapons) if (w.Bat) bats++; res = "xuefuN=" + Q.XuefuN + " xuefuCd=" + Q.XuefuCd.ToString("0.0") + " bats=" + bats + " hp=" + Q.Hp.ToString("0") + " ling=" + Q.Ling.ToString("0") + " panT=" + Q.PanshuT.ToString("0.0") + " panCd=" + Q.PanshuCd.ToString("0.0") + " tiyunT=" + Q.TiyunT.ToString("0.00") + " tiyunCd=" + Q.TiyunCd.ToString("0.0") + " y=" + Q.Pos.Y.ToString("0.0") + " jgOn=" + Q.JgOn + " jgCap=" + Q.JgCap.ToString("0") + " chantui=" + Q.ChantuiT.ToString("0.0") + " nzT=" + Q.NizhongT.ToString("0.0") + " decoys=" + Q.Decoys.Count + " lock=" + (Q.Lock != null ? Q.Lock.Name : "-"); } }
            else if (c == "cd") { var Q = Local; if (Q != null) res = "waveCd=" + Q.WaveCd.ToString("0.0") + " palmCd=" + Q.PalmCd.ToString("0.0") + " beamCd=" + Q.BeamCd.ToString("0.0") + " mistCd=" + Q.MistCd.ToString("0.0") + " ling=" + Q.Ling.ToString("0") + " ready=" + Sim.Ready.ToString("0.0"); }
            else if (c == "clearsave") { var P0 = Local; if (P0 != null) PlayerPrefs.DeleteKey(BagKey(P0)); }
            var P = Local; string gear = P != null ? Gear.Serialize(P.Loadout, null) + " gf=" + string.Join(",", P.Gongfa.ConvertAll(x => x.Id + x.Lv).ToArray()) + " swords=" + P.Swords.Count + " orbs=" + P.Orbs.Count : "-";
            return "bag " + c + ": " + res + " open=" + _bagOpen + " lock=" + (BagLockReason() ?? "-") + " owned=" + string.Join(",", new List<string>(_bagOwned.Keys).ToArray()) + " gear=" + gear + " keys=" + KeyBinds.Table.Serialize() + " | ";
        }
    }
}
