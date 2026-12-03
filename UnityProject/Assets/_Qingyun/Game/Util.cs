using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>Core(three.js 右手系) -> Unity(左手系): z 取反。</summary>
    public static class U
    {
        public static Vector3 V(Vec3 v) { return new Vector3(v.X, v.Y, -v.Z); }
        public static Vec3 C(Vector3 v) { return new Vec3(v.x, v.y, -v.z); }
        public static Color Col(int rgb, float a = 1f) { return new Color(((rgb >> 16) & 255) / 255f, ((rgb >> 8) & 255) / 255f, (rgb & 255) / 255f, a); }
        public static Quaternion Look(Vec3 dir) { var d = V(dir); if (d.sqrMagnitude < 1e-6f) return Quaternion.identity; return Quaternion.LookRotation(d.normalized, Vector3.up); }
        /// <summary>Core yaw(朝向 = (sin,0,cos)) 转 Unity 旋转</summary>
        public static Quaternion YawRot(float coreYaw) { return Quaternion.LookRotation(new Vector3(Mathf.Sin(coreYaw), 0, -Mathf.Cos(coreYaw)), Vector3.up); }
    }

    public static class Fonts
    {
        static Font _f;
        public static Font Cjk
        {
            get
            {
                if (_f == null)
                {
                    try { _f = Font.CreateDynamicFontFromOSFont(new[] { "Microsoft YaHei", "SimHei", "PingFang SC", "Noto Sans CJK SC", "Arial" }, 32); } catch (Exception) { }
                    if (_f == null) { try { _f = Resources.GetBuiltinResource<Font>("LegacyRuntime.ttf"); } catch (Exception) { } }
                }
                return _f;
            }
        }
    }

    /// <summary>管线无关的材质工厂: 有 SRP 用 URP shader, 否则内置。半透明统一用 Sprites/Default。</summary>
    public static class Mats
    {
        static bool Srp { get { return UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null; } }
        static Shader Sh(params string[] names) { foreach (var n in names) { var s = Shader.Find(n); if (s != null) return s; } return Shader.Find("Sprites/Default"); }
        static Texture2D _soft;
        public static Texture2D Soft
        {
            get
            {
                if (_soft == null)
                {
                    _soft = new Texture2D(32, 32, TextureFormat.RGBA32, false); _soft.wrapMode = TextureWrapMode.Clamp;
                    for (int y = 0; y < 32; y++) for (int x = 0; x < 32; x++) { float d = Mathf.Sqrt((x - 15.5f) * (x - 15.5f) + (y - 15.5f) * (y - 15.5f)) / 16f; float a = Mathf.Clamp01(1 - d); a = a * a * (3 - 2 * a); _soft.SetPixel(x, y, new Color(1, 1, 1, a)); }
                    _soft.Apply();
                }
                return _soft;
            }
        }
        static Shader _toon, _glow, _sky; static bool _shLoaded;
        static void LoadSh() { if (_shLoaded) return; _shLoaded = true; _toon = Shader.Find("Qingyun/Toon"); _glow = Shader.Find("Qingyun/Glow"); _sky = Shader.Find("Qingyun/NightSky"); }
        /// <summary>卡通材质: 三阶明暗 + 边缘光 + 可选描边(outline&gt;0) + 自发光。</summary>
        public static Material Toon(Color c, float outline = 0f, Color? emission = null, float rim = .45f)
        {
            LoadSh(); if (_toon == null || !Srp) return SolidRaw(c, .2f);
            var m = new Material(_toon); m.SetColor("_BaseColor", c);
            Color.RGBToHSV(c, out float h, out float sa, out float v); m.SetColor("_ShadeColor", Color.HSVToRGB(Mathf.Repeat(h + .56f, 1f) * .0f + Mathf.Lerp(h, .6f, .55f), Mathf.Min(1f, sa * .7f + .15f), Mathf.Clamp01(v * .55f + .06f)));
            m.SetColor("_RimColor", new Color(.28f, .5f, .62f)); m.SetFloat("_RimAmt", rim); m.SetFloat("_OutlineWidth", outline); m.SetShaderPassEnabled("SRPDefaultUnlit", outline > 0);      // 无描边就不跑描边 pass(否则每个物体白画一遍顶点)
            m.SetColor("_Emission", emission ?? Color.black); return m;
        }
        /// <summary>半透明卡通材质(云雾用): 与 Toon 同款明暗, 但按 alpha 混合、不写深度。</summary>
        public static Material ToonAlpha(Color c, float rim = .25f, bool flat = false)
        {
            var m = Toon(c, 0f, null, rim); m.SetFloat("_Flat", flat ? 1f : 0f); if (!m.HasProperty("_SrcBlend")) return m;
            m.SetFloat("_SrcBlend", 5); m.SetFloat("_DstBlend", 10); m.SetFloat("_ZWrite", 0); m.renderQueue = 3000; return m;
        }
        public static Material Textured(Texture2D tex, Color tint, float tileU = 1, float tileV = 1, float outline = 0f)
        {
            var m = Toon(tint, outline, null, .25f); if (m.HasProperty("_MainTex")) { m.SetTexture("_MainTex", tex); m.SetTextureScale("_MainTex", new Vector2(tileU, tileV)); } return m;
        }
        /// <summary>发光(加色混合, HDR 颜色, 超过 1 的亮度会被泛光放大)。</summary>
        public static Material Glow(Color c, float intensity = 1.5f, bool soft = true)
        {
            LoadSh(); if (_glow == null || !Srp) return Glass(c, soft);
            var m = new Material(_glow); m.SetColor("_Color", new Color(c.r * intensity, c.g * intensity, c.b * intensity, c.a)); m.mainTexture = soft ? Soft : Texture2D.whiteTexture; return m;
        }
        public static Material Solid(Color c, float smooth = .2f)
        {
            LoadSh(); if (_toon != null && Srp) return Toon(c, 0f);
            return SolidRaw(c, smooth);
        }
        static Material SolidRaw(Color c, float smooth)
        {
            Material m;
            if (Srp) { m = new Material(Sh("Universal Render Pipeline/Lit", "Universal Render Pipeline/Simple Lit")); m.SetColor("_BaseColor", c); if (m.HasProperty("_Smoothness")) m.SetFloat("_Smoothness", smooth); }
            else { m = new Material(Sh("Standard", "Diffuse")); m.color = c; if (m.HasProperty("_Glossiness")) m.SetFloat("_Glossiness", smooth); }
            return m;
        }
        public static Material Unlit(Color c)
        {
            Material m;
            if (Srp) { m = new Material(Sh("Universal Render Pipeline/Unlit", "Sprites/Default")); if (m.HasProperty("_BaseColor")) m.SetColor("_BaseColor", c); m.color = c; }
            else { m = new Material(Sh("Unlit/Color", "Sprites/Default")); m.color = c; }
            return m;
        }
        public static Material Glass(Color c, bool soft = false)
        {
            var m = new Material(Shader.Find("Sprites/Default")); m.color = c; if (soft) m.mainTexture = Soft; return m;
        }
        public static Material Sky(Color top, Color ground)
        {
            LoadSh(); if (_sky != null) { var n = new Material(_sky); n.SetColor("_Top", new Color(.015f, .035f, .1f)); n.SetColor("_Mid", new Color(.06f, .2f, .28f)); n.SetColor("_Hor", new Color(.3f, .5f, .56f)); return n; }
            var s = Shader.Find("Skybox/Procedural"); if (s == null) return null;
            var m = new Material(s); m.SetColor("_SkyTint", top); m.SetColor("_GroundColor", ground); m.SetFloat("_AtmosphereThickness", .6f); m.SetFloat("_Exposure", .9f); m.SetFloat("_SunSize", .04f);
            return m;
        }
    }

    public static class Prim
    {
        public static GameObject Make(PrimitiveType t, Transform parent, Material m, Vector3 pos, Vector3 scale, string name = null)
        {
            var g = GameObject.CreatePrimitive(t);
            var c = g.GetComponent<UnityEngine.Collider>(); if (c != null) UnityEngine.Object.Destroy(c);
            if (name != null) g.name = name;
            g.transform.SetParent(parent, false); g.transform.localPosition = pos; g.transform.localScale = scale;
            var r = g.GetComponent<Renderer>(); r.sharedMaterial = m; r.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
            return g;
        }
        public static GameObject Empty(string name, Transform parent) { var g = new GameObject(name); g.transform.SetParent(parent, false); return g; }
    }
}
