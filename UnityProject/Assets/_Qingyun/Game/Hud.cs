using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>IMGUI 水墨金线风 HUD: 气血/法力/真气、法宝栏(冷却/耐久)、状态、高度、锁定/神识标记、对白、横幅、喊话、功法面板。</summary>
    public partial class Hud
    {
        public Sim Sim; public Camera Cam; public Func<Actor> Local;
        public bool ShowGongfa; public string TopText = ""; public bool Visible = true;
        // 对白
        List<DialogueLine> _dlg; int _dlgI; float _dlgT; Action _dlgDone; public bool InDialogue { get { return _dlg != null; } }
        // 文本状态
        string _banner = ""; float _bannerT; int _bannerGlow;
        string _bark = "", _barkWho = ""; float _barkT;
        string _hint = ""; float _hintT;
        public string BigMessage = ""; public string BigSub = "";
        float _fade; public float FadeTarget;

        static Texture2D W { get { return Texture2D.whiteTexture; } }
        GUIStyle _lbl, _big, _small, _title;
        static readonly Color Ink = new Color(.06f, .06f, .08f, .78f), Gold = new Color(.86f, .7f, .3f, 1f);

        void EnsureStyles()
        {
            if (_lbl != null) return;
            var f = Fonts.Cjk;
            _lbl = new GUIStyle { font = f, fontSize = 16, normal = { textColor = new Color(.95f, .92f, .82f) }, wordWrap = false };
            _small = new GUIStyle(_lbl) { fontSize = 12 };
            _big = new GUIStyle(_lbl) { fontSize = 56, alignment = TextAnchor.MiddleCenter, fontStyle = FontStyle.Bold };
            _title = new GUIStyle(_lbl) { fontSize = 22, alignment = TextAnchor.MiddleCenter };
        }
        public GUIStyle Label { get { EnsureStyles(); return _lbl; } }
        public GUIStyle Small { get { EnsureStyles(); return _small; } }
        public GUIStyle Title { get { EnsureStyles(); return _title; } }
        public GUIStyle Big { get { EnsureStyles(); return _big; } }
        // 可变字号/换行的派生样式: 每个基础样式缓存一份, 调用时只改 fontSize/wordWrap(免每帧 new GUIStyle)
        readonly Dictionary<GUIStyle, GUIStyle> _var = new Dictionary<GUIStyle, GUIStyle>();
        public GUIStyle Sized(GUIStyle b, int fontSize, bool wrap)
        {
            EnsureStyles(); GUIStyle v; if (!_var.TryGetValue(b, out v)) { v = new GUIStyle(b); _var[b] = v; }
            v.fontSize = fontSize; v.wordWrap = wrap; return v;
        }

        public static void Box(Rect r, Color c) { var o = GUI.color; GUI.color = c; GUI.DrawTexture(r, W); GUI.color = o; }
        public static void Frame(Rect r, Color c, float t = 1.5f)
        {
            Box(new Rect(r.x, r.y, r.width, t), c); Box(new Rect(r.x, r.yMax - t, r.width, t), c); Box(new Rect(r.x, r.y, t, r.height), c); Box(new Rect(r.xMax - t, r.y, t, r.height), c);
        }
        public static void Panel(Rect r) { Box(r, Ink); Frame(r, Gold, 1.5f); }
        public void Text(Rect r, string s, GUIStyle st, Color c, TextAnchor a = TextAnchor.UpperLeft)
        {
            // 只在 Repaint 时画(Label 不占控件 ID, 其他事件里画了也看不见); 临时改样式对齐/颜色再还原, 不再每次 new GUIStyle
            if (Event.current == null || Event.current.type != EventType.Repaint || string.IsNullOrEmpty(s)) return;
            EnsureStyles(); var oa = st.alignment; var oc = st.normal.textColor;
            st.alignment = a; st.normal.textColor = new Color(0, 0, 0, c.a * .8f); GUI.Label(new Rect(r.x + 1.5f, r.y + 1.5f, r.width, r.height), s, st);
            st.normal.textColor = c; GUI.Label(r, s, st);
            st.alignment = oa; st.normal.textColor = oc;
        }
        void Bar(Rect r, float f, Color c, string label)
        {
            Box(r, new Color(0, 0, 0, .6f)); Box(new Rect(r.x + 2, r.y + 2, (r.width - 4) * Mathf.Clamp01(f), r.height - 4), c); Frame(r, Gold, 1);
            Text(new Rect(r.x + 6, r.y - 1, r.width, r.height), label, _small, Color.white, TextAnchor.MiddleLeft);
        }

        // -------------------- 触发 --------------------
        public void ShowBanner(string s, int glow) { _banner = s; _bannerT = 1.8f; _bannerGlow = glow; }
        public void ShowBark(string who, string text) { _barkWho = who; _bark = text; _barkT = 4.5f; }
        public void ShowHint(string s, float t) { _hint = s; _hintT = t <= 0 ? 2f : t; }
        public void StartDialogue(List<DialogueLine> lines, Action done)
        {
            if (lines == null || lines.Count == 0) { if (done != null) done(); return; }
            _dlg = lines; _dlgI = 0; _dlgT = 0; _dlgDone = done; PlayLine();
        }
        void PlayLine() { var l = _dlg[_dlgI]; if (GameAudio.Instance != null) GameAudio.Instance.PlayVoice(l.Who, l.Text); }
        public void AdvanceDialogue()
        {
            if (_dlg == null) return;
            var l = _dlg[_dlgI]; int shown = Mathf.FloorToInt(_dlgT * 28);
            if (shown < l.Text.Length) { _dlgT = 999; return; }
            _dlgI++; _dlgT = 0;
            if (_dlgI >= _dlg.Count) { var d = _dlgDone; _dlg = null; _dlgDone = null; if (GameAudio.Instance != null) GameAudio.Instance.StopVoice(); if (d != null) d(); }
            else PlayLine();
        }

        /// <summary>跳过整段对白(Tab / Esc / 点“跳过”)。</summary>
        public void SkipDialogue()
        {
            if (_dlg == null) return;
            var d = _dlgDone; _dlg = null; _dlgDone = null; if (GameAudio.Instance != null) GameAudio.Instance.StopVoice(); if (d != null) d();
        }
        public void Tick(float dt)
        {
            if (_bannerT > 0) _bannerT -= dt; if (_barkT > 0) _barkT -= dt; if (_hintT > 0) _hintT -= dt;
            if (_dlg != null)
            {
                _dlgT += dt; var kb = Keyboard.current; var m = Mouse.current;
                if (kb != null && (kb[Key.Tab].wasPressedThisFrame || kb[Key.Escape].wasPressedThisFrame)) { SkipDialogue(); return; }
                if (kb != null && (kb[Key.Space].wasPressedThisFrame || kb[Key.Enter].wasPressedThisFrame || kb[Key.E].wasPressedThisFrame) || (m != null && m.leftButton.wasPressedThisFrame)) AdvanceDialogue();
            }
            _fade = Mathf.MoveTowards(_fade, FadeTarget, dt * 2.2f);
        }
        public bool FadedOut { get { return _fade >= .99f; } }

        // -------------------- 绘制 --------------------
        public void Draw(bool fighting)
        {
            EnsureStyles(); float W0 = Screen.width, H0 = Screen.height; float s = Mathf.Clamp(H0 / 900f, .7f, 1.6f);
            // HUD 纯绘制(不占控件 ID), 非 Repaint 事件只需处理对白「跳过」按钮的点击, 免得每帧多跑几遍拼字符串
            if (Event.current != null && Event.current.type != EventType.Repaint) { if (_dlg != null) DrawDialogue(W0, H0, s); return; }
            var P = Local != null ? Local() : null;
            if (Visible && P != null && Sim != null && fighting) DrawFight(P, W0, H0, s);
            if (Visible) DrawStructures(s);      // 建筑名 + 耐久条(Hud.Structures.cs)
            DrawFormation(fighting, W0, H0, s);  // 血池大阵: 耐久条 + 元婴倒计时 + 降临横幅(Hud.Formation.cs)
            float hintY = 70 * s;      // 邪道线顶部目标面板(Hud.Evil.cs, 顶 8s, 高 38s + 24s × 行数)之下, 免得与提示叠字
            if (Sim != null && Sim.EvilFight && fighting) hintY = (8 + 38 + 24 * (Sim.FightKind == "evil_temple" ? 5 : Sim.FightKind == "evil_palace" ? 2 + Sim.EvilTargets.Count : 2) + 6) * s;      // 古修洞府: 追兵赶到后面板变高(与 Hud.Evil.cs 行数一致)
            if (_hintT > 0 && _hint.Length > 0) Text(new Rect(0, hintY, W0, 30), _hint, _title, new Color(1f, .93f, .7f, Mathf.Clamp01(_hintT)), TextAnchor.MiddleCenter);
            if (TopText.Length > 0) Text(new Rect(0, 10, W0, 30), TopText, _title, new Color(.95f, .9f, .75f), TextAnchor.MiddleCenter);
            if (_bannerT > 0 && _banner.Length > 0)
            {
                float a = Mathf.Clamp01(_bannerT / .5f) * Mathf.Clamp01((1.8f - _bannerT) / .15f);
                DrawTitleCard(W0, H0, s, _banner, a, _bannerGlow > 0);      // 墨带 + 金线标题卡(Hud.Polish.cs)
            }
            if (_barkT > 0 && _bark.Length > 0 && _dlg == null)
            {
                var r = new Rect(W0 * .5f - 330 * s, H0 - 210 * s, 660 * s, 52 * s); Panel(r);
                Text(new Rect(r.x + 12, r.y + 4, r.width - 24, r.height - 8), (_barkWho.Length > 0 ? _barkWho + "：" : "") + _bark, _lbl, new Color(1f, .96f, .85f, Mathf.Clamp01(_barkT)));
            }
            if (BigMessage.Length > 0)
            {
                Box(new Rect(0, 0, W0, H0), new Color(0, 0, 0, .55f));
                Text(new Rect(0, H0 * .35f, W0, 100), BigMessage, _big, new Color(.95f, .85f, .5f), TextAnchor.MiddleCenter);
                Text(new Rect(0, H0 * .35f + 100, W0, 40), BigSub, _title, new Color(.9f, .9f, .9f), TextAnchor.MiddleCenter);
            }
            if (_dlg != null) DrawDialogue(W0, H0, s);
            if (ShowGongfa && P != null && Sim != null) DrawGongfa(P, W0, H0, s);
            if (_fade > .001f) Box(new Rect(0, 0, W0, H0), new Color(0, 0, 0, _fade));
        }

        void DrawDialogue(float W0, float H0, float s)
        {
            DrawDialogueShade(W0, H0, s);      // 底部渐暗(Hud.Polish.cs)
            var l = _dlg[_dlgI]; var r = new Rect(W0 * .5f - 420 * s, H0 - 200 * s, 840 * s, 170 * s); Box(r, new Color(.035f, .035f, .05f, .88f)); Frame(r, Gold, 1.5f); Frame(new Rect(r.x + 5 * s, r.y + 5 * s, r.width - 10 * s, r.height - 10 * s), new Color(.86f, .7f, .3f, .28f), 1f);
            if (l.Who.Length > 0) { var nr = new Rect(r.x + 16, r.y - 18 * s, 170 * s, 36 * s); Box(nr, new Color(.15f, .1f, .08f, .97f)); Frame(nr, Gold); Text(nr, l.Who, Sized(_title, Mathf.RoundToInt(19 * s), false), new Color(1f, .85f, .5f), TextAnchor.MiddleCenter); }
            int shown = Mathf.Min(l.Text.Length, Mathf.FloorToInt(_dlgT * 28));
            var st = Sized(_lbl, Mathf.RoundToInt(20 * s), true);
            Text(new Rect(r.x + 24, r.y + 24, r.width - 48, r.height - 40), l.Text.Substring(0, shown), st, new Color(.97f, .94f, .86f));
            Text(new Rect(r.xMax - 180, r.yMax - 28, 170, 22), shown >= l.Text.Length ? "▼" : "", _small, new Color(.8f, .8f, .7f), TextAnchor.MiddleRight);
            var sk = new Rect(r.xMax - 118 * s, r.y - 34 * s, 118 * s, 28 * s); bool hov = sk.Contains(Event.current.mousePosition);
            Box(sk, hov ? new Color(.3f, .2f, .08f, .95f) : new Color(.06f, .06f, .08f, .8f)); Frame(sk, Gold, hov ? 2.2f : 1.2f); Text(sk, "跳过剧情 [Tab]", _small, new Color(1f, .93f, .75f), TextAnchor.MiddleCenter);
            if (hov && Event.current.type == EventType.MouseDown && Event.current.button == 0) { Event.current.Use(); SkipDialogue(); }
        }

        void DrawGongfa(Actor P, float W0, float H0, float s)
        {
            var r = new Rect(W0 - 360 * s, 90 * s, 340 * s, 60 + P.Gongfa.Count * 70); Panel(r);
            Text(new Rect(r.x, r.y + 6, r.width, 28), "功法  (B 关闭)", _title, new Color(1f, .88f, .5f), TextAnchor.MiddleCenter);
            Text(new Rect(r.x + 12, r.y + 36, r.width, 20), Sim.RealmLabel(P), _small, new Color(.85f, .9f, 1f));
            float y = r.y + 60;
            foreach (var g in P.Gongfa)
            {
                GongfaDef d; if (!Sim.T.GONGFA.TryGetValue(g.Id, out d)) continue;
                Text(new Rect(r.x + 12, y, r.width - 24, 22), d.Name + "  " + g.Lv + "层  [" + d.Kind + "]", _lbl, new Color(1f, .93f, .75f));
                var ds = Sized(_small, _small.fontSize, true); Text(new Rect(r.x + 12, y + 22, r.width - 24, 44), d.Desc + (string.IsNullOrEmpty(d.Perf) ? "" : "\n" + d.Perf), ds, new Color(.8f, .85f, .85f));
                y += 70;
            }
        }

        void DrawFight(Actor P, float W0, float H0, float s)
        {
            // 左上: 名字/境界 + 三条
            float x = 20 * s, y = 16 * s, bw = 300 * s, bh = 20 * s;
            Text(new Rect(x, y, bw, 22), P.Name + "  ·  " + Sim.RealmLabel(P), _lbl, new Color(1f, .93f, .75f)); y += 26 * s;
            if(Sim.FightKind=="town_blood_pit") { CountMortals(); Text(new Rect(x,y,bw+180*s,20*s),"城中凡人 存活 "+_mAlive+" · 获救 "+_mRescued+" · 死亡 "+_mDead,_small,new Color(1f,.82f,.68f)); y+=20*s; }
            Bar(new Rect(x, y, bw, bh), P.MaxHp > 0 ? P.Hp / P.MaxHp : 0, new Color(.8f, .2f, .2f), "气血 " + Mathf.CeilToInt(P.Hp) + "/" + Mathf.CeilToInt(P.MaxHp)); y += bh + 4;
            Bar(new Rect(x, y, bw, bh), P.MaxLing > 0 ? P.Ling / P.MaxLing : 0, P.Dry ? new Color(.5f, .5f, .5f) : new Color(.25f, .45f, .95f), "法力 " + Mathf.CeilToInt(P.Ling) + "/" + Mathf.CeilToInt(P.MaxLing)); y += bh + 4;
            if (P.MaxQi > 0) { Bar(new Rect(x, y, bw, bh * .8f), P.Qi / P.MaxQi, new Color(.3f, .8f, .85f), "真气 " + Mathf.CeilToInt(P.Qi) + "/" + Mathf.CeilToInt(P.MaxQi)); y += bh; }
            // 状态
            float cx = x; y += 6;
            Chip(ref cx, y, "腾云", P.Fly && !P.CloudBroken, new Color(.5f, .85f, 1f));
            Chip(ref cx, y, "神识", Sim.Assist, P.Dis ? new Color(1f, .6f, .3f) : new Color(.5f, 1f, .6f));
            Chip(ref cx, y, "束缚", P.Bind > 0, new Color(1f, .4f, .4f));
            Chip(ref cx, y, "云散", P.CloudBroken, new Color(1f, .8f, .4f));
            Chip(ref cx, y, "云中", P.InMist != null, new Color(.8f, .9f, 1f));
            Chip(ref cx, y, "罡风", P.Fly && P.Pos.Y >= Sim.T.SKY.WARN_Y, new Color(1f, .35f, .35f));
            Chip(ref cx, y, "迟滞", P.RecallSlow > 0, new Color(.8f, .6f, 1f));
            Chip(ref cx, y, "枯竭", P.Dry, new Color(.7f, .7f, .7f));
            Chip(ref cx, y, "硬直", P.Stagger > 0, new Color(1f, .7f, .5f));
            Chip(ref cx, y, "着火", P.WxBurnT > 0, new Color(1f, .45f, .15f));
            Chip(ref cx, y, "湿", P.WxWetT > 0, new Color(.4f, .7f, 1f));
            Chip(ref cx, y, "定身", P.RootT > 0, new Color(.35f, .9f, .45f));
            Chip(ref cx, y, "照见", P.WxLitT > 0, new Color(1f, .82f, .38f));
            Chip(ref cx, y, "禁飞", GxNoFly(P), new Color(1f, .75f, .45f));      // 观星楼阁内不能飞(Hud.Wuxing.cs)
            if (Sim.Assist && !P.Dis) Text(new Rect(x, y + 26, bw, 18), "神识范围 " + Mathf.RoundToInt(Sim.SenseRange(P)) + " 米", _small, new Color(.55f, 1f, .7f));
            // 高度
            string zone = Sim.T.SKY.Zone(P.Pos.Y); var lay = Sim.T.SKY.LayerAt(P.Pos.Y);
            Text(new Rect(W0 - 220 * s, H0 - 60 * s, 200 * s, 24), "高度 " + Mathf.RoundToInt(P.Pos.Y) + " m" + (lay != null ? "  " + lay.Name : ""), _lbl, zone == "wind" ? new Color(1f, .3f, .3f) : zone == "warn" ? new Color(1f, .8f, .3f) : new Color(.9f, .95f, 1f), TextAnchor.MiddleRight);
            // 法宝栏
            DrawSkillBar(P, W0, H0, s);
            // 标记
            DrawMarkers(P, s);
            DrawXindeng(P, W0, H0, s);      // 心灯庙: 神通冷却 / 身法被镇(Hud.Xindeng.cs)
            DrawNewFabao(P, W0, H0, s);     // 新法宝: 被判书指向的箭头 / 提示(Hud.NewFabao.cs)
            DrawFengyu(P, W0, H0, s);       // 风雨楼: 飘摇 / 幽冥刺蓄力环 / 羽灯 / 听雨蓄势(Hud.Fengyu.cs)
            DrawWuxing(P, W0, H0, s);       // 五行: 准星旁的「土/木/金/水/火」; 观星楼: 阁内禁飞 / 机关柱提示(Hud.Wuxing.cs)
            if (Sim.Mode == GameMode.Dead || P.Dead) { Text(new Rect(0, H0 * .4f, W0, 100), "败", _big, new Color(.9f, .2f, .2f), TextAnchor.MiddleCenter); Text(new Rect(0, H0 * .4f + 90, W0, 30), "按 R 重来", _title, Color.white, TextAnchor.MiddleCenter); }
            if (Sim.Ready > 0) Text(new Rect(0, H0 * .3f, W0, 80), Mathf.CeilToInt(Sim.Ready).ToString(), _big, new Color(1f, .9f, .6f, .8f), TextAnchor.MiddleCenter);
            if (P.CtlW != null) Text(new Rect(0, H0 - 120 * s, W0, 26), "御剑 · 速度 ×" + (P.CtlW.Ctl != null ? P.CtlW.Ctl.Wh.ToString("0.00") : "1") + "  滚轮调速 · " + KeyBinds.Label("rmb") + "收剑", _lbl, new Color(.8f, .95f, 1f), TextAnchor.MiddleCenter);
        }

        int _mAlive, _mRescued, _mDead;
        void CountMortals()      // 同 Sim.MortalAlive/Rescued/Dead, 但不走 FindAll 分配列表
        {
            _mAlive = _mRescued = _mDead = 0; var ms = Sim.Mortals;
            for (int i = 0; i < ms.Count; i++) { var st = ms[i].State; if (st == MortalState.Hide || st == MortalState.Cower || st == MortalState.Flee) _mAlive++; else if (st == MortalState.Rescued) _mRescued++; else if (st == MortalState.Dead) _mDead++; }
        }

        void Chip(ref float x, float y, string t, bool on, Color c)
        {
            if (!on) return; var r = new Rect(x, y, 46, 22); Box(r, new Color(c.r * .3f, c.g * .3f, c.b * .3f, .85f)); Frame(r, c, 1); Text(r, t, _small, c, TextAnchor.MiddleCenter); x += 50;
        }

        struct Slot { public string Key, Name; public float Cd, CdMax, Dur; public bool Has, Active; public string Sub; public Color Tint; }      // Tint.a &gt; 0: 名字与底条用这个颜色(五行格)

        readonly List<Slot> _slots = new List<Slot>(12);
        void DrawSkillBar(Actor P, float W0, float H0, float s)
        {
            var L = P.Loadout; var T = Sim.T; var slots = _slots; slots.Clear();
            var atk = Sim.AtkList(P); int ready = 0; foreach (var w in atk) if (w.State == WState.Orbit && !w.Broken) ready++;
            slots.Add(new Slot { Key = KeyBinds.Label("lmb"), Name = L.Swords > 0 ? (L.Pestle ? "金刚杵" : "飞剑") : "控水珠", Has = atk.Count > 0, Sub = ready + "/" + atk.Count, Cd = P.SwordCd, CdMax = .4f, Dur = atk.Count > 0 ? AvgQ(atk) : 1 });
            slots.Add(new Slot { Key = KeyBinds.Label("rmb"), Name = Sects.GuardName(P), Has = L.Guard, Active = P.ShieldUp && P.DefKind == DefKind.Sword, Cd = P.ShieldCd, CdMax = T.MISC.GUARD_CD, Dur = P.Def.Shield.Q, Sub = P.Def.Shield.Broken ? "损毁" : "" });
            slots.Add(new Slot { Key = KeyBinds.Label("jade"), Name = "玉盾", Has = L.Jade, Active = P.ShieldUp && P.DefKind == DefKind.Jade, Cd = P.ShieldCd, CdMax = T.MISC.GUARD_CD, Dur = P.Def.Jade.Q, Sub = P.Def.Jade.Broken ? "损毁" : "" });
            slots.Add(new Slot { Key = KeyBinds.Label("qishield"), Name = "黑煞", Has = L.Qi, Active = P.ShieldUp && P.DefKind == DefKind.Qi, Cd = P.ShieldCd, CdMax = T.MISC.GUARD_CD, Dur = P.Def.Qi.Q, Sub = P.Def.Qi.Broken ? "损毁" : "" });
            if (!L.Piaoyao) slots.Add(new Slot { Key = KeyBinds.Label("blink"), Name = "人剑合一", Has = L.Blink, Active = P.MergeT > 0, Cd = P.MergeT > 0 ? 0 : P.BlinkCd, CdMax = Sim.MergeCd, Dur = P.MergeMax > 0 ? P.MergeT / P.MergeMax : 1, Sub = P.MergeT > 0 ? P.MergeT.ToString("0.0") + "秒 ×" + P.MergeK.ToString("0.0") : "" });
            slots.Add(new Slot { Key = KeyBinds.Label("wave"), Name = "剑气", Has = L.Wave, Cd = P.WaveCd, CdMax = T.Wave.Cd, Dur = 1, Sub = "30" });
            int xk = Sim.XSkill(P); ChandingFx.Get();      // 禅定罩特效层(任何人都可能撑罩)
            if (xk == 2) { ChandingBubble cb = null; foreach (var b in Sim.Bubbles) if (b.On && b.Owner == P) { cb = b; break; } slots.Add(new Slot { Key = KeyBinds.Label("mist"), Name = "禅定", Has = L.Mist, Active = cb != null, Cd = P.MistCd, CdMax = Sim.ChandingCd, Dur = cb != null ? cb.Hp / cb.MaxHp : 1, Sub = cb != null ? cb.Life.ToString("0.0") + "秒" : "0" }); }
            else if (xk == 3) slots.Add(new Slot { Key = KeyBinds.Label("mist"), Name = "蛰伏", Has = L.Mist, Active = P.ZhefuT > 0, Cd = P.ZhefuT > 0 ? 0 : P.MistCd, CdMax = Sim.ZhefuCd, Dur = P.ZhefuT > 0 ? P.ZhefuT / Sim.ZhefuDur : 1, Sub = P.ZhefuT > 0 ? P.ZhefuT.ToString("0.0") + "秒" : "0" });
            else if (xk == 1) slots.Add(new Slot { Key = KeyBinds.Label("mist"), Name = "调息", Has = L.Mist, Active = P.TiaoxiT > 0, Cd = P.TiaoxiT > 0 ? 0 : P.MistCd, CdMax = Sim.TiaoxiCd, Dur = P.TiaoxiT > 0 ? P.TiaoxiT / Sim.TiaoxiDur : 1, Sub = P.TiaoxiT > 0 ? P.TiaoxiT.ToString("0.0") + "秒" : "0" });
            else slots.Add(new Slot { Key = KeyBinds.Label("mist"), Name = "聚云", Has = L.Mist, Cd = P.MistCd, CdMax = T.MistF.Cd, Dur = 1, Sub = "0" });
            slots.Add(new Slot { Key = KeyBinds.Label("spell1"), Name = L.Nianhua ? "拈花指" : "五行妙诀", Has = L.Pofog > 0 || L.Nianhua, Cd = P.BeamCd, CdMax = L.Nianhua ? T.Finger.Cd : T.Pofog.Cd, Dur = 1 });
            slots.Add(new Slot { Key = KeyBinds.Label("spell2"), Name = "五行掌诀", Has = L.Palm, Cd = P.PalmCd, CdMax = T.Palm.Cd, Dur = 1 });
            if (L.Blood) slots.Add(new Slot { Key = KeyBinds.Label("blood"), Name = "汲血", Has = true, Active = P.BloodT > 0, Cd = P.BloodT > 0 ? 0 : P.BloodCd, CdMax = Sim.BloodCooldown, Dur = P.BloodT > 0 ? P.BloodT / Sim.BloodDuration : 1, Sub = "26" });
            AddNewFabaoSlots(P, L, T);      // 新法宝六件(Hud.NewFabao.cs)
            AddFuluSlots(P, L);             // 符箓两派: 召将/立契 + 五雷符/勾魂符(Hud.Fulu.cs)
            AddWuxingSlot(P);               // 基础五行诀(Hud.Wuxing.cs)
            slots.Add(new Slot { Key = KeyBinds.Label("qichan"), Name = "转真气", Has = true, Active = P.Input.QiChannel, Dur = 1 });
            float sw = Mathf.Min(62 * s, (W0 - 24) / slots.Count - 6 * s), gap = 6 * s; float total = slots.Count * (sw + gap) - gap; float x = (W0 - total) * .5f, y = H0 - 90 * s;
            foreach (var sl in slots)
            {
                var r = new Rect(x, y, sw, 70 * s); Box(r, sl.Has ? new Color(.05f, .05f, .08f, .8f) : new Color(.05f, .05f, .05f, .4f)); Frame(r, sl.Active ? new Color(1f, .95f, .5f) : sl.Has ? Gold : new Color(.4f, .4f, .4f), sl.Active ? 3 : 1.2f);
                Text(new Rect(r.x + 3, r.y + 2, r.width, 16), sl.Key, _small, new Color(.7f, .85f, 1f));
                bool tinted = sl.Tint.a > 0;
                Text(new Rect(r.x, r.y + 20 * s, r.width, 22), sl.Name, tinted ? _lbl : _small, tinted ? sl.Tint : sl.Has ? new Color(1f, .95f, .8f) : new Color(.5f, .5f, .5f), TextAnchor.MiddleCenter);
                if (!string.IsNullOrEmpty(sl.Sub)) Text(new Rect(r.x - 6 * s, r.y + 40 * s, r.width + 12 * s, 16), sl.Sub, _small, new Color(.85f, .85f, .85f), TextAnchor.MiddleCenter);
                if (sl.Has && sl.CdMax > 0 && sl.Cd > 0) Box(new Rect(r.x, r.y + r.height * (1 - Mathf.Clamp01(sl.Cd / sl.CdMax)), r.width, r.height * Mathf.Clamp01(sl.Cd / sl.CdMax)), new Color(0, 0, 0, .55f));
                if (sl.Has && tinted) { Box(new Rect(r.x + 4, r.yMax - 10, r.width - 8, 6), new Color(0, 0, 0, .6f)); Box(new Rect(r.x + 4, r.yMax - 10, (r.width - 8) * Mathf.Clamp01(sl.Dur), 6), sl.Tint); }      // 五行格: 能量量填充条
                else if (sl.Has) { Box(new Rect(r.x + 4, r.yMax - 8, r.width - 8, 4), new Color(0, 0, 0, .6f)); Box(new Rect(r.x + 4, r.yMax - 8, (r.width - 8) * Mathf.Clamp01(sl.Dur), 4), Color.Lerp(new Color(1f, .3f, .2f), new Color(.5f, 1f, .6f), sl.Dur)); }
                x += sw + gap;
            }
        }
        static float AvgQ(List<Weapon> l) { float q = 0; foreach (var w in l) q += w.Q; return l.Count > 0 ? q / l.Count : 1; }

        Vector2 ToScreen(Vec3 p, out bool front)
        {
            var v = Cam.WorldToScreenPoint(U.V(p)); front = v.z > 0.1f; return new Vector2(v.x, Screen.height - v.y);
        }

        void DrawMarkers(Actor P, float s)
        {
            if (Cam == null) return;
            bool sense = Sim.Assist && !P.Dis;
            // 锁定
            if (P.Lock != null)
            {
                bool f; var sp = ToScreen(P.Lock.Chest, out f);
                if (f) { var r = new Rect(sp.x - 22, sp.y - 22, 44, 44); Frame(r, new Color(1f, .35f, .25f), 2.5f); Text(new Rect(sp.x - 60, sp.y + 24, 120, 20), "锁定 " + P.Lock.Name + " " + Mathf.RoundToInt(P.Lock.Chest.DistanceTo(P.Chest)) + "m", _small, new Color(1f, .6f, .5f), TextAnchor.MiddleCenter); }
            }
            // 御剑视角: 屏幕中心准星 + 吸附目标(Sim.CtlAssistTarget)标记; P.Lock 的锁定框照旧画在上面
            if (P.CtlW != null)
            {
                float cx = Screen.width * .5f, cy = Screen.height * .5f, k = 10 * s; var cc = new Color(.85f, .95f, 1f, .9f);
                Box(new Rect(cx - k, cy - 1, k * .6f, 2), cc); Box(new Rect(cx + k * .4f, cy - 1, k * .6f, 2), cc); Box(new Rect(cx - 1, cy - k, 2, k * .6f), cc); Box(new Rect(cx - 1, cy + k * .4f, 2, k * .6f), cc);
                var at = Sim.CtlAssistTarget(P, P.CtlW);
                if (at != null && !at.Dead)
                {
                    bool f; var sp = ToScreen(at.Chest, out f);
                    if (f)
                    {
                        float a = 16 * s + Mathf.Sin(Time.time * 8) * 2 * s, t = 2f, l = 7 * s; var c = new Color(.5f, 1f, .85f, .95f);
                        foreach (var sx in new[] { -1, 1 }) foreach (var sy in new[] { -1, 1 })
                        { float x0 = sp.x + sx * a, y0 = sp.y + sy * a; Box(new Rect(sx < 0 ? x0 : x0 - l, y0 - t * .5f, l, t), c); Box(new Rect(x0 - t * .5f, sy < 0 ? y0 : y0 - l, t, l), c); }
                        Text(new Rect(sp.x - 60, sp.y - a - 20 * s, 120, 18), "吸附 " + at.Name, _small, c, TextAnchor.MiddleCenter);
                    }
                }
            }
            if (!sense) return;
            // 神识(策划 2026-12-06 改): 范围内的人(含云雾/障碍后)只显示姓名; 敌方轮廓由 ActorView 高亮。凡人默认不显示(SenseView.Mortals)。
            // 气血 / 法力 / 真气条只在 F2 开发者视角(SenseView.Dev, 或 F2 面板开着)时画。
            bool bars = SenseView.Bars;
            for (int i = 0; i < Sim.Actors.Count; i++)
            {
                var B = Sim.Actors[i]; if (B == P || !SenseView.Shows(B) || !Sim.SenseSees(P, B)) continue;
                bool f; var sp = ToScreen(B.Chest + new Vec3(0, 1.45f, 0), out f); if (!f || sp.x < -160 || sp.x > Screen.width + 160 || sp.y < -60 || sp.y > Screen.height + 140) continue;      // 画面外的名牌不画(GUI 照样会算排版)
                bool ally = B.Team == P.Team; var c = ally ? new Color(.5f, 1f, .6f) : new Color(1f, .45f, .4f);
                float w = 96 * s, x0 = sp.x - w * .5f, y0 = sp.y - 40 * s;
                if (!bars) { Text(new Rect(x0 - 30, y0, w + 60, 18 * s), B.Name, _small, c, TextAnchor.MiddleCenter); continue; }
                Text(new Rect(x0 - 30, y0 - 20 * s, w + 60, 18 * s), B.Name + " · " + Sim.RealmLabel(B) + "  " + Mathf.RoundToInt(B.Chest.DistanceTo(P.Chest)) + "m", _small, c, TextAnchor.MiddleCenter);
                Box(new Rect(x0 - 1, y0 - 1, w + 2, 14 * s + 2), new Color(0, 0, 0, .55f));
                Box(new Rect(x0, y0, w * Mathf.Clamp01(B.MaxHp > 0 ? B.Hp / B.MaxHp : 0), 6 * s), ally ? new Color(.35f, .9f, .5f) : new Color(.85f, .2f, .2f));
                Box(new Rect(x0, y0 + 6 * s, w * Mathf.Clamp01(B.MaxLing > 0 ? B.Ling / B.MaxLing : 0), 4 * s), B.Dry ? new Color(.5f, .5f, .5f) : new Color(.25f, .45f, .95f));
                if (B.MaxQi > 0) Box(new Rect(x0, y0 + 10 * s, w * Mathf.Clamp01(B.Qi / B.MaxQi), 3 * s), new Color(.3f, .8f, .85f));
            }
            // 来剑威胁
            for (int i = 0; i < P.NThr && i < P.Threats.Count; i++)
            {
                var t = P.Threats[i]; if (t.Blind) continue; bool f; var sp = ToScreen(t.Pos, out f); if (!f) continue;
                var col = t.Eta < .5f ? new Color(1f, .3f, .2f) : new Color(1f, .8f, .3f);
                Frame(new Rect(sp.x - 10, sp.y - 10, 20, 20), col, 2); Text(new Rect(sp.x - 30, sp.y + 10, 60, 16), t.Eta.ToString("0.0") + "s", _small, col, TextAnchor.MiddleCenter);
            }
        }
    }
}
