using System;
using UnityEngine;
using UnityEngine.Rendering;

namespace Qingyun.Game
{
    /// <summary>六个地点的复古低模场景(夜景): 贴图地面 + 建筑 + 背景山云。坐标参数用 Core 坐标 (x, z), 内部转 Unity (z 取反)。</summary>
    public static class ArtTown
    {
        static Vector3 P(float x, float y, float z) { return new Vector3(x, y, -z); }
        static GameObject Box(Transform t, Material m, float x, float y, float z, float sx, float sy, float sz, float rotY = 0) { var g = Prim.Make(PrimitiveType.Cube, t, m, P(x, y, z), new Vector3(sx, sy, sz)); if (rotY != 0) g.transform.rotation = Quaternion.Euler(0, rotY, 0); return g; }
        static GameObject Cyl(Transform t, Material m, float x, float y, float z, float r, float h) { return Prim.Make(PrimitiveType.Cylinder, t, m, P(x, y + h / 2, z), new Vector3(r * 2, h / 2, r * 2)); }
        static Mesh _roof;
        static GameObject Roof(Transform t, Material m, float x, float y, float z, float w, float h, float rotY = 0)
        {
            var g = new GameObject("roof"); g.transform.SetParent(t, false); g.transform.localPosition = P(x, y, z); g.transform.localScale = new Vector3(w / 2f, h, w / 2f); g.transform.localRotation = Quaternion.Euler(0, rotY, 0);
            g.AddComponent<MeshFilter>().sharedMesh = Art.RoofMesh(); var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = ShadowCastingMode.Off; return g;
        }

        static Material Stone(float tile = 6, float k = 1f) { return Mats.Textured(LP.StoneTex, new Color(.4f, .46f, .5f) * k, tile, tile, .7f); }
        static Material Plaster(float k = 1f) { return Mats.Textured(LP.NoiseTex, new Color(.62f, .6f, .54f) * k, 3, 3, .7f); }
        static Material Wood(float tile = 2) { return Mats.Textured(LP.WoodTex, new Color(.5f, .34f, .26f), tile, tile, .6f); }
        static Material Red() { return Mats.Toon(new Color(.5f, .13f, .11f), .6f); }
        static Material TileRoof() { return Mats.Textured(LP.RoofTex, new Color(.14f, .24f, .3f), 3, 3, .7f); }
        static Material Glass(Color c, float i = 2.2f) { return Mats.Toon(c, 0, new Color(c.r * i, c.g * i, c.b * i)); }

        /// <summary>带台基、立柱、墙、双层飞檐的大殿/房屋。(x, z)=Core 坐标, w×d 平面, h 墙高。</summary>
        public static void Building(Transform t, float x, float z, float w, float d, float h, bool doubleRoof = true)
        {
            var st = Stone(5); var pl = Plaster(); var rd = Red(); var rf = TileRoof();
            Box(t, st, x, .45f, z, w + 3, .9f, d + 3);                           // 台基
            Box(t, st, x, .2f, z + d / 2 + 2.2f, w * .4f, .4f, 1.6f);                // 台阶
            Box(t, pl, x, .9f + h / 2, z, w, h, d);                              // 墙
            Box(t, rd, x, .9f + h / 2, z + d / 2 + .05f, w * .22f, h * .8f, .2f);    // 门
            for (int i = 0; i <= 4; i++) { float px = x - w / 2 + w * i / 4f; Cyl(t, rd, px, .9f, z + d / 2 + .9f, .35f, h); }
            for (int i = 0; i <= 4; i++) { float px = x - w / 2 + w * i / 4f; Cyl(t, rd, px, .9f, z - d / 2 - .9f, .35f, h); }
            Box(t, rd, x, .9f + h + .1f, z + d / 2 + .9f, w + 1.4f, .5f, .6f);           // 额枋
            Roof(t, rf, x, .9f + h + .3f, z, w * 1.35f, h * .5f);
            if (doubleRoof) { Box(t, pl, x, .9f + h + h * .45f, z, w * .55f, h * .5f, d * .55f); Roof(t, rf, x, .9f + h + h * .65f, z, w * .85f, h * .38f); }
            // 檐下灯笼
            for (int i = -1; i <= 1; i += 2) Art.Lantern(t, P(x + i * w * .38f, .9f, z + d / 2 + 2.4f), 1.3f);
        }

        static void Backdrop(Transform T, float r)
        {
            var rnd = new System.Random(r > 40 ? 5 : 8);
            for (int k = 0; k < 3; k++)
            {
                int n = 7 + k * 4; float dist = 85 + k * 65;
                for (int i = 0; i < n; i++)
                {
                    double a = i * (Math.PI * 2 / n) + rnd.NextDouble() * .5; float d = dist + (float)rnd.NextDouble() * 40, h = 35 + (float)rnd.NextDouble() * 80 + k * 22, rr = 8 + (float)rnd.NextDouble() * 11;
                    Art.Peak(T, new Vector3((float)(Math.Cos(a) * d), -22 + (float)rnd.NextDouble() * 16 - k * 8, (float)(Math.Sin(a) * d)), h, rr, 500 + k * 40 + i, k == 0);
                }
            }
            for (int i = 0; i < 5; i++) { double a = i * 1.3 + .6; float d = 50 + (i % 3) * 20; Art.Island(T, new Vector3((float)(Math.Cos(a) * d), 8 + (i % 4) * 6, (float)(Math.Sin(a) * d)), 5 + (i % 3) * 2, 700 + i, i % 2 == 0); }
            Art.MistFloor(T, -13f, 400, new Color(.07f, .17f, .22f, .85f));
            Art.CloudLayer(T, -11f, 250, 60, 4, new Color(.8f, .95f, 1f, .8f), 40, 80, .5f);
            Art.CloudLayer(T, -3f, 230, 22, 6, new Color(.7f, .9f, 1f, .45f), 40, 80, -.3f);
            Art.Moon(T, new Vector3(-.5f, .25f, 1f), 200);
        }

        public static void Build(string kind, TownInfo info, Transform t)
        {
            Scenery.SetupLight(t, Color.white, 1, Color.gray, Color.gray, .01f, Color.gray);
            float R = info.Radius; var rock = Mats.Toon(Color.white, .5f, null, .22f);
            Material floor = kind == "dock" ? Mats.Textured(LP.WoodTex, new Color(.4f, .3f, .24f), R * .6f, R * .6f, 0f)
                           : kind == "herb" ? Mats.Textured(LP.GrassTex, new Color(.3f, .42f, .26f), R * .5f, R * .5f, 0f)
                           : kind == "quiet" ? Mats.Textured(LP.StoneTex, new Color(.33f, .4f, .38f), R * .7f, R * .7f, 0f)
                           : Mats.Textured(LP.StoneTex, new Color(.3f, .36f, .4f), R * .7f, R * .7f, 0f);
            Prim.Make(PrimitiveType.Cylinder, t, floor, P(0, -.5f, 0), new Vector3(R * 2, .5f, R * 2), "floor");
            var u = new GameObject("underrock"); u.transform.SetParent(t, false); u.transform.localPosition = P(0, -1f, 0); u.transform.localRotation = Quaternion.Euler(180, 0, 0);
            u.AddComponent<MeshFilter>().sharedMesh = Art.RockMesh(900, R * 1.5f, R * .98f, 12, 12); var ur = u.AddComponent<MeshRenderer>(); ur.sharedMaterial = rock; ur.shadowCastingMode = ShadowCastingMode.Off;
            // 边缘矮墙 + 灯笼
            var st = Stone(4); var dark = Stone(3, .6f);
            for (int i = 0; i < 28; i++) { float a = i * Mathf.PI * 2 / 28; var g = Box(t, i % 2 == 0 ? st : dark, Mathf.Cos(a) * (R - .3f), .45f, Mathf.Sin(a) * (R - .3f), R * .22f, .9f, .6f); g.transform.rotation = Quaternion.Euler(0, a * Mathf.Rad2Deg, 0); if (i % 4 == 0) Art.Lantern(t, P(Mathf.Cos(a) * (R - .8f), .9f, Mathf.Sin(a) * (R - .8f)), 1.3f); }
            Backdrop(t, R);
            switch (kind)
            {
                case "hall":
                    Building(t, 0, -20, 26, 8, 8);
                    for (int i = -1; i <= 1; i += 2) { Box(t, st, i * 9, 1.6f, 4, 1.2f, 3.2f, .5f); Box(t, Glass(new Color(.4f, 1f, .9f)), i * 9, 2.2f, 4.3f, .7f, 1.6f, .06f); Art.Lantern(t, P(i * 12, 0, 8), 1.6f); }
                    for (int i = 0; i < 4; i++) Box(t, st, -9 + i * 6, .3f, 8 - (i % 2) * 2, 2.6f, .3f, 1.6f);
                    break;
                case "quiet":
                    Building(t, 0, -14, 14, 6, 5, false);
                    var water = Mats.ToonAlpha(new Color(.1f, .32f, .4f, .85f), .6f);
                    Prim.Make(PrimitiveType.Cylinder, t, water, P(-8, .02f, -6), new Vector3(12, .04f, 8), "pond");
                    for (int i = 0; i < 6; i++) Prim.Make(PrimitiveType.Cylinder, t, Mats.Toon(new Color(.2f, .45f, .25f), .5f), P(-11 + i * 1.6f, .06f, -6 + Mathf.Sin(i * 1.7f) * 2), new Vector3(.9f, .03f, .9f));
                    Box(t, Wood(), -8, .45f, -6, 1.8f, .15f, 9, 0);
                    var bam = Mats.Toon(new Color(.16f, .38f, .22f), .6f);
                    for (int i = 0; i < 46; i++) { float a = i * .53f; float rr = 17 + (i % 4) * 2.2f; float hh = 6 + (i % 5); Cyl(t, bam, Mathf.Cos(a) * rr, 0, Mathf.Sin(a) * rr - 2, .13f, hh); for (int k = 1; k < 4; k++) Prim.Make(PrimitiveType.Cylinder, t, bam, P(Mathf.Cos(a) * rr, hh * k / 4f, Mathf.Sin(a) * rr - 2), new Vector3(.22f, .04f, .22f)); Prim.Make(PrimitiveType.Sphere, t, bam, P(Mathf.Cos(a) * rr, hh + .6f, Mathf.Sin(a) * rr - 2), new Vector3(1.2f, .8f, 1.2f)); }
                    Box(t, Wood(), 10, 1.6f, 24, 4, 3.2f, .6f); Box(t, Red(), 8.3f, 1.6f, 24, .4f, 3.2f, .5f); Box(t, Red(), 11.7f, 1.6f, 24, .4f, 3.2f, .5f);
                    break;
                case "herb":
                    var soil = Mats.Textured(LP.DirtTex, new Color(.38f, .28f, .2f), 2, 2, .5f);
                    for (int i = -2; i <= 2; i++) for (int j = 0; j < 2; j++)
                    {
                        Box(t, soil, i * 6, .35f, -4 + j * 7, 4.6f, .7f, 3.2f);
                        for (int k = 0; k < 7; k++) { var pm = Mats.Toon(Color.HSVToRGB(.28f + .1f * ((i + j + k) % 3), .6f, .5f), .5f, ((k + i) % 4 == 0) ? new Color(.9f, .5f, 1.4f) : Color.black); Prim.Make(PrimitiveType.Sphere, t, pm, P(i * 6 - 1.8f + k * .6f, .95f, -4 + j * 7 + ((k % 2) - .5f) * 1.2f), new Vector3(.45f, .5f, .45f)); }
                    }
                    Building(t, 0, -22, 12, 5, 4.5f, false);
                    for (int i = -6; i <= 6; i++) Box(t, Wood(), i * 2.2f, .7f, 24, .2f, 1.4f, .2f);
                    // 水车
                    var wheel = Prim.Empty("wheel", t); wheel.transform.localPosition = P(-18, 3f, -8); wheel.AddComponent<Spin>().Speed = 25f; wheel.transform.localRotation = Quaternion.Euler(0, 0, 0);
                    for (int i = 0; i < 8; i++) { var s = Prim.Make(PrimitiveType.Cube, wheel.transform, Wood(), Vector3.zero, new Vector3(5.6f, .25f, .4f)); s.transform.localRotation = Quaternion.Euler(0, 0, i * 22.5f); }
                    break;
                case "duel":
                    Prim.Make(PrimitiveType.Cylinder, t, Stone(8), P(0, .1f, 0), new Vector3(36, .4f, 36), "round");
                    Prim.Make(PrimitiveType.Cylinder, t, Mats.Textured(LP.StoneTex, new Color(.14f, .18f, .24f), 6, 6, .7f), P(0, .55f, 0), new Vector3(24, .1f, 24), "inner");
                    Prim.Make(PrimitiveType.Cylinder, t, Mats.Glow(new Color(.4f, 1f, 1f, .55f), 1.6f, false), P(0, .62f, 0), new Vector3(22, .01f, 22), "ring");
                    for (int i = 0; i < 6; i++)
                    {
                        float a = i * Mathf.PI / 3; float cx = Mathf.Cos(a) * 20, cz = Mathf.Sin(a) * 20;
                        Box(t, Stone(2), cx, 4f, cz, 1.3f, 8f, .7f, -a * Mathf.Rad2Deg + 90); Roof(t, Mats.Toon(new Color(.2f, .28f, .34f), .6f), cx, 8.0f, cz, 2.6f, 1.2f);
                        Box(t, Glass(new Color(.4f, 1f, 1f)), cx, 4f, cz, .12f, 5f, .8f, -a * Mathf.Rad2Deg + 90);
                        Art.Banner(t, P(cx * .8f, 0, cz * .8f), i % 2 == 0 ? new Color(.5f, .1f, .12f) : new Color(.12f, .3f, .38f), 6f);
                    }
                    break;
                default:
                    var wd = Wood(3); var wd2 = Wood(2);
                    Box(t, wd, 0, .3f, 0, 16, .5f, 56);
                    for (int i = -12; i <= 12; i += 4) { Cyl(t, wd2, -8, -4, i, .32f, 4.8f); Cyl(t, wd2, 8, -4, i, .32f, 4.8f); }
                    Box(t, wd2, 18, 1f, -6, 10, .8f, 4);
                    // 云舟
                    var hull = Prim.Empty("boat", t); hull.transform.localPosition = P(20, 1.6f, -6); hull.AddComponent<Bob>();
                    Prim.Make(PrimitiveType.Cube, hull.transform, wd2, Vector3.zero, new Vector3(9f, 1.2f, 3f)); Prim.Make(PrimitiveType.Cube, hull.transform, wd2, new Vector3(5.2f, .5f, 0), new Vector3(1.8f, 1.6f, 2f)).transform.localRotation = Quaternion.Euler(0, 0, 30);
                    Prim.Make(PrimitiveType.Cylinder, hull.transform, wd2, new Vector3(0, 3.4f, 0), new Vector3(.2f, 3.4f, .2f)); Prim.Make(PrimitiveType.Cube, hull.transform, Mats.Toon(new Color(.85f, .8f, .7f), .6f), new Vector3(0, 3.6f, 0), new Vector3(.1f, 4.4f, 4f));
                    Prim.Make(PrimitiveType.Sphere, hull.transform, Glass(new Color(1f, .8f, .4f)), new Vector3(-3.8f, 1.3f, 0), Vector3.one * .6f);
                    Building(t, -16, -10, 10, 5, 4f, false);
                    // 灯塔
                    Cyl(t, Stone(2), 0, 0, -26, 2.2f, 14); Prim.Make(PrimitiveType.Sphere, t, Glass(new Color(.6f, 1f, 1f), 3f), P(0, 15f, -26), Vector3.one * 3f); Roof(t, TileRoof(), 0, 16.2f, -26, 4.5f, 2.2f);
                    break;
            }
        }
    }

    public class Bob : MonoBehaviour { Vector3 _p; void Start() { _p = transform.localPosition; } void Update() { transform.localPosition = _p + new Vector3(0, Mathf.Sin(Time.time * .8f) * .25f, 0); transform.localRotation = Quaternion.Euler(0, 0, Mathf.Sin(Time.time * .6f) * 2f); } }
}
