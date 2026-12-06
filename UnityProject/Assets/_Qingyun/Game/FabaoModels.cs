using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 法宝精模(Blender 管线 Tools/Blender/fabao → Models/Fabao/*.fbx → Resources/FabaoBank.asset)。
    /// 纯表现层: 只往已有的视图节点下挂网格, 不碰判定/玩法。模型缺失或非 URP 时一律返回 null, 调用方退回原来的程序化网格。
    /// 材质按槽名全局共享(solid / jade / glow / shell_*), 每槽三种状态变体(常态 / 损毁 / 金光), 由 FabaoSkin 按旧材质的颜色切换,
    /// 因此旧代码里"改材质颜色表示状态"的逻辑无需改动。共享材质由 IsShared 标记, ViewMats 回收时跳过。
    /// </summary>
    public static class FabaoModels
    {
        public static bool Enabled = true;
        static bool _tried; static readonly Dictionary<string, FabaoBank.Entry> _map = new Dictionary<string, FabaoBank.Entry>();
        static readonly HashSet<Material> _shared = new HashSet<Material>();
        static readonly Dictionary<string, Material[]> _mats = new Dictionary<string, Material[]>();      // 槽名 → [常态, 损毁, 金光]
        static Shader _sh, _shell, _glow;

        static void Load()
        {
            if (_tried) return; _tried = true;
            if (GraphicsSettings.currentRenderPipeline == null) return;
            _sh = Shader.Find("Qingyun/Fabao"); _shell = Shader.Find("Qingyun/FabaoShell"); _glow = Shader.Find("Qingyun/Glow");
            if (_sh == null || _shell == null || _glow == null) { Debug.LogWarning("[Fabao] 缺少 shader, 使用旧模型"); return; }
            var bank = Resources.Load<FabaoBank>("FabaoBank"); if (bank == null || bank.Entries == null) return;
            foreach (var e in bank.Entries) if (e != null && e.Mesh != null && !string.IsNullOrEmpty(e.Id)) _map[e.Id] = e;
        }

        public static bool Has(string id) { if (!Enabled || !Application.isPlaying) return false; Load(); return _map.ContainsKey(id); }
        public static bool IsShared(Material m) { return m != null && _shared.Contains(m); }

        // ------------------------------------------------------------------ 材质
        static Material Track(Material m, string name) { m.name = "fabao_" + name; m.enableInstancing = true; _shared.Add(m); return m; }
        static Material NewSolid(string n, Color tint, Color emit, float boost, float band, float outline = 0)
        {
            var m = new Material(_sh); m.SetColor("_BaseColor", tint); m.SetColor("_EmitTint", emit); m.SetFloat("_EmitBoost", boost); m.SetFloat("_Band", band);
            m.SetFloat("_OutlineWidth", outline); m.SetShaderPassEnabled("SRPDefaultUnlit", outline > 0); return Track(m, n);
        }
        static Material NewJade(string n, Color tint)
        {
            var m = new Material(_sh); m.SetColor("_BaseColor", tint); m.SetFloat("_FresAlpha", 1); m.SetFloat("_Spec", 2.2f); m.SetFloat("_Gloss", 90); m.SetFloat("_Band", 1.1f);
            m.SetColor("_RimColor", new Color(.6f, 1f, .85f)); m.SetFloat("_RimAmt", .9f); m.SetFloat("_EmitBoost", 2.2f);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", (float)BlendMode.OneMinusSrcAlpha); m.SetFloat("_ZWrite", 0); m.SetFloat("_Cull", 0);
            m.renderQueue = 3000; m.SetShaderPassEnabled("SRPDefaultUnlit", false); return Track(m, n);
        }
        static Material NewGlow(string n, Color c) { var m = new Material(_glow); m.SetColor("_Color", c); m.mainTexture = Texture2D.whiteTexture; return Track(m, n); }
        static Material NewShell(string n, Color c, Color edge, float noise, float speed, float streak, float dark, bool additive, float edgePow = 2.2f)
        {
            var m = new Material(_shell); m.SetColor("_Color", c); m.SetColor("_EdgeColor", edge); m.SetFloat("_Noise", noise); m.SetFloat("_Speed", speed); m.SetFloat("_Streak", streak); m.SetFloat("_Dark", dark); m.SetFloat("_EdgePow", edgePow);
            m.SetFloat("_SrcBlend", (float)BlendMode.SrcAlpha); m.SetFloat("_DstBlend", additive ? (float)BlendMode.One : (float)BlendMode.OneMinusSrcAlpha); return Track(m, n);
        }

        static Material[] Slot(string slot)
        {
            Material[] v; if (_mats.TryGetValue(slot, out v)) return v;
            Color W = Color.white, Gold = new Color(1.5f, 1.05f, .45f);
            switch (slot)
            {
                case "jade":
                    v = new[] { NewJade(slot, new Color(1, 1, 1, .8f)), NewJade(slot + "_b", new Color(.6f, .62f, .6f, .35f)), NewJade(slot + "_t", new Color(1f, .95f, .7f, .85f)) }; break;
                case "glow":
                    v = new[] { NewGlow(slot, new Color(1.4f, 1.4f, 1.4f, 1)), NewGlow(slot + "_b", new Color(.18f, .18f, .2f, .5f)), NewGlow(slot + "_t", new Color(2.2f, 1.5f, .6f, 1)) }; break;
                case "shell_water":
                    { var a = NewShell(slot, new Color(.2f, .55f, 1f, .5f), new Color(.75f, 1.15f, 1.5f, 1), 3.4f, .9f, 1f, 0, true); v = new[] { a, a, a }; } break;
                case "shell_mana":
                    { var a = NewShell(slot, new Color(.6f, .8f, 1f, .55f), new Color(1.2f, 1.4f, 1.6f, 1), 2.6f, 1.2f, .8f, 0, true, 1.8f); v = new[] { a, a, a }; } break;
                case "shell_qi":
                    { var a = NewShell(slot, new Color(.1f, .03f, .16f, .5f), new Color(.6f, .25f, 1.3f, 1), 2.2f, .55f, .9f, 1, false, 1.6f); v = new[] { a, a, a }; } break;
                case "shell_flame":
                    { var a = NewShell(slot, new Color(1f, .55f, .2f, .6f), new Color(1.6f, 1.1f, .5f, 1), 4f, 1.6f, .7f, 0, true, 1.4f); v = new[] { a, a, a }; } break;
                case "shell_ghost":
                    { var a = NewShell(slot, new Color(.3f, .6f, 1f, .5f), new Color(.7f, 1.1f, 1.6f, 1), 3.5f, 1.1f, .8f, 0, true, 1.5f); v = new[] { a, a, a }; } break;
                default:      // solid
                    v = new[] { NewSolid("solid", W, W, 2.6f, .9f), NewSolid("solid_b", new Color(.48f, .48f, .52f), new Color(.25f, .25f, .3f), .6f, .25f), NewSolid("solid_t", new Color(1f, .93f, .76f), Gold, 3f, 1.1f) }; break;
            }
            _mats[slot] = v; return v;
        }

        // ------------------------------------------------------------------ 挂载
        /// <summary>在 parent 下挂一件法宝网格。follow: 旧材质(其颜色变化驱动状态); 返回 null 表示没有模型(调用方走旧画法)。</summary>
        public static GameObject Attach(string id, Transform parent, Material follow = null, float scale = 1f, FabaoSkin.Follow mode = FabaoSkin.Follow.Weapon)
        {
            if (!Has(id) || parent == null) return null;
            var e = _map[id];
            var g = new GameObject("fabao_" + id); g.transform.SetParent(parent, false); g.transform.localScale = Vector3.one * scale;
            g.AddComponent<MeshFilter>().sharedMesh = e.Mesh;
            var r = g.AddComponent<MeshRenderer>(); r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false; r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off;
            var slots = e.Slots != null && e.Slots.Length > 0 ? e.Slots : new[] { "solid" };
            var mats = new Material[3][];
            for (int k = 0; k < 3; k++) { mats[k] = new Material[slots.Length]; for (int i = 0; i < slots.Length; i++) mats[k][i] = Slot(slots[i])[k]; }
            r.sharedMaterials = mats[0];
            var sk = g.AddComponent<FabaoSkin>(); sk.Init(r, mats, slots, follow, follow != null ? mode : FabaoSkin.Follow.None);
            return g;
        }

        /// <summary>替换一个 Unity 基本体(圆柱/球)的外观: 隐藏其渲染器, 挂上模型并抵消父节点的非等比缩放(模型按真实尺寸制作, 以父节点 sx 为基准)。</summary>
        public static GameObject Replace(GameObject prim, string id, Material follow, FabaoSkin.Follow mode, Vector3 primUnit, float scale = 1f)
        {
            if (prim == null || !Has(id)) return null;
            var g = Attach(id, prim.transform, follow, 1f, mode); if (g == null) return null;
            g.transform.localScale = new Vector3(scale / primUnit.x, scale / primUnit.y, scale / primUnit.z);
            var pr = prim.GetComponent<MeshRenderer>(); if (pr != null) pr.enabled = false;
            return g;
        }

        /// <summary>挂在根节点上的拖尾(飞剑/水珠)换成加色发光拖尾: 头亮尾淡, 可被泛光放大。</summary>
        static readonly Dictionary<int, Material> _trailMats = new Dictionary<int, Material>();
        public static void StyleTrail(TrailRenderer tr, Color tint, bool orb)
        {
            if (tr == null || _glow == null) return;
            int key = (Mathf.RoundToInt(tint.r * 15) << 8) | (Mathf.RoundToInt(tint.g * 15) << 4) | Mathf.RoundToInt(tint.b * 15) | (orb ? 1 << 12 : 0);
            Material m; if (!_trailMats.TryGetValue(key, out m)) { m = NewGlow("trail", new Color(tint.r * 1.6f, tint.g * 1.6f, tint.b * 1.6f, 1)); m.mainTexture = Mats.Soft; _trailMats[key] = m; }
            tr.sharedMaterial = m; tr.time = orb ? .26f : .3f; tr.startWidth = orb ? .3f : .16f; tr.endWidth = 0; tr.numCapVertices = 2;
            var gr = new Gradient(); gr.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) }, new[] { new GradientAlphaKey(.85f, 0), new GradientAlphaKey(.35f, .4f), new GradientAlphaKey(0, 1) });
            tr.colorGradient = gr; tr.shadowCastingMode = ShadowCastingMode.Off;
        }

        /// <summary>心灯(TownKit 结构): 底面原点、y 向上, s 与旧画法同一比例。半毁: 换残灯网格(没有则把整灯微倾)。</summary>
        public static bool Lamp(Transform t, float s, bool dmg)
        {
            string id = dmg && Has("xindeng_lamp_dmg") ? "xindeng_lamp_dmg" : "xindeng_lamp";
            var g = Attach(id, t, null, s); if (g == null) return false;
            if (dmg && id == "xindeng_lamp") g.transform.localRotation = Quaternion.Euler(5, 0, -7);
            return true;
        }

        // ------------------------------------------------------------------ 展台(AutoShot "fabao": 在镜头前一字排开, 供特写截图)
        static GameObject _show;
        public static string Showcase(string which, float dist)
        {
            if (_show != null) Object.Destroy(_show);
            var cam = Camera.main; if (cam == null) return "no cam";
            Load(); if (_map.Count == 0) return "no bank";
            _show = new GameObject("FabaoShowcase");
            var fw = cam.transform.forward; var rt = cam.transform.right; var up = cam.transform.up;
            var ids = new List<string>();
            if (which == "all" || string.IsNullOrEmpty(which)) { foreach (var kv in _map) ids.Add(kv.Key); ids.Sort(); }
            else foreach (var s in which.Split(',')) if (_map.ContainsKey(s)) ids.Add(s);
            string log = "";
            float halfH = Mathf.Tan(cam.fieldOfView * .5f * Mathf.Deg2Rad) * dist, halfW = halfH * cam.aspect;
            bool allLong = true; foreach (var id in ids) { var b = _map[id].Mesh.bounds.size; if (!(b.z > b.x * 1.6f && b.z > b.y * 1.6f)) allLong = false; }
            int n = Mathf.Max(1, ids.Count);
            for (int i = 0; i < ids.Count; i++)
            {
                var e = _map[ids[i]]; var bs = e.Mesh.bounds.size; float sz = Mathf.Max(.05f, Mathf.Max(bs.x, Mathf.Max(bs.y, bs.z)));
                // 全是长条(剑/杵): 上下叠放, 剑尖朝右、剑面朝镜头; 否则左右一字排开
                Vector3 off; float cell;
                if (allLong) { off = up * Mathf.Lerp(halfH * .6f, -halfH * .6f, n == 1 ? .5f : i / (float)(n - 1)); cell = Mathf.Min(halfW * 1.7f, halfH * 1.6f / n * 3.5f); }
                else { off = rt * Mathf.Lerp(-halfW * .72f, halfW * .72f, n == 1 ? .5f : i / (float)(n - 1)); cell = Mathf.Min(halfW * 1.6f / n, halfH * 1.3f); }
                var holder = new GameObject("show_" + ids[i]); holder.transform.SetParent(_show.transform, false);
                holder.transform.position = cam.transform.position + fw * dist + off;
                float fit = cell * .92f / sz;
                Quaternion rot;
                if (allLong) rot = Quaternion.AngleAxis(-25f, rt) * Quaternion.LookRotation(rt, -fw);
                else if (ids[i].StartsWith("jade")) rot = Quaternion.AngleAxis(-20f, rt) * Quaternion.LookRotation(up, -fw);
                else rot = Quaternion.LookRotation(-fw, up) * Quaternion.Euler(-12, 30, 0);
                holder.transform.rotation = rot;
                var g = Attach(ids[i], holder.transform, null, fit);
                if (g != null) g.transform.localPosition = -e.Mesh.bounds.center * fit;
                log += ids[i] + " ";
            }
            return log;
        }
        public static void Rotate(float deg) { if (_show != null) foreach (Transform t in _show.transform) t.Rotate(0, deg, 0, Space.World); }
    }

    /// <summary>法宝外观状态: 读旧材质颜色 → 切换共享材质变体(常态/损毁/金光), 或给透明壳写 MaterialPropertyBlock。只在颜色变化时写。</summary>
    public class FabaoSkin : MonoBehaviour
    {
        public enum Follow { None, Weapon, Jade, Alpha, Qi }
        MeshRenderer _r; Material[][] _var; string[] _slots; Material _src; Follow _mode; Color _base, _last = new Color(-9, 0, 0); int _state;
        MaterialPropertyBlock _mpb; public Vector3 Spin; public Color Tint = Color.white;
        static readonly int IdBase = Shader.PropertyToID("_BaseColor"), IdColor = Shader.PropertyToID("_Color"), IdEdge = Shader.PropertyToID("_EdgeColor");

        public void Init(MeshRenderer r, Material[][] v, string[] slots, Material src, Follow mode)
        {
            _r = r; _var = v; _slots = slots; _src = src; _mode = mode; _srcId = src == null ? 0 : src.HasProperty(IdBase) ? IdBase : src.HasProperty(IdColor) ? IdColor : 0; if (src != null) _base = Read(src);
        }
        int _srcId;      // 源材质读哪个颜色属性: Init 时查一次(每帧 HasProperty 两次原生调用 × 几百件法宝, 皇城里约 0.5 ms)
        Color Read(Material m) { return _srcId != 0 ? m.GetColor(_srcId) : Color.white; }

        void LateUpdate()
        {
            if (Spin.sqrMagnitude > 0) transform.localRotation *= Quaternion.Euler(Spin * Time.deltaTime);
            if (_src == null || _mode == Follow.None) return;
            var c = Read(_src); if (c == _last) return; _last = c;
            if (_mode == Follow.Weapon)
            {
                int st = Mathf.Max(c.r, Mathf.Max(c.g, c.b)) < .5f ? 1 : (Mathf.Abs(c.r - _base.r) + Mathf.Abs(c.g - _base.g) + Mathf.Abs(c.b - _base.b) > .2f ? 2 : 0);
                if (st != _state) { _state = st; _r.sharedMaterials = _var[st]; }
                return;
            }
            if (_mpb == null) _mpb = new MaterialPropertyBlock();
            for (int i = 0; i < _slots.Length; i++)
            {
                string s = _slots[i]; _mpb.Clear();
                if (_mode == Follow.Jade && s == "jade")
                {
                    float q = Mathf.Clamp01((c.g - .5f) / .5f); float a = Mathf.Clamp01(c.a / .45f);
                    _mpb.SetColor(IdBase, new Color(Mathf.Lerp(.72f, 1f, q), Mathf.Lerp(.7f, 1f, q), Mathf.Lerp(.68f, 1f, q), .82f * a));
                }
                else if (_mode == Follow.Alpha && s.StartsWith("shell"))
                {
                    float a = Mathf.Clamp01(c.a / .55f);
                    _mpb.SetColor(IdColor, new Color(Tint.r, Tint.g, Tint.b, .6f * a));
                    _mpb.SetColor(IdEdge, new Color(Mathf.Lerp(Tint.r, 1, .5f) * 1.5f, Mathf.Lerp(Tint.g, 1, .5f) * 1.5f, Mathf.Lerp(Tint.b, 1, .5f) * 1.5f, a));
                }
                else if (_mode == Follow.Qi && s.StartsWith("shell"))
                {
                    bool flash = c.b > .5f; float a = Mathf.Clamp01(c.a * 1.6f);
                    // 受击闪: 只把黑紫壳提亮成冷紫灰、边缘略亮, 不再整壳刷成亮蓝
                    _mpb.SetColor(IdColor, flash ? new Color(.16f, .12f, .28f, a * .8f) : new Color(.1f, .03f, .16f, a));
                    _mpb.SetColor(IdEdge, flash ? new Color(.62f, .5f, 1.05f, 1) : new Color(.6f, .25f, 1.3f, 1));
                }
                else continue;
                _r.SetPropertyBlock(_mpb, i);
            }
        }
    }
}
