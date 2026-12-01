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
        static Material _poolRippleMat;
        static Vector3 P(float x, float y, float z) { return new Vector3(x, y, -z); }

        static void AddPoolRipple(Transform parent,float radius,float phase)
        {
            var g=new GameObject("blood surface ripple"); g.transform.SetParent(parent,false); g.transform.localPosition=P(0,.635f,0);
            var lr=g.AddComponent<LineRenderer>(); lr.useWorldSpace=false; lr.loop=false; lr.positionCount=65; lr.startWidth=.09f; lr.endWidth=.045f; lr.numCapVertices=2; lr.numCornerVertices=2;
            if(_poolRippleMat==null) _poolRippleMat=Mats.Glass(new Color(.88f,.055f,.09f,.7f));
            lr.sharedMaterial=_poolRippleMat; lr.startColor=new Color(1f,.16f,.2f,.76f); lr.endColor=new Color(.45f,.015f,.035f,.22f);
            for(int i=0;i<65;i++)
            {
                float a=i/64f*Mathf.PI*2f+phase, irregular=1f+.025f*Mathf.Sin(a*5f+phase);
                lr.SetPosition(i,new Vector3(Mathf.Cos(a)*radius*irregular,0,Mathf.Sin(a)*radius*irregular));
            }
        }

        public static TownInfo Info(string kind)
        {
            var t = new TownInfo { Kind = kind };
            switch (kind)
            {
                case "mortal_town": t.Name = "凡人城镇"; t.Radius = 110; t.SpawnX = 0; t.SpawnZ = 82; t.ExitX = 0; t.ExitZ = 99; t.ExitLabel = "离开废城"; t.Spots.AddRange(new[] { new Vector2(-43, 8), new Vector2(43, 9), new Vector2(-50, 48) }); break;
                case "plaza": t.Name = "山门广场"; t.Radius = 44; t.SpawnX = 0; t.SpawnZ = 6; t.ExitX = 0; t.ExitZ = 30; t.ExitLabel = "下山 · 回地图"; t.Spots.AddRange(new[] { new Vector2(-6, -6), new Vector2(7, -9), new Vector2(0, -16), new Vector2(-12, 2), new Vector2(12, 3), new Vector2(0, 14), new Vector2(0, 0) }); break;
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

        static void RuinGable(Transform p, Material roof, Material wood, float x, float y, float z, float w, int seed)
        {
            float half = w * .57f, rise = w * .32f, panelLen = w * .88f;
            float angle = Mathf.Atan2(rise, half) * Mathf.Rad2Deg;
            var left = Prim.Make(PrimitiveType.Cube,p,roof,P(x-half*.5f,y+rise*.5f,z),new Vector3(half*1.16f,.34f,panelLen),"left roof slope");
            var right = Prim.Make(PrimitiveType.Cube,p,roof,P(x+half*.5f,y+rise*.5f,z),new Vector3(half*1.16f,.34f,panelLen),"right roof slope");
            left.transform.localRotation=Quaternion.Euler(0,0,angle); right.transform.localRotation=Quaternion.Euler(0,0,-angle);
            var ridge=Prim.Make(PrimitiveType.Cube,p,wood,P(x,y+rise+.07f,z),new Vector3(.2f,.24f,panelLen*1.08f),"exposed roof ridge");
            if(seed%3==0)
            {
                right.transform.localPosition+=new Vector3(.55f,.05f,.15f);
                right.transform.localRotation*=Quaternion.Euler(0,0,18f);
            }
            if(seed%4==0)
            {
                var hole=Prim.Make(PrimitiveType.Cube,p,Mats.Solid(new Color(.09f,.075f,.075f)),P(x-half*.2f,y+rise*.63f,z),new Vector3(half*.3f,.08f,panelLen*.42f),"collapsed roof opening");
                hole.transform.localRotation=Quaternion.Euler(0,0,angle);
            }
            for(int slat=0;slat<4;slat++)
            {
                float zz=z-panelLen*.36f+slat*(panelLen*.24f);
                var beam=Prim.Make(PrimitiveType.Cube,p,wood,P(x,y+rise*.32f,zz),new Vector3(w*1.15f,.12f,.1f),"broken roof rafter");
                beam.transform.localRotation=Quaternion.Euler(0,0,angle*.55f);
            }
        }

        public static TownInfo Build(string kind)
        {
            var info = Info(kind);
            if (kind == "plaza")
            {
                var r0 = Scenery.BuildBattle("plaza"); info.Root = r0; AddGate(r0.transform, 0, -26); AddGate(r0.transform, 0, 30); AddPlazaDetails(r0.transform); return info;
            }
            if (kind == "mortal_town") return BuildMortalTown(info);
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

        public const int MortalMountains = 14; public const float MortalMountainRing = 134f;
        static float MortalPeakR(int i) { return 24f + (i % 3) * 4f; }
        /// <summary>凡人城镇的碰撞体(Core 坐标): 废屋、血池石柱、外围山脉。</summary>
        public static void MortalColliders(System.Collections.Generic.List<Qingyun.Core.Collider> list)
        {
            for (int i = 0; i < 18; i++)
            {
                float a = i * 2.39996f, r = 42 + (i % 3) * 12, w = 9 + (i % 3) * 2, h = 4 + (i % 4) * .6f;
                list.Add(new Qingyun.Core.Collider(Mathf.Cos(a) * r, Mathf.Sin(a) * r, w * .55f, -2, h + 4));
            }
            for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4; list.Add(new Qingyun.Core.Collider(Mathf.Cos(a) * 18, Mathf.Sin(a) * 18, .6f, -2, 5.2f)); }
            for (int i = 0; i < MortalMountains; i++)
            {
                float a = i * Mathf.PI * 2 / MortalMountains, x = Mathf.Cos(a) * MortalMountainRing, z = Mathf.Sin(a) * MortalMountainRing, r = MortalPeakR(i);
                list.Add(new Qingyun.Core.Collider(x, z, r * .78f, -30, 200));
                Vector3 fl = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)); list.Add(new Qingyun.Core.Collider(x + fl.x * r * .46f, z + fl.z * r * .46f, r * .6f, -30, 200));
            }
        }

        static TownInfo BuildMortalTown(TownInfo info)
        {
            var root = new GameObject("Town_MortalRuins"); info.Root = root; var t = root.transform;
            Scenery.SetupLight(t, new Color(.55f, .58f, .68f), .72f, new Color(.25f, .2f, .22f), new Color(.3f, .28f, .32f), .015f, new Color(.45f, .12f, .13f));
            var dirt = Mats.Solid(new Color(.19f, .17f, .16f)); var road = Mats.Solid(new Color(.32f, .29f, .27f));
            var stone = Mats.Solid(new Color(.36f, .32f, .29f)); var wood = Mats.Solid(new Color(.24f, .15f, .12f));
            var roof = Mats.Solid(new Color(.18f, .2f, .22f)); var blood = Mats.Glow(new Color(.42f, .018f, .028f), 1.2f);
            Prim.Make(PrimitiveType.Cube, t, dirt, P(0, -1.3f, 0), new Vector3(220, 2, 220), "earth");
            Prim.Make(PrimitiveType.Cube, t, road, P(0, -.2f, 0), new Vector3(15, .25f, 178), "main road");
            Prim.Make(PrimitiveType.Cube, t, road, P(0, -.18f, 2), new Vector3(174, .25f, 15), "cross road");
            Prim.Make(PrimitiveType.Cylinder, t, stone, P(0, -.02f, 0), new Vector3(62, .4f, 62), "square");
            var basalt = Mats.Solid(new Color(.23f,.2f,.22f)); var rimStone = Mats.Solid(new Color(.43f,.36f,.34f));
            Prim.Make(PrimitiveType.Cylinder, t, basalt, P(0, .13f, 0), new Vector3(28.8f, .24f, 28.8f), "basin foundation");
            Prim.Make(PrimitiveType.Cylinder, t, rimStone, P(0, .29f, 0), new Vector3(26.2f, .2f, 26.2f), "cut stone outer lip");
            Prim.Make(PrimitiveType.Cylinder, t, Mats.Solid(new Color(.14f, .1f, .11f)), P(0, .39f, 0), new Vector3(24.8f, .22f, 24.8f), "inner basin");
            Prim.Make(PrimitiveType.Cylinder, t, blood, P(0, .53f, 0), new Vector3(20.8f, .1f, 20.8f), "blood pool surface");
            Prim.Make(PrimitiveType.Cylinder, t, Mats.Glow(new Color(.19f,.012f,.024f),.35f), P(0, .591f, 0), new Vector3(15.4f, .025f, 15.4f), "dark pool heart");
            AddPoolRipple(t,3.9f,.2f); AddPoolRipple(t,7.1f,1.1f); AddPoolRipple(t,9.65f,2.2f);
            for(int ring=0;ring<2;ring++) for(int i=0;i<24;i++)
            {
                float a=i*Mathf.PI*2/24f, r=ring==0?12.7f:14.3f;
                var inlay=Prim.Make(PrimitiveType.Cube,t,ring==0?blood:rimStone,P(Mathf.Cos(a)*r,.66f,Mathf.Sin(a)*r),new Vector3(.92f,.045f,.18f));
                inlay.transform.rotation=Quaternion.Euler(0,-a*Mathf.Rad2Deg,0);
            }
            // Four broad steps give the basin a clear approach and a believable scale for people.
            for(int side=0;side<4;side++)
            {
                float a=side*Mathf.PI*.5f; Vector3 dir=new Vector3(Mathf.Cos(a),0,Mathf.Sin(a));
                for(int step=0;step<3;step++)
                {
                    float dist=14.7f+step*1.35f; var stair=Prim.Make(PrimitiveType.Cube,t,step==2?rimStone:stone,P(dir.x*dist,.13f+step*.075f,dir.z*dist),new Vector3(4.2f,.26f,1.4f));
                    stair.transform.rotation=Quaternion.Euler(0,-a*Mathf.Rad2Deg-90f,0);
                }
            }
            for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4, x = Mathf.Cos(a) * 18, z = Mathf.Sin(a) * 18; Cyl(t, wood, x, 0, z, .55f, 4.5f); Box(t, blood, x, 4.8f, z, .3f, .2f, .3f); }
            var cloth = Mats.Solid(new Color(.42f, .035f, .055f)); var lantern = Mats.Glow(new Color(1f, .2f, .08f), 1.5f);
            for (int i = 0; i < 10; i++)
            {
                float z = -78 + i * 17;
                foreach (float side in new[] { -10f, 10f })
                {
                    Cyl(t, wood, side, 0, z, .18f, 3.6f); Box(t, lantern, side, 3.9f, z, .48f, .6f, .48f);
                }
            }
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * .5f + .35f, x = Mathf.Cos(a) * 23, z = Mathf.Sin(a) * 23;
                var rag = Prim.Make(PrimitiveType.Cube, t, cloth, P(x, 2.1f, z), new Vector3(.12f, 2.7f, 1.1f)); rag.transform.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 8 + i * 2);
                for (int k = 0; k < 5; k++) { float off = (k - 2) * .65f; var stoneChip = Prim.Make(PrimitiveType.Cube, t, stone, P(x + off, .12f, z + off * .7f), new Vector3(.8f + .2f * (k % 2), .22f, .45f)); stoneChip.transform.rotation = Quaternion.Euler(0, i * 17 + k * 11, 0); }
            }
            for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4; var line = Prim.Make(PrimitiveType.Cube, t, blood, P(Mathf.Cos(a) * 12, .025f, Mathf.Sin(a) * 12), new Vector3(20, .035f, .18f)); line.transform.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0); }
            for (int i = 0; i < 18; i++)
            {
                float a = i * 2.39996f, r = 42 + (i % 3) * 12, x = Mathf.Cos(a) * r, z = Mathf.Sin(a) * r;
                float w = 9 + (i % 3) * 2, h = 4 + (i % 4) * .6f;
                var house=Prim.Empty("ruined_house_"+i,t); house.transform.localPosition=P(x,0,z);
                // Keep the broken facades and doorways oriented toward the blood-pool square.
                house.transform.localRotation=Quaternion.LookRotation(new Vector3(x,0,-z).normalized,Vector3.up);
                Box(house.transform, stone, 0, h * .5f, 0, w, h, w * .72f); Box(house.transform, wood, w * .35f, 1.4f, w * .37f, .14f, 2.8f, .16f);
                RuinGable(house.transform,roof,wood,0,h+.15f,0,w,i);
                if (i % 3 != 1) Box(house.transform, wood, -w * .25f, h * .48f, -w * .38f, w * .24f, h * .9f, .2f);
                // Add readable facade structure: lintel, broken shutters, and a dark open doorway.
                Box(house.transform, wood, 0, 2.65f, w * .365f, w * .44f, .22f, .26f);
                Box(house.transform, Mats.Solid(new Color(.09f,.075f,.075f)), w*.1f, 1.15f, w*.367f, w*.24f, 2.2f, .11f);
                for(int side=-1;side<=1;side+=2)
                {
                    Box(house.transform, wood, side*w*.29f, 1.15f, w*.39f, .18f, 2.45f, .2f);
                    if((i+side)%3!=0) { var shutter=Prim.Make(PrimitiveType.Cube,house.transform,wood,P(side*w*.56f,2.15f,w*.39f),new Vector3(w*.18f,.9f,.16f)); shutter.transform.localRotation=Quaternion.Euler(0,side*14,side*8); }
                }
                Box(house.transform, stone, 0, .24f, w*.5f, w*.72f, .28f, .72f);
                var beam = Prim.Make(PrimitiveType.Cube, house.transform, wood, P(w * .8f, .3f, 1), new Vector3(w * .9f, .35f, .45f)); beam.transform.localRotation = Quaternion.Euler(0, i * 23, 9);
                if (i % 2 == 0) Cyl(house.transform, stone, -w, 0, 4, .65f, 1.2f);
            }
            var ridgeStone=Mats.Toon(new Color(.42f,.45f,.48f),.3f,new Color(.08f,.06f,.075f),.12f);
            // 外围山脉: 整体在可行走半径(110)之外, 出生点(0,82)不会落进山里; 碰撞体与此处同源(MortalColliders)
            for (int i = 0; i < MortalMountains; i++)
            {
                float a=i*Mathf.PI*2/MortalMountains, x=Mathf.Cos(a)*MortalMountainRing, z=Mathf.Sin(a)*MortalMountainRing;
                float h=27f+(i%4)*5.5f, r=MortalPeakR(i);
                Art.Peak(t,P(x,-4,z),h,r,1100+i,false,ridgeStone);
                Vector3 flank=new Vector3(-Mathf.Sin(a),0,Mathf.Cos(a));
                Art.Peak(t,P(x+flank.x*r*.46f,-4,z+flank.z*r*.46f),h*.58f,r*.76f,1200+i,false,ridgeStone);
            }
            AddGate(t, info.ExitX, info.ExitZ); return info;
        }

        static void AddPlazaDetails(Transform t)
        {
            var tileA = Mats.Solid(new Color(.57f, .59f, .63f), .12f); var tileB = Mats.Solid(new Color(.43f, .47f, .53f), .18f);
            var gold = Mats.Solid(new Color(.72f, .55f, .29f)); var light = Mats.Glow(new Color(.72f, .83f, 1f), 1.1f);
            // 三道环形石砖和细金属嵌线，让广场中央有明确的礼仪中轴与尺度。
            for (int ring = 0; ring < 3; ring++)
            {
                float radius = 12 + ring * 6;
                for (int i = 0; i < 32; i++)
                {
                    float a = i * Mathf.PI * 2 / 32, x = Mathf.Cos(a) * radius, z = Mathf.Sin(a) * radius;
                    var slab = Prim.Make(PrimitiveType.Cube, t, (i + ring) % 3 == 0 ? tileB : tileA, P(x, .025f, z), new Vector3(3.35f, .08f, .82f));
                    slab.transform.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0);
                }
            }
            for (int i = 0; i < 8; i++)
            {
                float a = i * Mathf.PI / 4, x = Mathf.Cos(a) * 27, z = Mathf.Sin(a) * 27;
                Cyl(t, gold, x, 0, z, .62f, .28f); Cyl(t, tileA, x, .18f, z, .28f, 3.3f);
                var lamp = Prim.Make(PrimitiveType.Sphere, t, light, P(x, 3.75f, z), Vector3.one * .55f, "云纹灯"); lamp.AddComponent<Drift>().Speed = 5;
            }
            for (int i = -4; i <= 4; i++)
            {
                if (i == 0) continue;
                Box(t, tileB, i * 2.1f, .07f, -31 + (i % 2) * 1.1f, 1.7f, .14f, 2.2f);
                Box(t, tileA, i * 2.1f, .07f, 31 - (i % 2) * 1.1f, 1.7f, .14f, 2.2f);
            }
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
