using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 传讯烟花(GameEvents.Flare): 一枚带拖尾的光弹从放出者头顶升空约 40 米(先快后慢, 略有摇摆), 到顶炸开 —
    /// 一闪的大光团 + 三层彩色火花(借 Fx.Burst 的粒子池)+ 音效。对象池 3 枚, 懒创建挂在 GameApp 下, 每帧无分配。
    /// </summary>
    public class FlareFx : MonoBehaviour
    {
        static FlareFx _i;
        public static FlareFx Get()
        {
            if (_i != null) return _i;
            var g = new GameObject("QY_FlareFx");
            if (GameApp.I != null) g.transform.SetParent(GameApp.I.transform, false);
            _i = g.AddComponent<FlareFx>(); return _i;
        }

        const int PoolN = 3; const float RiseT = 1.5f, RiseH = 40f, FlashT = .7f;
        class Shot
        {
            public GameObject Root, Head, Flash; public TrailRenderer Trail; public Material HeadM, FlashM, TrailM;
            public Vec3 From; public int Color; public float T = -1; public bool Burst; public float Sway;
        }
        readonly Shot[] _pool = new Shot[PoolN]; int _next;
        public GameAudio Audio;

        Shot Make()
        {
            var s = new Shot();
            s.Root = new GameObject("flare"); s.Root.transform.SetParent(transform, false);
            s.HeadM = Art.GlowTex(Art.SoftPuffTex, Color.white);
            s.Head = Prim.Make(PrimitiveType.Quad, s.Root.transform, s.HeadM, Vector3.zero, Vector3.one * 1.3f, "head"); s.Head.AddComponent<Billboard>();
            s.Trail = s.Root.AddComponent<TrailRenderer>(); s.Trail.time = .6f; s.Trail.startWidth = .35f; s.Trail.endWidth = 0; s.Trail.minVertexDistance = .3f;
            s.Trail.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off; s.Trail.receiveShadows = false;
            s.TrailM = Mats.Glow(Color.white, 1.8f); s.Trail.sharedMaterial = s.TrailM;
            s.FlashM = Art.GlowTex(Art.SoftPuffTex, Color.white);
            s.Flash = Prim.Make(PrimitiveType.Quad, transform, s.FlashM, Vector3.zero, Vector3.one, "flash"); s.Flash.AddComponent<Billboard>(); s.Flash.SetActive(false);
            s.Root.SetActive(false);
            return s;
        }

        static void SetCol(Material m, Color c)
        {
            if (m == null) return;
            if (m.HasProperty("_Color")) m.SetColor("_Color", c);
            if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c);
        }

        /// <summary>从 at(Sim 坐标)放出一枚烟花, color 为 0xRRGGBB。</summary>
        public void Launch(Vec3 at, int color)
        {
            var s = _pool[_next]; if (s == null) s = _pool[_next] = Make(); _next = (_next + 1) % PoolN;
            s.From = at; s.Color = color; s.T = 0; s.Burst = false; s.Sway = Random.Range(0f, 6.28f);
            var c = U.Col(color);
            SetCol(s.HeadM, new Color(c.r * 3f, c.g * 3f, c.b * 3f, 1)); SetCol(s.TrailM, new Color(c.r * 2f, c.g * 2f, c.b * 2f, 1));
            s.Root.transform.position = U.V(at); s.Trail.Clear(); s.Root.SetActive(true); s.Flash.SetActive(false);
            if (Audio != null) Audio.Play("xiu");
            if (Fx.Instance != null) Fx.Instance.Burst(at, 0xfff0c0, 14, 2.5f, .5f, .6f);      // 点火的火星
        }

        Vec3 PosAt(Shot s, float t)
        {
            float u = Mathf.Clamp01(t / RiseT), h = RiseH * (1 - (1 - u) * (1 - u));      // 先快后慢
            float sw = Mathf.Sin(s.Sway + t * 5f) * .6f * u;
            return new Vec3(s.From.X + sw, s.From.Y + h, s.From.Z + Mathf.Cos(s.Sway + t * 4f) * .4f * u);
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < PoolN; i++)
            {
                var s = _pool[i]; if (s == null || s.T < 0) continue;
                s.T += dt;
                if (!s.Burst)
                {
                    var p = PosAt(s, s.T); s.Root.transform.position = U.V(p);
                    s.Head.transform.localScale = Vector3.one * (1.1f + .3f * Mathf.Sin(s.T * 40f));
                    if (s.T >= RiseT)
                    {
                        s.Burst = true; s.Head.SetActive(false);
                        var fx = Fx.Instance;
                        if (fx != null)
                        {
                            fx.Burst(p, s.Color, 80, 15f, 1.9f, 2.6f);
                            fx.Burst(p, 0xfff4d0, 50, 9f, 1.5f, 1.8f);
                            fx.Burst(p, s.Color, 60, 5f, 2.3f, 1.4f);
                        }
                        s.Flash.transform.position = U.V(p); s.Flash.SetActive(true);
                        if (Audio != null) Audio.Play("cue");
                    }
                }
                else
                {
                    float k = (s.T - RiseT) / FlashT;
                    if (k >= 1) { s.Flash.SetActive(false); if (s.T > RiseT + 1f) { s.Root.SetActive(false); s.Head.SetActive(true); s.T = -1; } continue; }
                    var c = U.Col(s.Color); float a = (1 - k) * (1 - k) * 4f;
                    SetCol(s.FlashM, new Color(c.r * a + .3f * a, c.g * a + .3f * a, c.b * a + .3f * a, 1));
                    s.Flash.transform.localScale = Vector3.one * (6f + 14f * Mathf.Sqrt(k));
                }
            }
        }
    }
}
