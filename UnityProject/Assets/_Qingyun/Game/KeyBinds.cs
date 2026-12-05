using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.InputSystem.Controls;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 可改键位的 Unity 侧: 按 Core 的 KeyBindTable 读新 Input System。表存 PlayerPrefs「qy.keys.v1」(只存与默认不同的项)。
    /// 键码: Key 枚举名 / Mouse0-4 / WheelUp / WheelDown。长按/按住蓄力这类手势仍由 Sim 的 Press/Release 处理, 绑到哪个键就在哪个键上。
    /// </summary>
    public static class KeyBinds
    {
        public const string PrefKey = "qy.keys.v1";
        static KeyBindTable _t;
        public static KeyBindTable Table { get { if (_t == null) Load(); return _t; } }

        public static void Load() { string s = ""; try { s = PlayerPrefs.GetString(PrefKey, ""); } catch (Exception) { } _t = KeyBindTable.Parse(s); }
        public static void Save() { try { PlayerPrefs.SetString(PrefKey, Table.Serialize()); PlayerPrefs.Save(); } catch (Exception e) { Debug.LogWarning("[Qingyun] keys save: " + e.Message); } }

        /// <summary>技能栏/提示用的键名(只取主键)。</summary>
        public static string Label(string act) => KeyBindTable.Label(Table.Primary(act));

        static readonly Dictionary<string, Key> _keys = new Dictionary<string, Key>();
        static Key ToKey(string code)
        {
            if (!_keys.TryGetValue(code, out var k)) { if (!Enum.TryParse(code, out k)) k = Key.None; _keys[code] = k; }
            return k;
        }
        static ButtonControl Btn(Mouse m, string code)
        {
            switch (code) { case "Mouse0": return m.leftButton; case "Mouse1": return m.rightButton; case "Mouse2": return m.middleButton; case "Mouse3": return m.backButton; case "Mouse4": return m.forwardButton; }
            return null;
        }

        // 滚轮: 本帧/上帧有没有朝该方向滚(滚轮没有"松开", 用"上帧滚了这帧没滚"当松开, 免得按住类动作卡住)
        static int _wf = -1; static float _wNow, _wPrev;
        static void Wheel() { if (_wf == Time.frameCount) return; _wf = Time.frameCount; _wPrev = _wNow; var m = Mouse.current; _wNow = m != null ? m.scroll.ReadValue().y : 0; }
        static bool WheelOn(float v, string code) => code == "WheelUp" ? v > .01f : v < -.01f;

        enum Q { Pressed, Released, Held }
        static bool Test(string code, Q q)
        {
            if (code.StartsWith("Wheel")) { Wheel(); bool now = WheelOn(_wNow, code), prev = WheelOn(_wPrev, code); return q == Q.Pressed ? now : q == Q.Held ? now : (prev && !now); }
            if (code.StartsWith("Mouse")) { var m = Mouse.current; var b = m != null ? Btn(m, code) : null; if (b == null) return false; return q == Q.Pressed ? b.wasPressedThisFrame : q == Q.Released ? b.wasReleasedThisFrame : b.isPressed; }
            var kb = Keyboard.current; var k = ToKey(code); if (kb == null || k == Key.None) return false;
            var c = kb[k]; return q == Q.Pressed ? c.wasPressedThisFrame : q == Q.Released ? c.wasReleasedThisFrame : c.isPressed;
        }
        static bool Any(string act, Q q) { var l = Table.Codes(act); for (int i = 0; i < l.Count; i++) if (Test(l[i], q)) return true; return false; }

        public static bool Pressed(string act) => Any(act, Q.Pressed);
        public static bool Released(string act) => Any(act, Q.Released);
        public static bool Held(string act) => Any(act, Q.Held);
        /// <summary>该动作是否绑在鼠标键/滚轮上(鼠标未锁定时不触发, 同原来的左右中键)。</summary>
        public static bool UsesMouse(string act) { foreach (var c in Table.Codes(act)) if (c.StartsWith("Mouse") || c.StartsWith("Wheel")) return true; return false; }

        /// <summary>改键时: 本帧按下的任意键/鼠标键/滚轮(Esc 返回 "Escape", 由调用方当作取消)。</summary>
        public static string CaptureAny()
        {
            var kb = Keyboard.current;
            if (kb != null) foreach (var k in kb.allKeys) if (k != null && k.wasPressedThisFrame) return k.keyCode.ToString();
            var m = Mouse.current;
            if (m != null)
            {
                foreach (var c in new[] { "Mouse0", "Mouse1", "Mouse2", "Mouse3", "Mouse4" }) { var b = Btn(m, c); if (b != null && b.wasPressedThisFrame) return c; }
                float y = m.scroll.ReadValue().y; if (y > .01f) return "WheelUp"; if (y < -.01f) return "WheelDown";
            }
            return null;
        }
        public static bool AnyMouseHeld() { var m = Mouse.current; return m != null && (m.leftButton.isPressed || m.rightButton.isPressed || m.middleButton.isPressed); }
    }
}
