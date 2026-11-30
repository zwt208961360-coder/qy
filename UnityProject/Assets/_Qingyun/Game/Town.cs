using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    public class TownNpc
    {
        public NpcDef Def; public Actor A; public ActorView View; public Vec3 Pos;
    }

    public class TownInfo
    {
        public string Kind, Name; public float Radius = 30; public float SpawnX, SpawnZ = 9;
        public float ExitX, ExitZ = 20, ExitR = 2.4f; public string ExitLabel = "离开";
        public List<Vector2> Spots = new List<Vector2>();
        public GameObject Root;
    }

    /// <summary>六个地点(山门广场/传功殿/静心院/灵药圃/问剑台/云海渡口)的基本几何体场景。坐标均为 Core 坐标(z 取反映射到 Unity)。</summary>
    public static class TownBuilder
    {
        static Vector3 P(float x, float y, float z) { return new Vector3(x, y, -z); }

        public static TownInfo Info(string kind)
        {
            var t = new TownInfo { Kind = kind };
            switch (kind)
            {
                case "plaza": t.Name = "山门广场"; t.Radius = 44; t.SpawnX = 0; t.SpawnZ = 6; t.ExitX = 0; t.ExitZ = 30; t.ExitLabel = "下山 · 回地图"; t.Spots.AddRange(new[] { new Vector2(-6, -6), new Vector2(7, -9), new Vector2(0, -16), new Vector2(-12, 2), new Vector2(12, 3), new Vector2(0, 14) }); break;
                case "hall": t.Name = "传功殿"; t.Radius = 30; t.SpawnX = 0; t.SpawnZ = 9; t.ExitX = 0; t.ExitZ = 16.2f; t.ExitLabel = "出殿"; t.Spots.AddRange(new[] { new Vector2(-6, -6), new Vector2(6, -6), new Vector2(0, -12), new Vector2(-10, 0), new Vector2(10, 0), new Vector2(0, 2) }); break;
                case "quiet": t.Name = "静心院"; t.Radius = 28; t.SpawnX = -2; t.SpawnZ = 19; t.ExitX = 10; t.ExitZ = 26.2f; t.ExitLabel = "出院"; t.Spots.AddRange(new[] { new Vector2(-6, 6), new Vector2(6, 2), new Vector2(0, -6), new Vector2(-10, -4), new Vector2(10, -6), new Vector2(0, 12) }); break;
                case "herb": t.Name = "灵药圃"; t.Radius = 34; t.SpawnX = 0; t.SpawnZ = 17; t.ExitX = 0; t.ExitZ = 25.6f; t.ExitLabel = "出圃"; t.Spots.AddRange(new[] { new Vector2(-7, 4), new Vector2(7, 4), new Vector2(0, -6), new Vector2(-12, -6), new Vector2(12, -6), new Vector2(0, 8) }); break;
                case "duel": t.Name = "问剑台"; t.Radius = 27.5f; t.SpawnX = 0; t.SpawnZ = 20; t.ExitX = Mathf.Cos(Mathf.Atan2(13, 21)) * 24.2f; t.ExitZ = Mathf.Sin(Mathf.Atan2(13, 21)) * 24.2f; t.ExitLabel = "下台"; t.Spots.AddRange(new[] { new Vector2(-6, 8), new Vector2(6, 8), new Vector2(0, 0), new Vector2(-11, -2), new Vector2(11, -2), new Vector2(0, -9) }); break;
                default: t.Kind = "dock"; t.Name = "云海渡口"; t.Radius = 44; t.SpawnX = 0; t.SpawnZ = 21; t.ExitX = 0; t.ExitZ = 29.4f; t.ExitLabel = "归山"; t.Spots.AddRange(new[] { new Vector2(-8, 8), new Vector2(8, 6), new Vector2(0, -2), new Vector2(-14, 0), new Vector2(14, 0), new Vector2(0, -10) }); break;
            }
            return t;
        }

        static void Box(Transform p, Material m, float x, float y, float z, float sx, float sy, float sz) { Prim.Make(PrimitiveType.Cube, p, m, P(x, y, z), new Vector3(sx, sy, sz)); }
        static void Cyl(Transform p, Material m, float x, float y, float z, float r, float h) { Prim.Make(PrimitiveType.Cylinder, p, m, P(x, y + h / 2, z), new Vector3(r * 2, h / 2, r * 2)); }
        static void Roof(Transform p, Material m, float x, float y, float z, float w, float h) { var g = MeshLib.MakeCone(p, m, P(x, y, z), new Vector3(w, h, w)); g.transform.rotation = Quaternion.Euler(0, 45, 0); }

        public static TownInfo Build(string kind)
        {
            var info = Info(kind);
            if (kind == "plaza")
            {
                var r0 = Scenery.BuildBattle("plaza"); info.Root = r0; AddGate(r0.transform, 0, -26); AddGate(r0.transform, 0, 30); return info;
            }
            var root = new GameObject("Town_" + kind); info.Root = root; var t = root.transform;
            if (Scenery.Night) { ArtTown.Build(kind, info, t); AddGate(t, info.ExitX, info.ExitZ + 1); return info; }
            Color floorC = kind == "dock" ? new Color(.55f, .42f, .3f) : kind == "herb" ? new Color(.5f, .6f, .4f) : kind == "quiet" ? new Color(.7f, .72f, .66f) : new Color(.74f, .73f, .7f);
            var floor = Mats.Solid(floorC, .1f); var stone = Mats.Solid(new Color(.78f, .76f, .72f)); var wood = Mats.Solid(new Color(.45f, .28f, .2f)); var red = Mats.Solid(new Color(.65f, .2f, .16f)); var tile = Mats.Solid(new Color(.28f, .4f, .44f)); var white = Mats.Solid(new Color(.93f, .9f, .82f));
            Scenery.SetupLight(t, new Color(1f, .96f, .86f), 1.15f, new Color(.66f, .68f, .72f), new Color(.8f, .85f, .9f), .005f, new Color(.55f, .72f, .95f));
            Prim.Make(PrimitiveType.Cylinder, t, floor, P(0, -.5f, 0), new Vector3(info.Radius * 2, .5f, info.Radius * 2), "floor");
            MeshLib.MakeCone(t, Mats.Solid(new Color(.38f, .4f, .46f)), P(0, -1f, 0), new Vector3(info.Radius * 2 - 3, -info.Radius, info.Radius * 2 - 3));
            Scenery.CloudSea(t, -10f, 150, 100, 4, .6f, 24, 50); Scenery.Moon(t);
            for (int i = 0; i < 6; i++) { float a = i * 1.05f + .3f; Scenery.Spire(t, P(Mathf.Cos(a) * 110, (i % 3) * 9 - 6, Mathf.Sin(a) * 110), 28 + i * 4, 6 + (i % 3), Mats.Solid(new Color(.38f, .4f, .46f)), Mats.Solid(new Color(.35f, .5f, .35f))); }
            switch (kind)
            {
                case "hall":
                    Box(t, stone, 0, .4f, -16, 30, .8f, 16); Box(t, white, 0, 5, -20, 26, 8.4f, 8); Box(t, wood, 0, 4, -15.8f, 5, 6, .4f);
                    for (int i = -3; i <= 3; i++) Cyl(t, red, i * 4, .8f, -15, .6f, 8);
                    Roof(t, tile, 0, 9.2f, -18, 34, 7); Roof(t, tile, 0, 8f, -18, 30, 5);
                    for (int i = -1; i <= 1; i += 2) { Cyl(t, stone, i * 8, 0, 6, .5f, 2.5f); Box(t, Mats.Solid(new Color(1f, .85f, .4f)), i * 8, 2.8f, 6, .6f, .6f, .6f); }
                    break;
                case "quiet":
                    Box(t, white, 0, 3, -14, 18, 6, 8); Roof(t, tile, 0, 6, -14, 22, 4);
                    Prim.Make(PrimitiveType.Cylinder, t, Mats.Glass(new Color(.35f, .6f, .75f, .85f)), P(-8, .02f, 6), new Vector3(10, .02f, 7), "pond");
                    for (int i = 0; i < 26; i++) { float a = i * .62f; float rr = 20 + (i % 3) * 2; Cyl(t, Mats.Solid(new Color(.3f, .5f, .28f)), Mathf.Cos(a) * rr, 0, Mathf.Sin(a) * rr - 2, .12f, 5 + (i % 4)); }
                    Box(t, wood, 10, 1.5f, 24, 4, 3, .6f); Box(t, red, 8.4f, 1.5f, 24, .4f, 3, .5f); Box(t, red, 11.6f, 1.5f, 24, .4f, 3, .5f);
                    break;
                case "herb":
                    for (int i = -2; i <= 2; i++) for (int j = 0; j < 2; j++) { Box(t, Mats.Solid(new Color(.3f, .22f, .15f)), i * 6, .3f, -4 + j * 7, 4.5f, .6f, 3); Box(t, Mats.Solid(new Color(.3f, .6f + .1f * (i % 2), .3f)), i * 6, .75f, -4 + j * 7, 4f, .3f, 2.5f); }
                    Box(t, white, 0, 2.5f, -22, 12, 5, 6); Roof(t, tile, 0, 5, -22, 15, 3);
                    for (int i = -6; i <= 6; i++) Box(t, wood, i * 2.2f, .6f, 24, .2f, 1.2f, .2f);
                    break;
                case "duel":
                    Prim.Make(PrimitiveType.Cylinder, t, stone, P(0, .1f, 0), new Vector3(36, .4f, 36), "round");
                    Prim.Make(PrimitiveType.Cylinder, t, Mats.Solid(new Color(.25f, .25f, .3f)), P(0, .55f, 0), new Vector3(24, .1f, 24), "inner");
                    for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; Cyl(t, red, Mathf.Cos(a) * 20, 0, Mathf.Sin(a) * 20, .35f, 7); Box(t, Mats.Solid(new Color(.8f, .2f, .2f)), Mathf.Cos(a) * 20 + .8f, 6.2f, Mathf.Sin(a) * 20, 1.4f, .9f, .05f); }
                    for (int i = 0; i < 4; i++) Box(t, wood, -10 + i * 6.5f, 1.3f, -16, .3f, 2f, .3f);
                    break;
                default:
                    Prim.Make(PrimitiveType.Cube, t, wood, P(0, .1f, 0), new Vector3(16, .4f, 56), "pier");
                    for (int i = -12; i <= 12; i += 4) { Cyl(t, wood, -8, -4, i, .3f, 4.5f); Cyl(t, wood, 8, -4, i, .3f, 4.5f); }
                    Box(t, wood, 18, 1f, -6, 10, .8f, 4); MeshLib.MakeCone(t, Mats.Solid(new Color(.9f, .85f, .75f)), P(18, 2f, -6), new Vector3(3.5f, 5, 3.5f));
                    Box(t, white, -16, 2.4f, -10, 10, 4.5f, 6); Roof(t, tile, -16, 4.6f, -10, 13, 3);
                    break;
            }
            AddGate(t, info.ExitX, info.ExitZ + 1);
            return info;
        }

        static void AddGate(Transform t, float x, float z)
        {
            var red = Mats.Solid(new Color(.5f, .13f, .11f)); var tile = Mats.Solid(new Color(.14f, .24f, .3f));
            Cyl(t, red, x - 3, 0, z, .35f, 6); Cyl(t, red, x + 3, 0, z, .35f, 6); Box(t, red, x, 6.2f, z, 8, .6f, .8f); Box(t, tile, x, 6.9f, z, 9.5f, .5f, 1.4f);
        }

        public static GameObject ExitMarker(Transform parent, TownInfo i)
        {
            var g = Prim.Empty("exit", parent);
            Prim.Make(PrimitiveType.Cylinder, g.transform, Mats.Glass(new Color(1f, .88f, .5f, .22f), true), P(i.ExitX, 4, i.ExitZ), new Vector3(i.ExitR * 2, 4, i.ExitR * 2), "beam");
            Prim.Make(PrimitiveType.Cylinder, g.transform, Mats.Glass(new Color(1f, .9f, .55f, .55f)), P(i.ExitX, .06f, i.ExitZ), new Vector3(i.ExitR * 2, .03f, i.ExitR * 2), "ring");
            var tg = new GameObject("label"); tg.transform.SetParent(g.transform, false); tg.transform.position = P(i.ExitX, 8.5f, i.ExitZ);
            var tm = tg.AddComponent<TextMesh>(); tm.font = Fonts.Cjk; tm.text = i.ExitLabel; tm.anchor = TextAnchor.MiddleCenter; tm.fontSize = 64; tm.characterSize = .12f; tm.color = new Color(1f, .9f, .5f);
            if (tm.font != null) tg.GetComponent<MeshRenderer>().sharedMaterial = tm.font.material; tg.AddComponent<Billboard>();
            return g;
        }
    }
}
