using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>用基本几何体搭的云海场景: 平台 / 石柱 / 仙峰 / 云层 / 月亮 / 天光。</summary>
    public static class Scenery
    {
        public static Light Sun;
        public static bool Night { get { return Shader.Find("Qingyun/Toon") != null && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null; } }

        public static void SetupLight(Transform root, Color sun, float intensity, Color ambient, Color fog, float fogDensity, Color skyTop)
        {
            if (Night && !(sun.b > .95f && sun.r < .6f && fog.g < .2f)) { sun = new Color(.55f, .7f, 1f); intensity = .8f; ambient = new Color(.12f, .18f, .24f); fog = new Color(.035f, .1f, .14f); fogDensity = .0055f; skyTop = new Color(.1f, .3f, .4f); }
            if (Sun == null) { var g = new GameObject("Sun"); g.transform.SetParent(root, false); Sun = g.AddComponent<Light>(); Sun.type = LightType.Directional; Sun.shadows = LightShadows.None; }
            Sun.transform.rotation = Quaternion.Euler(48, -35, 0); Sun.color = sun; Sun.intensity = intensity;
            RenderSettings.ambientMode = UnityEngine.Rendering.AmbientMode.Flat; RenderSettings.ambientLight = ambient;
            RenderSettings.fog = true; RenderSettings.fogMode = FogMode.Exponential; RenderSettings.fogColor = fog; RenderSettings.fogDensity = fogDensity;
            var sky = Mats.Sky(skyTop, fog); if (sky != null) RenderSettings.skybox = sky;
        }

        public static void CloudSea(Transform parent, float y, float radius, int n, int seed, float opacity, float sizeMin, float sizeMax)
        {
            if (Shader.Find("Qingyun/Toon") != null && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null) { Art.MistFloor(parent, y - 2f, radius * 2.4f, new Color(.1f, .28f, .34f, .72f)); Art.CloudLayer(parent, y, radius, Mathf.Max(30, n / 3), seed, new Color(.8f, .95f, 1f, opacity), sizeMin, sizeMax, .4f); return; }
            var rnd = new System.Random(seed); var m = Mats.Glass(new Color(1, 1, 1, opacity), true);
            var g = Prim.Empty("cloudSea", parent);
            for (int i = 0; i < n; i++)
            {
                double a = rnd.NextDouble() * Math.PI * 2, r = Math.Sqrt(rnd.NextDouble()) * radius; float s = (float)(sizeMin + rnd.NextDouble() * (sizeMax - sizeMin));
                var q = Prim.Make(PrimitiveType.Quad, g.transform, m, new Vector3((float)(Math.Cos(a) * r), y + (float)rnd.NextDouble() * 3f, (float)(Math.Sin(a) * r)), new Vector3(s, s * .55f, 1));
                q.transform.rotation = Quaternion.Euler(90, (float)rnd.NextDouble() * 360f, 0);
            }
        }

        public static void Spire(Transform parent, Vector3 pos, float h, float r, Material rock, Material top)
        {
            var g = Prim.Empty("spire", parent); g.transform.position = pos;
            var cone = MeshLib.MakeCone(g.transform, rock, new Vector3(0, -h, 0), new Vector3(r * 2, h, r * 2));
            Prim.Make(PrimitiveType.Cylinder, g.transform, top, new Vector3(0, .1f, 0), new Vector3(r * 2.1f, .1f, r * 2.1f));
            // 小塔
            if (r > 4) { Prim.Make(PrimitiveType.Cylinder, g.transform, Mats.Solid(new Color(.85f, .8f, .7f)), new Vector3(0, 1.5f, 0), new Vector3(1.4f, 1.5f, 1.4f)); MeshLib.MakeCone(g.transform, Mats.Solid(new Color(.25f, .35f, .45f)), new Vector3(0, 3f, 0), new Vector3(2.4f, 2f, 2.4f)); }
        }

        public static void Moon(Transform parent)
        {
            if (Shader.Find("Qingyun/Glow") != null && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null) { Art.Moon(parent, new Vector3(-.5f, .25f, 1f), 200); return; }
            var g = Prim.Empty("moon", parent); g.transform.position = new Vector3(-90, 85, 260);
            Prim.Make(PrimitiveType.Sphere, g.transform, Mats.Unlit(new Color(1f, .97f, .85f)), Vector3.zero, Vector3.one * 26);
            var glow = Prim.Make(PrimitiveType.Quad, g.transform, Mats.Glass(new Color(1f, .95f, .8f, .35f), true), Vector3.zero, Vector3.one * 90); glow.AddComponent<Billboard>();
        }

        public static GameObject BuildBattle(string kind)
        {
            if (Shader.Find("Qingyun/Toon") != null && UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline != null) return Art.BuildNightBattle(kind);
            var root = new GameObject("Scenery_" + kind);
            bool cloud = kind == "cloud";
            if (cloud) SetupLight(root.transform, new Color(.72f, .83f, 1f), 1.1f, new Color(.45f, .55f, .62f), new Color(.23f, .40f, .47f), .0036f, new Color(.45f, .65f, .8f));
            else SetupLight(root.transform, new Color(1f, .95f, .85f), 1.2f, new Color(.62f, .66f, .74f), new Color(.79f, .84f, .91f), .0055f, new Color(.5f, .7f, .95f));
            var rock = Mats.Solid(new Color(.38f, .4f, .46f), .1f); var stone = Mats.Solid(new Color(.74f, .74f, .72f), .15f); var dark = Mats.Solid(new Color(.3f, .3f, .34f));
            if (!cloud)
            {
                float R = 44;
                Prim.Make(PrimitiveType.Cylinder, root.transform, stone, new Vector3(0, -.55f, 0), new Vector3(R * 2, .55f, R * 2), "platform");
                Prim.Make(PrimitiveType.Cylinder, root.transform, dark, new Vector3(0, -.5f, -8), new Vector3(20, .56f, 20), "inlay");
                Prim.Make(PrimitiveType.Cylinder, root.transform, stone, new Vector3(0, -.48f, -8), new Vector3(17, .6f, 17), "inlay2");
                MeshLib.MakeCone(root.transform, rock, new Vector3(0, -1.1f, 0), new Vector3(R * 2 - 4, -R * 1.3f, R * 2 - 4)).name = "underrock";
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI * 2 / 8 + .2f; var p = new Vector3(Mathf.Cos(a) * 30, 0, -(Mathf.Sin(a) * 30 - 8));
                    Prim.Make(PrimitiveType.Cylinder, root.transform, stone, p + Vector3.up * 4.5f, new Vector3(2.2f, 4.5f, 2.2f), "pillar");
                    Prim.Make(PrimitiveType.Cube, root.transform, dark, p + Vector3.up * 9.1f, new Vector3(3f, .4f, 3f), "cap");
                }
                for (int i = 0; i < 24; i++) { float a = i * Mathf.PI * 2 / 24; Prim.Make(PrimitiveType.Cube, root.transform, i % 2 == 0 ? stone : dark, new Vector3(Mathf.Cos(a) * (R - .3f), .35f, Mathf.Sin(a) * (R - .3f)), new Vector3(3.2f, .7f, .5f)).transform.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0); }
            }
            var rnd = new System.Random(cloud ? 3 : 11);
            for (int i = 0; i < (cloud ? 10 : 9); i++)
            {
                double a = i * (Math.PI * 2 / (cloud ? 10 : 9)) + rnd.NextDouble() * .4, d = 90 + rnd.NextDouble() * 70; float h = 25 + (float)rnd.NextDouble() * 35, r = 5 + (float)rnd.NextDouble() * 7;
                Spire(root.transform, new Vector3((float)(Math.Cos(a) * d), (float)(rnd.NextDouble() * 24 - 8), (float)(Math.Sin(a) * d)), h, r, rock, Mats.Solid(new Color(.35f, .5f, .35f)));
            }
            CloudSea(root.transform, cloud ? -9f : -14f, 170, cloud ? 170 : 130, 5, cloud ? .55f : .6f, 22, 48);
            if (cloud) { CloudSea(root.transform, 20f, 130, 60, 8, .28f, 24, 50); CloudSea(root.transform, 70f, 150, 40, 9, .22f, 30, 60); }
            Moon(root.transform);
            return root;
        }
    }

    public class Billboard : MonoBehaviour
    {
        void LateUpdate() { var c = Camera.main; if (c != null) transform.rotation = c.transform.rotation; }
    }
}
