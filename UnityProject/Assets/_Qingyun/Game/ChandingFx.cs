using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 佛门 · 禅定罩特效层: 每个 Sim.Bubbles 画一个半透明金色球罩 + 地面金环。
    /// 每帧读 GameApp.I.Sim.Bubbles; 护罩耐久越低越淡, 吸收伤害时短暂变亮, 结束前 .5 秒淡出。
    /// 懒创建, 挂在 GameApp 下; 对象池大小与 Bubbles 相同, 每个元素一份材质, 无阴影, 无逐帧分配。
    /// </summary>
    public class ChandingFx : MonoBehaviour
    {
        static ChandingFx _i;
        public static ChandingFx Get()
        {
            if (_i != null) return _i;
            var g = new GameObject("QY_ChandingFx");
            if (GameApp.I != null) g.transform.SetParent(GameApp.I.transform, false);
            _i = g.AddComponent<ChandingFx>(); _i.Build(); return _i;
        }

        static readonly Color Gold = new Color(1f, .78f, .32f), GoldHot = new Color(1f, .93f, .62f);

        class Item { public GameObject Root; public Transform Sphere, Ring; public Material SphM, RingM; public Color LastS, LastR; }
        Item[] _items;

        static void SetCol(Material m, Color c)
        {
            if (m == null) return;
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        }
        static void NoShadow(Renderer r) { r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; r.receiveShadows = false; }

        void Build()
        {
            int n = 8; var sim = GameApp.I != null ? GameApp.I.Sim : null; if (sim != null) n = sim.Bubbles.Length;
            _items = new Item[n];
            for (int i = 0; i < n; i++)
            {
                var it = new Item { LastS = new Color(-1, 0, 0), LastR = new Color(-1, 0, 0) };
                it.Root = new GameObject("chanding" + i); it.Root.transform.SetParent(transform, false);
                var sp = GameObject.CreatePrimitive(PrimitiveType.Sphere); Destroy(sp.GetComponent<UnityEngine.Collider>());
                sp.name = "sphere"; sp.transform.SetParent(it.Root.transform, false);
                var mr = sp.GetComponent<MeshRenderer>(); it.SphM = Mats.Glow(Gold, .35f, false); mr.sharedMaterial = it.SphM; NoShadow(mr);
                it.Sphere = sp.transform;
                var rg = new GameObject("ring"); rg.transform.SetParent(it.Root.transform, false);
                var lr = rg.AddComponent<LineRenderer>(); lr.useWorldSpace = false; lr.loop = true; lr.positionCount = 64; lr.widthMultiplier = .08f; NoShadow(lr);
                for (int k = 0; k < 64; k++) { float a = k * Mathf.PI * 2 / 64; lr.SetPosition(k, new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a))); }
                it.RingM = Mats.Glow(Gold, 1.4f, false); lr.sharedMaterial = it.RingM; it.Ring = rg.transform;
                it.Root.SetActive(false); _items[i] = it;
            }
        }

        void LateUpdate()
        {
            var app = GameApp.I; var sim = app != null ? app.Sim : null;
            var bs = sim != null ? sim.Bubbles : null;
            if (_items == null) return;      // 热重载后字段被清空
            for (int i = 0; i < _items.Length; i++)
            {
                var it = _items[i];
                var b = bs != null && i < bs.Length ? bs[i] : null;
                bool on = b != null && b.On && b.Owner != null && !b.Owner.Dead && !b.Owner.Gone && sim.Mode == GameMode.Fight;
                if (it.Root.activeSelf != on) it.Root.SetActive(on);
                if (!on) continue;
                float fade = Mathf.Clamp01(b.Life / .5f) * Mathf.Clamp01((b.Max - b.Life) / .25f + .2f);
                float hpK = b.MaxHp > 0 ? Mathf.Clamp01(b.Hp / b.MaxHp) : 0;
                float flash = Mathf.Clamp01(1 - (sim.Time - b.HitT) / .2f);
                float pulse = 1 + .03f * Mathf.Sin(Time.time * 4f);
                var c = U.V(b.C);
                it.Sphere.position = c; it.Sphere.localScale = Vector3.one * (b.R * 2f * pulse);
                it.Ring.position = new Vector3(c.x, U.V(b.Owner.Pos).y + .05f, c.z); it.Ring.localScale = Vector3.one * b.R;
                Color sc = Color.Lerp(Gold, GoldHot, flash); float ia = (.10f + .14f * hpK + .25f * flash) * fade;
                Color s = new Color(sc.r, sc.g, sc.b, ia), r = new Color(sc.r * 1.4f, sc.g * 1.4f, sc.b * 1.4f, (.4f + .5f * hpK) * fade);
                if (s != it.LastS) { it.LastS = s; SetCol(it.SphM, s); }
                if (r != it.LastR) { it.LastR = r; SetCol(it.RingM, r); }
            }
        }
    }
}
