        // 低模“山水”小件
        public static void Lantern(Transform parent, Vector3 p, float sc = 1f)
        {
            var st = Mats.Textured(LP.StoneTex, new Color(.55f, .6f, .62f), 1, 1, .5f);
            Prim.Make(PrimitiveType.Cube, parent, st, p + new Vector3(0, .35f * sc, 0), new Vector3(.4f, .7f, .4f) * sc);
            Prim.Make(PrimitiveType.Cube, parent, Mats.Toon(new Color(1f, .8f, .4f), 0, new Color(2.6f, 1.6f, .6f)), p + new Vector3(0, .95f * sc, 0), new Vector3(.34f, .34f, .34f) * sc);
            MeshObj("lanternRoof", parent, RoofMesh(), Mats.Toon(new Color(.2f, .27f, .32f), .5f), p + new Vector3(0, 1.1f * sc, 0), new Vector3(.34f, .3f, .34f) * sc);
        }
        public static void Banner(Transform parent, Vector3 p, Color c, float h = 6f)
        {
            Prim.Make(PrimitiveType.Cylinder, parent, Mats.Toon(new Color(.25f, .16f, .12f), .5f), p + new Vector3(0, h / 2, 0), new Vector3(.12f, h / 2, .12f));
            Prim.Make(PrimitiveType.Cube, parent, Mats.Toon(c, .6f), p + new Vector3(.55f, h - 1.3f, 0), new Vector3(1.1f, 2.2f, .06f));
            Prim.Make(PrimitiveType.Cube, parent, Mats.Toon(new Color(.9f, .75f, .3f), .4f), p + new Vector3(.55f, h - 2.4f, 0), new Vector3(1.1f, .12f, .08f));
        }
        public static GameObject Bridge(Transform parent, Vector3 from, Vector3 to)
        {
            var g = Prim.Empty("bridge", parent); var wood = Mats.Textured(LP.WoodTex, new Color(.7f, .5f, .38f), 1, 1, .6f); var rail = Mats.Toon(new Color(.45f, .22f, .16f), .6f);
            var d = to - from; float len = d.magnitude; var dir = d / len; var flat = new Vector3(dir.x, 0, dir.z).normalized; var rot = Quaternion.LookRotation(flat);
            float pitch = -Mathf.Atan2(dir.y, new Vector2(dir.x, dir.z).magnitude) * Mathf.Rad2Deg;
            int n = Mathf.CeilToInt(len / 1.1f);
            for (int i = 0; i < n; i++) { var p = from + d * ((i + .5f) / n); Prim.Make(PrimitiveType.Cube, g.transform, wood, p, new Vector3(3f, .18f, 1.0f)).transform.rotation = rot * Quaternion.Euler(pitch, 0, 0); }
            for (int s = -1; s <= 1; s += 2)
            {
                var side = rot * new Vector3(1.45f * s, 0, 0); var a = from + side + Vector3.up * .9f; var b = to + side + Vector3.up * .9f;
                var q = Prim.Make(PrimitiveType.Cube, g.transform, rail, (a + b) / 2, new Vector3(.1f, .1f, (b - a).magnitude)); q.transform.rotation = Quaternion.LookRotation(b - a);
                for (int i = 0; i <= n; i += 4) { var pp = from + d * (i / (float)n) + side; Prim.Make(PrimitiveType.Cube, g.transform, rail, pp + Vector3.up * .45f, new Vector3(.12f, .9f, .12f)); }
            }
            return g;
        }
        public static GameObject Island(Transform parent, Vector3 pos, float r, int seed, bool temple)
        {
            var g = Prim.Empty("island", parent); g.transform.position = pos;
            MeshObj("under", g.transform, RockMesh(seed, r * 1.7f, r * .98f, 10, 10), Mats.Toon(Color.white, .5f, null, .6f), Vector3.zero, Vector3.one, Quaternion.Euler(180, 0, 0));
            Prim.Make(PrimitiveType.Cylinder, g.transform, Mats.Toon(new Color(.2f, .42f, .26f), .6f), new Vector3(0, .12f, 0), new Vector3(r * 2f, .14f, r * 2f), "grass");
            var rnd = new System.Random(seed); int np = 2 + rnd.Next(4);
            for (int i = 0; i < np; i++) { float a = (float)(rnd.NextDouble() * 6.28), d = (float)rnd.NextDouble() * r * .7f; Pine(g.transform, new Vector3(Mathf.Cos(a) * d, .2f, Mathf.Sin(a) * d), .8f + (float)rnd.NextDouble() * .6f, seed + i); }
            if (temple) Pavilion(g.transform, new Vector3(0, .2f, 0), 1.2f);
            Prim.Make(PrimitiveType.Cube, g.transform, Mats.ToonAlpha(new Color(.75f, .95f, 1f, .5f), .8f), new Vector3(r * .85f, -r * .95f, 0), new Vector3(.9f, r * 1.9f, .5f), "waterfall");
            return g;
        }

        public static GameObject BuildNightBattle(string kind)
        {
            var root = new GameObject("Scenery_" + kind); bool cloud = kind == "cloud";
            var fog = new Color(.055f, .15f, .2f);
            Scenery.SetupLight(root.transform, new Color(.55f, .72f, 1f), .85f, new Color(.16f, .24f, .32f), fog, cloud ? .0045f : .0055f, new Color(.1f, .3f, .4f));
            Scenery.Sun.transform.rotation = Quaternion.Euler(38, 150, 0);
            var T = root.transform;
            if (!cloud)
            {
                float R = 44; var stone = Mats.Textured(LP.StoneTex, new Color(.5f, .58f, .6f), 10, 10, .7f); var floor = Mats.Textured(LP.StoneTex, new Color(.42f, .5f, .54f), 22, 22, 0f); var dark = Mats.Textured(LP.StoneTex, new Color(.17f, .22f, .28f), 5, 5, .7f); var rock = Mats.Toon(Color.white, .5f, null, .6f);
                Prim.Make(PrimitiveType.Cylinder, T, floor, new Vector3(0, -.55f, 0), new Vector3(R * 2, .55f, R * 2), "platform");
                Prim.Make(PrimitiveType.Cylinder, T, dark, new Vector3(0, -.5f, -8), new Vector3(20, .56f, 20), "inlay");
                Prim.Make(PrimitiveType.Cylinder, T, stone, new Vector3(0, -.48f, -8), new Vector3(17, .6f, 17), "inlay2");
                Prim.Make(PrimitiveType.Cylinder, T, Mats.Glow(new Color(.4f, 1f, 1f, .55f), 1.6f, false), new Vector3(0, -.19f, -8), new Vector3(18.5f, .01f, 18.5f), "glowRing");
                MeshObj("underrock", T, RockMesh(77, R * 1.5f, R * .98f, 12, 12), rock, new Vector3(0, -1.1f, 0), Vector3.one, Quaternion.Euler(180, 0, 0));
                for (int i = 0; i < 8; i++)
                {
                    float a = i * Mathf.PI * 2 / 8 + .2f; var p = new Vector3(Mathf.Cos(a) * 30, 0, -(Mathf.Sin(a) * 30 - 8));
                    Prim.Make(PrimitiveType.Cube, T, stone, p + Vector3.up * .5f, new Vector3(3.2f, 1f, 3.2f), "base");
                    Prim.Make(PrimitiveType.Cylinder, T, stone, p + Vector3.up * 5f, new Vector3(2.0f, 4.0f, 2.0f), "pillar");
                    Prim.Make(PrimitiveType.Cube, T, dark, p + Vector3.up * 9.2f, new Vector3(3.2f, .5f, 3.2f), "cap");
                    Prim.Make(PrimitiveType.Cube, T, Mats.Toon(new Color(.6f, 1f, 1f), 0, new Color(1.2f, 2.6f, 2.8f)), p + Vector3.up * 10.2f, new Vector3(.8f, .8f, .8f), "lamp");
                }
                for (int i = 0; i < 24; i++)
                {
                    float a = i * Mathf.PI * 2 / 24; var q = Prim.Make(PrimitiveType.Cube, T, i % 2 == 0 ? stone : dark, new Vector3(Mathf.Cos(a) * (R - .3f), .45f, Mathf.Sin(a) * (R - .3f)), new Vector3(3.4f, .9f, .6f)); q.transform.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
                    if (i % 3 == 0) Lantern(T, new Vector3(Mathf.Cos(a) * (R - .6f), .9f, Mathf.Sin(a) * (R - .6f)), 1.4f);
                }
                for (int i = 0; i < 4; i++) { float a = i * Mathf.PI / 2 + .8f; Banner(T, new Vector3(Mathf.Cos(a) * 17f, 0, -8 + Mathf.Sin(a) * 17f), i % 2 == 0 ? new Color(.5f, .1f, .12f) : new Color(.12f, .3f, .38f), 7f); }
                for (int i = 0; i < 2; i++) { float a = i * Mathf.PI + 1.6f; var from = new Vector3(Mathf.Cos(a) * (R - 1), -.1f, Mathf.Sin(a) * (R - 1)); var to = new Vector3(Mathf.Cos(a) * (R + 55), 6f + i * 5, Mathf.Sin(a) * (R + 55)); Bridge(T, from, to); }
            }
            var rnd = new System.Random(cloud ? 3 : 11);
            for (int k = 0; k < 3; k++)
            {
                int n = 9 + k * 5; float dist = 95 + k * 70;
                for (int i = 0; i < n; i++)
                {
                    double a = i * (Math.PI * 2 / n) + rnd.NextDouble() * .5; float d = dist + (float)rnd.NextDouble() * 45, h = 40 + (float)rnd.NextDouble() * 90 + k * 25, r = 8 + (float)rnd.NextDouble() * 12;
                    Peak(T, new Vector3((float)(Math.Cos(a) * d), -24 + (float)rnd.NextDouble() * 18 - k * 8, (float)(Math.Sin(a) * d)), h, r, 100 + k * 40 + i, k == 0);
                }
            }
            for (int i = 0; i < 7; i++) { double a = i * .9 + .3; float d = 55 + (i % 3) * 22; Island(T, new Vector3((float)(Math.Cos(a) * d), 10 + (i % 4) * 7, (float)(Math.Sin(a) * d)), 5 + (i % 3) * 2, 300 + i, i % 2 == 0); }
            MistFloor(T, cloud ? -11f : -16f, 420, new Color(.1f, .28f, .34f, .72f));
            CloudLayer(T, cloud ? -9f : -14f, 260, 70, 5, new Color(.8f, .95f, 1f, .8f), 40, 80, .5f);
            CloudLayer(T, -2f, 240, 28, 6, new Color(.7f, .9f, 1f, .5f), 40, 80, -.35f);
            if (cloud) { CloudLayer(T, 28f, 220, 18, 8, new Color(.8f, .92f, 1f, .35f), 40, 80, .3f); CloudLayer(T, 78f, 230, 14, 9, new Color(.85f, .95f, 1f, .3f), 50, 90, -.2f); }
            Moon(T, new Vector3(-.5f, .25f, 1f), 200);
            SwordRain(T);
            return root;
        }
    }

