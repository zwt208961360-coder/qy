using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>飘字(TextMesh 池)与粒子迸发(单个 ParticleSystem)。</summary>
    public class Fx : MonoBehaviour
    {
        class FT { public TextMesh tm; public float t, life; public Vector3 pos; public float vy, size; public bool on; public Color col; }
        readonly List<FT> _ft = new List<FT>();
        ParticleSystem _ps;
        public Camera Cam;
        public static Fx Instance;

        public static Fx Create(Transform parent)
        {
            var g = new GameObject("QY_Fx"); g.transform.SetParent(parent, false);
            var f = g.AddComponent<Fx>(); Instance = f; f.Init(); return f;
        }

        void Init()
        {
            for (int i = 0; i < 40; i++)
            {
                var go = new GameObject("ft"); go.transform.SetParent(transform, false);
                var tm = go.AddComponent<TextMesh>(); tm.font = Fonts.Cjk; tm.anchor = TextAnchor.MiddleCenter; tm.alignment = TextAlignment.Center; tm.fontSize = 64; tm.characterSize = .05f;
                var r = go.GetComponent<MeshRenderer>(); if (tm.font != null) r.sharedMaterial = tm.font.material; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
                go.SetActive(false);
                _ft.Add(new FT { tm = tm });
            }
            var pg = new GameObject("burst"); pg.transform.SetParent(transform, false);
            _ps = pg.AddComponent<ParticleSystem>();
            var main = _ps.main; main.playOnAwake = false; main.loop = false; main.simulationSpace = ParticleSystemSimulationSpace.World; main.maxParticles = 2000; main.startLifetime = 1f; main.startSpeed = 0f; main.gravityModifier = .3f;
            var em = _ps.emission; em.enabled = false; var sh = _ps.shape; sh.enabled = false;
            var rr = pg.GetComponent<ParticleSystemRenderer>(); rr.sharedMaterial = Mats.Glass(Color.white, true); rr.renderMode = ParticleSystemRenderMode.Billboard;
            _ps.Play();
        }

        static Color ClsColor(string cls)
        {
            switch (cls)
            {
                case "dmg": return new Color(1f, .93f, .75f);
                case "crit": return new Color(1f, .8f, .25f);
                case "hurt": return new Color(1f, .45f, .4f);
                case "qi": return new Color(.6f, .9f, 1f);
                case "stun": return new Color(.85f, .75f, 1f);
                case "clash": return new Color(1f, .95f, .6f);
                case "parry": return new Color(1f, .85f, .3f);
                default: return Color.white;
            }
        }

        public void Text(Vec3 pos, string text, string cls)
        {
            FT f = null; foreach (var x in _ft) if (!x.on) { f = x; break; }
            if (f == null) { f = _ft[0]; foreach (var x in _ft) if (x.t > f.t) f = x; }
            f.on = true; f.t = 0; f.life = cls == "parry" || cls == "stun" ? 1.4f : 1.0f; f.pos = U.V(pos) + new Vector3(UnityEngine.Random.Range(-.3f, .3f), .4f, 0); f.vy = 1.4f;
            f.size = (cls == "parry" || cls == "crit") ? 1.5f : cls == "qi" ? .8f : 1f;
            f.col = ClsColor(cls); f.tm.text = text; f.tm.color = f.col; f.tm.gameObject.SetActive(true);
        }

        public void Burst(Vec3 pos, int color, int n, float speed, float life, float size)
        {
            if (_ps == null) return; n = Mathf.Min(n, 80);
            var ep = new ParticleSystem.EmitParams(); ep.position = U.V(pos); ep.startColor = U.Col(color); ep.startLifetime = Mathf.Max(.2f, life); ep.startSize = Mathf.Clamp(size * .25f, .08f, .8f);
            for (int i = 0; i < n; i++) { ep.velocity = UnityEngine.Random.onUnitSphere * speed * UnityEngine.Random.Range(.3f, 1f); _ps.Emit(ep, 1); }
        }

        void LateUpdate()
        {
            var cam = Cam != null ? Cam : Camera.main;
            float dt = Time.deltaTime;
            foreach (var f in _ft)
            {
                if (!f.on) continue;
                f.t += dt; if (f.t >= f.life) { f.on = false; f.tm.gameObject.SetActive(false); continue; }
                f.pos.y += f.vy * dt; f.vy *= .96f;
                var tr = f.tm.transform; tr.position = f.pos;
                if (cam != null) { tr.rotation = cam.transform.rotation; float d = Vector3.Distance(cam.transform.position, f.pos); float s = Mathf.Clamp(d * .09f, .6f, 5f) * f.size; tr.localScale = Vector3.one * s; }
                var c = f.col; c.a = Mathf.Clamp01((f.life - f.t) / .4f); f.tm.color = c;
            }
        }
    }
}
