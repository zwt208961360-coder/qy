using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 建筑耐久提示: 建筑被击中时在它上方显示"名字 + 耐久条 + 数值", 3 秒后淡出; 倒塌时显示"××倒塌"。
    /// 由 GameEvents.StructureHit / StructureChanged 触发, 在 Hud.Draw 里绘制。
    /// </summary>
    public partial class Hud
    {
        class StructTag { public Structure S; public float T0; public bool Fell; }
        readonly List<StructTag> _stTags = new List<StructTag>();
        const float StructTagLife = 3f, StructTagFade = .7f; const int StructTagMax = 6;

        StructTag TagOf(Structure s)
        {
            foreach (var t in _stTags) if (t.S == s) return t;
            var n = new StructTag { S = s }; _stTags.Add(n);
            if (_stTags.Count > StructTagMax) _stTags.RemoveAt(0);
            return n;
        }

        /// <summary>建筑被击中(武器/剑气/合剑撞上)。只在本机玩家亲手打中时弹出名字 + 耐久(别人的流弹不弹, 免得满屏建筑名)。</summary>
        public void OnStructureHit(Structure s, Actor by = null)
        {
            if (s == null || s.Kind == StructureKind.Stairs) return;
            var me = Local != null ? Local() : null; if (by == null || me == null || by != me) return;
            var t = TagOf(s); t.T0 = Time.unscaledTime;
            _stTags.Remove(t); _stTags.Add(t);      // 最近击中的排在最后(画在最上层)
        }
        /// <summary>建筑状态变化(半毁/倒塌)。</summary>
        public void OnStructureChanged(Structure s)
        {
            if (s == null) return;
            if (s.State == StructState.Destroyed) { var t = TagOf(s); t.Fell = true; t.T0 = Time.unscaledTime; }
            else if (s.State == StructState.Intact) _stTags.RemoveAll(t => t.S == s);      // 重来时复原
        }
        public void ClearStructureTags() { _stTags.Clear(); }

        void DrawStructures(float sc)
        {
            if (_stTags.Count == 0 || Cam == null) return;
            EnsureStyles(); float now = Time.unscaledTime;
            for (int i = _stTags.Count - 1; i >= 0; i--) { var t = _stTags[i]; if (now - t.T0 > StructTagLife || t.S == null) _stTags.RemoveAt(i); }
            for (int ti = 0; ti < _stTags.Count; ti++)
            {
                var t = _stTags[ti]; var s = t.S; float age = now - t.T0, a = Mathf.Clamp01((StructTagLife - age) / StructTagFade);
                float top = s.State == StructState.Destroyed ? 2.4f : s.H + s.RoofH + 1.4f;
                bool front; var sp = ToScreen(new Vec3(s.X, top, s.Z), out front); if (!front) continue;
                if (sp.x < -200 || sp.x > Screen.width + 200 || sp.y < -100 || sp.y > Screen.height + 100) continue;
                float bw = 150 * sc, bh = 9 * sc, x = sp.x - bw * .5f, y = sp.y;
                string name = string.IsNullOrEmpty(s.Name) ? s.Kind.ToString() : s.Name;
                if (t.Fell)
                {
                    float pop = 1 + .25f * Mathf.Clamp01(1 - age * 3);
                    var st = Sized(_title, Mathf.RoundToInt(22 * sc * pop), _title.wordWrap);
                    Text(new Rect(sp.x - 200, y - 30 * sc, 400, 34 * sc), name + "倒塌", st, new Color(1f, .45f, .3f, a), TextAnchor.MiddleCenter);
                    continue;
                }
                Text(new Rect(sp.x - 150, y - 22 * sc, 300, 20 * sc), name, _small, new Color(1f, .93f, .78f, a), TextAnchor.MiddleCenter);
                bool fixedHp = s.Indestructible || Sim == null || Sim.Env == null || !Sim.Env.Destructible;
                float f = s.MaxHp > 0 ? Mathf.Clamp01(s.Hp / s.MaxHp) : 1;
                var bar = new Rect(x, y, bw, bh);
                Box(bar, new Color(0, 0, 0, .6f * a));
                Color c = fixedHp ? new Color(.6f, .6f, .62f, a) : f >= .6f ? new Color(.55f, .85f, .45f, a) : f > .25f ? new Color(.95f, .7f, .25f, a) : new Color(.95f, .3f, .22f, a);
                Box(new Rect(x + 1.5f, y + 1.5f, (bw - 3) * (fixedHp ? 1 : f), bh - 3), c);
                Box(new Rect(x + bw * .6f, y, 1, bh), new Color(1, 1, 1, .35f * a));      // 60% 半毁线
                Frame(bar, new Color(Gold.r, Gold.g, Gold.b, a), 1);
                string val = fixedHp ? "不可破坏" : Mathf.CeilToInt(Mathf.Max(0, s.Hp)) + " / " + Mathf.CeilToInt(s.MaxHp) + (s.State == StructState.Damaged ? "  半毁" : "");
                Text(new Rect(sp.x - 150, y + bh + 1, 300, 18 * sc), val, _small, new Color(.92f, .92f, .9f, a), TextAnchor.MiddleCenter);
            }
        }
    }
}
