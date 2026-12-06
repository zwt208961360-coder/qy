using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>F2 开发面板(IMGUI): Tuning 表实时编辑(Get/Set/ApplyJson)、无敌、场景切换。数值保存到 PlayerPrefs qy_dev_tune。</summary>
    public class DevPanel
    {
        public bool Open; public Sim Sim; public Hud Hud; public Action<string> StartArena;
        Vector2 _scroll; string _filter = ""; string _json = "{\"MISC.DUR_PARRY\": 12}"; string _msg = "";
        readonly Dictionary<string, string> _edit = new Dictionary<string, string>();
        List<string> _paths;
        public const string PrefKey = "qy_dev_tune";
        float _fps; float _fpsT; int _fpsN;
        Tuning _defaults = Tuning.Default();

        static readonly string[] Misc = { "REFLECT_DMG", "BASE_RUN", "SWORD_SC", "DUR_PARRY", "DUR_BLOCK", "DUR_BODY", "DUR_CLASH_PARRY", "DUR_CLASH_KO", "DUR_CLASH_Y", "DOWN_T", "REGEN", "REGEN_DELAY", "REPAIR_T", "REPAIR_Q",
            "MELEE_RANGE", "MELEE_REACH", "MELEE_CONE", "MELEE_DMG", "MELEE_COST", "MELEE_CD", "MELEE_LUNGE", "MELEE_T", "MELEE_WEAR", "MELEE_CUT", "QI_RATIO", "QI_RATE", "QI_REGEN", "QI_DELAY", "QI_MOVE", "RIDER_SLOW_K", "RIDER_SLOW_T", "RIDER_REFLECT_LV", "RIDER_STAGGER", "AI_PERF_ERR", "GUARD_CD", "LOCK_R", "AI_ATK_RANGE" };
        static readonly string[] FabKeys = { "sword", "guard", "jade", "qi", "blink", "wave", "orb", "pofog", "palm", "cloudride", "ctrl", "mist" };
        static readonly string[] FabFields = { "Cost", "Dmg", "Speed", "Cd", "Win", "BlockK", "WearP", "WearN", "Hold", "Slow", "Pre", "R", "Dist", "Inv", "Hl", "Home", "Bind", "Disperse", "Dur", "Start", "Turn" };

        List<string> Paths()
        {
            if (_paths != null) return _paths;
            _paths = new List<string>();
            foreach (var m in Misc) _paths.Add("MISC." + m);
            foreach (var k in FabKeys) foreach (var f in FabFields) { if (Sim.T.Get("FABAO." + k + "." + f).HasValue && Sim.T.Get("FABAO." + k + "." + f).Value != 0) _paths.Add("FABAO." + k + "." + f); }
            _paths.Add("SKY.CEIL"); _paths.Add("SKY.WARN_Y"); _paths.Add("SKY.WIND_Y"); _paths.Add("SKY.BASE");
            for (int i = 0; i < Sim.T.REALMS.Count; i++) { _paths.Add("REALMS." + i + ".Hp"); _paths.Add("REALMS." + i + ".Ling"); _paths.Add("REALMS." + i + ".Spd"); _paths.Add("REALMS." + i + ".Qi"); }
            return _paths;
        }

        public void LoadSaved(Tuning t)
        {
            try { string j = PlayerPrefs.GetString(PrefKey, ""); if (!string.IsNullOrEmpty(j)) t.ApplyJson(j); } catch (Exception e) { Debug.LogWarning("[Qingyun] tune load: " + e.Message); }
        }

        void Save()
        {
            var sb = new System.Text.StringBuilder("{"); bool first = true;
            foreach (var p in Paths())
            {
                var cur = Sim.T.Get(p); var def = _defaults.Get(p);
                if (cur.HasValue && def.HasValue && Mathf.Abs(cur.Value - def.Value) > 1e-6f) { if (!first) sb.Append(','); first = false; sb.Append("\"" + p + "\":" + cur.Value.ToString("R", System.Globalization.CultureInfo.InvariantCulture)); }
            }
            sb.Append("}"); PlayerPrefs.SetString(PrefKey, sb.ToString()); PlayerPrefs.Save();
        }

        public void Draw()
        {
            _fpsN++; _fpsT += Time.unscaledDeltaTime; if (_fpsT > .5f) { _fps = _fpsN / _fpsT; _fpsN = 0; _fpsT = 0; }
            if (!Open || Sim == null) return;
            float w = Mathf.Min(520, Screen.width * .45f); var r = new Rect(10, 10, w, Screen.height - 20);
            Hud.Panel(r);
            GUILayout.BeginArea(new Rect(r.x + 8, r.y + 8, r.width - 16, r.height - 16));
            var lab = Hud.Label;
            GUILayout.Label("开发面板 (F2)   FPS " + _fps.ToString("0") + "   Actors " + Sim.Actors.Count + "  Weapons " + Sim.Weapons.Count, lab);
            GUILayout.BeginHorizontal();
            Sim.T.God = GUILayout.Toggle(Sim.T.God, "无敌", Skin());
            { bool v = GUILayout.Toggle(SenseView.Dev, "开发者视角(神识显示气血法力)", Skin()); if (v != SenseView.Dev) SenseView.Dev = v; }      // 只在改动时写 PlayerPrefs
            { bool v = GUILayout.Toggle(SenseView.Mortals, "神识显示凡人", Skin()); if (v != SenseView.Mortals) SenseView.Mortals = v; }
            if (GUILayout.Button("演武:木傀儡", Btn())) StartArena("puppet");
            if (GUILayout.Button("赵凌", Btn())) StartArena("zhaoling");
            if (GUILayout.Button("云海群战", Btn())) StartArena("cloudgroup");
            GUILayout.EndHorizontal();
            GUILayout.BeginHorizontal();
            GUILayout.Label("过滤", lab, GUILayout.Width(40)); _filter = GUILayout.TextField(_filter, GUILayout.Width(160));
            if (GUILayout.Button("应用到全员", Btn())) { Sim.ApplyTuning(); Save(); _msg = "已重算属性并保存"; }
            if (GUILayout.Button("还原默认", Btn())) { foreach (var p in Paths()) { var d = _defaults.Get(p); if (d.HasValue) Sim.T.Set(p, d.Value); } _edit.Clear(); Sim.ApplyTuning(); Save(); _msg = "已还原"; }
            GUILayout.EndHorizontal();
            _scroll = GUILayout.BeginScrollView(_scroll, GUILayout.Height(r.height - 230));
            foreach (var p in Paths())
            {
                if (_filter.Length > 0 && p.IndexOf(_filter, StringComparison.OrdinalIgnoreCase) < 0) continue;
                var cur = Sim.T.Get(p); if (!cur.HasValue) continue; var def = _defaults.Get(p);
                bool changed = def.HasValue && Mathf.Abs(def.Value - cur.Value) > 1e-6f;
                string txt; if (!_edit.TryGetValue(p, out txt)) txt = cur.Value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture);
                GUILayout.BeginHorizontal();
                var st = new GUIStyle(lab) { fontSize = 13 }; st.normal.textColor = changed ? new Color(1f, .8f, .3f) : new Color(.85f, .9f, .9f);
                GUILayout.Label(p, st, GUILayout.Width(w * .5f));
                string nt = GUILayout.TextField(txt, GUILayout.Width(80));
                if (nt != txt) { _edit[p] = nt; float v; if (float.TryParse(nt, System.Globalization.NumberStyles.Float, System.Globalization.CultureInfo.InvariantCulture, out v)) { Sim.T.Set(p, v); } }
                GUILayout.Label(def.HasValue ? "默认 " + def.Value.ToString("0.###", System.Globalization.CultureInfo.InvariantCulture) : "", st);
                GUILayout.EndHorizontal();
            }
            GUILayout.EndScrollView();
            GUILayout.Label("JSON 覆盖 (扁平路径或嵌套):", lab);
            _json = GUILayout.TextArea(_json, GUILayout.Height(54));
            GUILayout.BeginHorizontal();
            if (GUILayout.Button("应用 JSON", Btn())) { try { int n = Sim.T.ApplyJson(_json); Sim.ApplyTuning(); _edit.Clear(); Save(); _msg = "已应用 " + n + " 项" + (Sim.T.Unknown.Count > 0 ? "，未知: " + Sim.T.Unknown[Sim.T.Unknown.Count - 1] : ""); } catch (Exception e) { _msg = "JSON 错误: " + e.Message; } }
            if (GUILayout.Button("清除保存", Btn())) { PlayerPrefs.DeleteKey(PrefKey); _msg = "已清除"; }
            GUILayout.EndHorizontal();
            GUILayout.Label(_msg, lab);
            GUILayout.EndArea();
        }
        static GUIStyle Btn() { return GUI.skin.button; }
        static GUIStyle Skin() { return GUI.skin.toggle; }
    }
}
