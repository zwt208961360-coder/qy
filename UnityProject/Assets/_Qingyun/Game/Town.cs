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
        static readonly System.Collections.Generic.Dictionary<int,GameObject> StructureViews=new System.Collections.Generic.Dictionary<int,GameObject>();
        public static void RefreshStructure(Qingyun.Core.Structure s)
        {
            GameObject g; if(s==null)return;
            if(StructureViews.TryGetValue(s.Id,out g)&&g!=null) TownKit.Refresh(s,g); else TownKit.Refresh(s);   // 废城与灵光寺共用 TownKit 的登记表
        }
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
                case "mortal_town": t.Name = "凡人城镇"; t.Radius = 190; t.SpawnX = 0; t.SpawnZ = 150; t.ExitX = 0; t.ExitZ = 170; t.ExitLabel = "离开废城"; t.Spots.AddRange(new[] { new Vector2(-43, 8), new Vector2(43, 9), new Vector2(-50, 48) }); break;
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
                // 青云山门: Tools/WebLab/shanmen.js 的纯代码建模(ShanmenModel.cs); 白昼天光/雾/落花由 EnvPolish → ShanmenDay 接上
                var r0 = new GameObject("Scenery_plaza"); info.Root = r0;
                Scenery.SetupLight(r0.transform, new Color(1f, .92f, .8f), 1.3f, new Color(.5f, .55f, .62f), new Color(.5f, .6f, .73f), .0024f, new Color(.2f, .42f, .74f));
                ShanmenModel.Build(r0.transform); ShanmenModel.Dress(r0.transform); return info;      // Dress: 山坡的草与落石(NatureDress, 只是外观)
            }
            if (kind == "mortal_town") return BuildMortalTown(info);
            if (kind == "lingguang_temple") return EvilScenes.BuildTemple(EvilScenes.TempleInfo(new TownInfo { Kind = kind }));   // 离线截图(QingyunShots)走这里; 游戏里 GameApp.BuildScene 已直接分支
            if (kind == "mountain_path") return EvilScenes.BuildMountainPath(EvilScenes.MountainInfo(new TownInfo { Kind = kind }));
            if (kind == "gu_palace") return PalaceScene.Build(PalaceScene.Info(new TownInfo { Kind = kind }));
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

        public const int MortalMountains = 20; public const float MortalMountainRing = 235f;
        static float MortalPeakR(int i) { return 24f + (i % 3) * 4f; }
        /// <summary>凡人城镇的碰撞体(Core 坐标): 废屋、血池石柱、外围山脉。</summary>
        public static void MortalColliders(System.Collections.Generic.List<Qingyun.Core.Collider> list)
        {
            for (int i = 0; i < MortalMountains; i++)
            {
                float a = i * Mathf.PI * 2 / MortalMountains, x = Mathf.Cos(a) * MortalMountainRing, z = Mathf.Sin(a) * MortalMountainRing, r = MortalPeakR(i);
                list.Add(new Qingyun.Core.Collider(x, z, r * .78f, -30, 200));
                Vector3 fl = new Vector3(-Mathf.Sin(a), 0, Mathf.Cos(a)); list.Add(new Qingyun.Core.Collider(x + fl.x * r * .46f, z + fl.z * r * .46f, r * .6f, -30, 200));
            }
        }

        static TownInfo BuildMortalTown(TownInfo info)
        {
            StructureViews.Clear();
            var root = new GameObject("Town_MortalRuins"); info.Root = root; var t = root.transform;
            var plan = Qingyun.Core.TownPlan.Build(1);
            TownKit.Reset(t, false);
            Scenery.SetupLight(t, new Color(.55f, .58f, .68f), .72f, new Color(.25f, .2f, .22f), new Color(.3f, .28f, .32f), .015f, new Color(.45f, .12f, .13f));
            var stone = Mats.Solid(new Color(.36f, .32f, .29f)); var wood = Mats.Solid(new Color(.24f, .15f, .12f));
            var blood = Mats.Glow(new Color(.42f, .018f, .028f), 1.2f);
            Prim.Make(PrimitiveType.Cube, t, Mats.Solid(new Color(.17f, .15f, .14f)), P(0, -1.02f, 0), new Vector3(560, 2, 560), "earth");
            // 城外野地换装(LevelDress.MortalTown): 城墙外的地面 / 城外大路 / 外围山换新画法, 城内照旧; false = 不支持, 全走旧画法
            bool nat = LevelDress.MortalTown(t, (x, z) => !NearStructure(plan, x, z, 1.5f), out var crag);
            BuildTownGround(t, plan, nat);
            // ---- 中央血池(保留原画法)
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
            var cloth = Mats.Solid(new Color(.42f, .035f, .055f));
            for (int i = 0; i < 4; i++)
            {
                float a = i * Mathf.PI * .5f + .35f, x = Mathf.Cos(a) * 23, z = Mathf.Sin(a) * 23;
                var rag = Prim.Make(PrimitiveType.Cube, t, cloth, P(x, 2.1f, z), new Vector3(.12f, 2.7f, 1.1f)); rag.transform.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 8 + i * 2);
                for (int k = 0; k < 5; k++) { float off = (k - 2) * .65f; var stoneChip = Prim.Make(PrimitiveType.Cube, t, stone, P(x + off, .12f, z + off * .7f), new Vector3(.8f + .2f * (k % 2), .22f, .45f)); stoneChip.transform.rotation = Quaternion.Euler(0, i * 17 + k * 11, 0); }
            }
            for (int i = 0; i < 8; i++) { float a = i * Mathf.PI / 4; var line = Prim.Make(PrimitiveType.Cube, t, blood, P(Mathf.Cos(a) * 12, .025f, Mathf.Sin(a) * 12), new Vector3(20, .035f, .18f)); line.transform.rotation = Quaternion.Euler(0, -a * Mathf.Rad2Deg, 0); }
            // ---- 全部结构(TownKit: 每座一个合并网格, 三态外观)
            var bt = Prim.Empty("structures", t).transform;
            foreach (var s in plan) StructureViews[s.Id] = TownKit.Build(s, bt);
            BuildTownProps(t, plan);
            var ridgeStone=nat?crag:Mats.Toon(new Color(.2f,.2f,.25f),.3f,new Color(.03f,.02f,.03f),.12f);      // 夜里的远山: 压暗成剪影, 交给雾去分层(换装后 = 崖壁, 种类 22)
            // 外围山脉: 碰撞体与此处同源(MortalColliders)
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

        /// <summary>按 64 米分块的顶点色网格(便于视锥剔除), 用于地面、街道、田地、杂物。</summary>
        class KitChunks
        {
            readonly Dictionary<int, KitMesh> _c = new Dictionary<int, KitMesh>(); readonly float _cell;
            public KitChunks(float cell) { _cell = cell; }
            public KitMesh At(float ux, float uz) { int key = (Mathf.FloorToInt(ux / _cell) + 100) * 1000 + Mathf.FloorToInt(uz / _cell) + 100; KitMesh k; if (!_c.TryGetValue(key, out k)) { k = new KitMesh(); _c[key] = k; } return k; }
            public void Build(Transform parent, string name) { foreach (var kv in _c) kv.Value.Build(name + "_" + kv.Key, parent, TownKit.Body, TownKit.Warm); _c.Clear(); }
        }
        static bool NearStructure(List<Qingyun.Core.Structure> plan, float x, float z, float pad)
        {
            foreach (var s in plan) { float r = Mathf.Max(s.W, s.D) * .5f + pad; float dx = s.X - x, dz = s.Z - z; if (dx * dx + dz * dz < r * r) return true; }
            return false;
        }

        /// <summary>地面(土/草顶点色网格) + 石板街 + 土巷 + 河渠 + 田垄。</summary>
        static void BuildTownGround(Transform t, List<Qingyun.Core.Structure> plan, bool natOuter = false)
        {
            var g = new KitChunks(64); var rnd = new System.Random(5);
            // 地面: 城内多夯土, 城外多草(natOuter: 城外 = 墙内 126 米以外交给换装地形, 城外四条大路改成地形上的土路)
            const float step = 6f, ext = 252f;
            for (float z = -ext; z < ext; z += step) for (float x = -ext; x < ext; x += step)
            {
                if (natOuter && Mathf.Max(Mathf.Abs(x + step * .5f), Mathf.Abs(z + step * .5f)) > 126) continue;
                bool inside = Mathf.Abs(x) < 130 && Mathf.Abs(z) < 130; float n = Mathf.PerlinNoise(x * .021f + 3, z * .021f + 7);
                Color c = inside ? Color.Lerp(new Color(.22f, .19f, .16f), new Color(.2f, .22f, .15f), n * .7f) : Color.Lerp(new Color(.17f, .22f, .14f), new Color(.24f, .23f, .16f), n);
                c *= .92f + (float)rnd.NextDouble() * .12f; c.a = 1;
                g.At(x, -z).Quad(P(x, 0, z), P(x + step, 0, z), P(x + step, 0, z + step), P(x, 0, z + step), c, Vector3.up);
            }
            // 石板街
            int si = 0;
            foreach (var st in Qingyun.Core.TownPlan.Streets)
            {
                if (natOuter && Mathf.Max(Mathf.Abs(st.X), Mathf.Abs(st.Z)) > 140) { si++; continue; }      // 城外大路
                float y = .02f + (si++ % 6) * .003f; bool alongZ = st.D >= st.W; float len = alongZ ? st.D : st.W, wid = alongZ ? st.W : st.D;
                int nl = Mathf.Max(1, Mathf.RoundToInt(len / 2.2f)), nw = Mathf.Max(1, Mathf.RoundToInt(wid / 1.6f)); float sl = len / nl, sw = wid / nw;
                for (int i = 0; i < nl; i++) for (int j = 0; j < nw; j++)
                {
                    float off = (j % 2) * sl * .5f, a0 = -len * .5f + i * sl + off, a1 = Mathf.Min(len * .5f, a0 + sl - .08f), b0 = -wid * .5f + j * sw, b1 = b0 + sw - .08f; if (a1 <= a0) continue;
                    float x0, x1, z0, z1; if (alongZ) { x0 = st.X + b0; x1 = st.X + b1; z0 = st.Z + a0; z1 = st.Z + a1; } else { x0 = st.X + a0; x1 = st.X + a1; z0 = st.Z + b0; z1 = st.Z + b1; }
                    float k = .85f + (float)rnd.NextDouble() * .22f; Color c = new Color(.33f * k, .32f * k, .31f * k);
                    if (rnd.NextDouble() < .04) continue;   // 缺砖
                    g.At((x0 + x1) * .5f, -(z0 + z1) * .5f).Quad(P(x0, y, z0), P(x1, y, z0), P(x1, y, z1), P(x0, y, z1), c, Vector3.up);
                }
                // 两侧排水沟(深色条)
                for (int sd = -1; sd <= 1; sd += 2)
                {
                    float e = sd * (wid * .5f + .15f);
                    for (int i = 0; i < nl; i++) { float a0 = -len * .5f + i * sl, a1 = a0 + sl; Vector3 p0 = alongZ ? P(st.X + e - .15f, .015f, st.Z + a0) : P(st.X + a0, .015f, st.Z + e - .15f), p2 = alongZ ? P(st.X + e + .15f, .015f, st.Z + a1) : P(st.X + a1, .015f, st.Z + e + .15f); g.At(p0.x, p0.z).Quad(p0, new Vector3(p2.x, p0.y, p0.z), p2, new Vector3(p0.x, p0.y, p2.z), new Color(.1f, .09f, .09f), Vector3.up); }
                }
            }
            // 土巷
            foreach (var a in Qingyun.Core.TownPlan.Alleys)
                g.At(a.X, -a.Z).Quad(P(a.X - a.W * .5f, .012f, a.Z - a.D * .5f), P(a.X + a.W * .5f, .012f, a.Z - a.D * .5f), P(a.X + a.W * .5f, .012f, a.Z + a.D * .5f), P(a.X - a.W * .5f, .012f, a.Z + a.D * .5f), new Color(.27f, .23f, .19f), Vector3.up);
            // 河渠: 水面 + 石砌岸 + 芦苇
            var water = new KitMesh();
            foreach (var r in Qingyun.Core.TownPlan.River)
            {
                water.Quad(P(r.X - r.W * .5f, .03f, r.Z - r.D * .5f), P(r.X + r.W * .5f, .03f, r.Z - r.D * .5f), P(r.X + r.W * .5f, .03f, r.Z + r.D * .5f), P(r.X - r.W * .5f, .03f, r.Z + r.D * .5f), Color.white, Vector3.up);
                bool alongZ = r.D >= r.W; float len = alongZ ? r.D : r.W; int n = Mathf.RoundToInt(len / 3f);
                for (int i = 0; i < n; i++)
                    for (int sd = -1; sd <= 1; sd += 2)
                    {
                        float u = -len * .5f + (i + .5f) * len / n; float x = alongZ ? r.X + sd * (r.W * .5f + .3f) : r.X + u, z = alongZ ? r.Z + u : r.Z + sd * (r.D * .5f + .3f);
                        if (NearStructure(plan, x, z, -3f) && Mathf.Abs(Mathf.Abs(z) - 130) < 4) continue;
                        var k = g.At(x, -z); float c = .4f + (float)rnd.NextDouble() * .08f;
                        k.Box(P(x, .14f, z), alongZ ? new Vector3(.6f, .34f, len / n - .06f) : new Vector3(len / n - .06f, .34f, .6f), new Color(c, c * .98f, c * .94f));
                        if (rnd.NextDouble() < .12) for (int q = 0; q < 5; q++) k.Box(P(x - sd * (.7f + (float)rnd.NextDouble() * .4f), .5f, z + (float)rnd.NextDouble() * 2 - 1), new Vector3(.05f, 1f + (float)rnd.NextDouble() * .6f, .05f), new Color(.3f, .38f, .2f), Quaternion.Euler((float)rnd.NextDouble() * 20 - 10, 0, (float)rnd.NextDouble() * 20 - 10));
                    }
            }
            var wg = water.Build("river water", t, TownKit.WaterMat, TownKit.Warm);
            TownKit.GlowBatchBegin(t);
            foreach (var r in Qingyun.Core.TownPlan.River) for (int i = 0; i < 10; i++) TownKit.Glow(t, P(r.X + ((float)rnd.NextDouble() - .5f) * r.W * .6f, .06f, r.Z - r.D * .45f + i * r.D * .1f), 1.6f, new Color(.45f, .6f, .8f, .18f));
            TownKit.GlowBatchEnd();
            // 田: 土底 + 田垄 + 庄稼
            foreach (var f in Qingyun.Core.TownPlan.Fields)
            {
                var k = g.At(f.X, -f.Z); bool ridgeZ = f.D >= f.W; float len = ridgeZ ? f.D : f.W, wid = ridgeZ ? f.W : f.D; int n = Mathf.Max(2, Mathf.RoundToInt(wid / 1.1f)); bool fallow = rnd.NextDouble() < .3;
                k.Box(P(f.X, .02f, f.Z), new Vector3(f.W, .04f, f.D), new Color(.2f, .15f, .11f));
                for (int i = 0; i < n; i++)
                {
                    float u = -wid * .5f + (i + .5f) * wid / n; Vector3 c = ridgeZ ? P(f.X + u, .1f, f.Z) : P(f.X, .1f, f.Z + u);
                    k.Box(c, ridgeZ ? new Vector3(.5f, .16f, len - .8f) : new Vector3(len - .8f, .16f, .5f), new Color(.27f, .2f, .14f));
                    if (fallow) continue;
                    for (int q = 0; q < 4; q++)
                    {
                        if (rnd.NextDouble() < .2) continue; float a0 = -len * .5f + .5f + q * (len - 1) / 4f, sl = (len - 1) / 4f - .4f, hh = .3f + (float)rnd.NextDouble() * .3f;
                        Vector3 cc = ridgeZ ? P(f.X + u, .18f + hh * .5f, f.Z + a0 + sl * .5f) : P(f.X + a0 + sl * .5f, .18f + hh * .5f, f.Z + u);
                        k.Box(cc, ridgeZ ? new Vector3(.32f, hh, sl) : new Vector3(sl, hh, .32f), new Color(.2f + (float)rnd.NextDouble() * .06f, .3f, .14f));
                    }
                }
            }
            g.Build(t, "ground");
        }

        /// <summary>街灯(多半熄了)、翻倒的杂物、血迹、城外坟地补几座小坟。</summary>
        /// <summary>亮着的街灯位置(世界坐标): EnvPolish 在这些位置放真正的点光源。</summary>
        public static readonly List<Vector3> LampLights = new List<Vector3>();
        static void BuildTownProps(Transform t, List<Qingyun.Core.Structure> plan)
        {
            var g = new KitChunks(64); var rnd = new System.Random(9); var pr = Prim.Empty("props", t).transform;
            TownKit.GlowBatchBegin(pr); LampLights.Clear();
            Color post = new Color(.24f, .16f, .11f);
            foreach (var st in Qingyun.Core.TownPlan.Streets)
            {
                bool alongZ = st.D >= st.W; float len = alongZ ? st.D : st.W, wid = alongZ ? st.W : st.D; float gap = wid >= 10 ? 17 : 26;
                for (float u = -len * .5f + 6; u < len * .5f - 4; u += gap)
                    for (int sd = -1; sd <= 1; sd += 2)
                    {
                        float x = alongZ ? st.X + sd * (wid * .5f + .7f) : st.X + u, z = alongZ ? st.Z + u : st.Z + sd * (wid * .5f + .7f);
                        if (x * x + z * z < 36 * 36 || NearStructure(plan, x, z, .6f)) continue;
                        var k = g.At(x, -z); var p = P(x, 0, z); bool fallen = rnd.NextDouble() < .15, lit = !fallen && rnd.NextDouble() < .55;
                        if (fallen) { k.Beam(p + new Vector3(0, .12f, 0), p + new Vector3(3.4f * (float)(rnd.NextDouble() - .5) * 2, .12f, 1.5f), .16f, .16f, post); k.Ellipsoid(p + new Vector3(1.2f, .2f, .8f), new Vector3(.27f, .2f, .27f), new Color(.3f, .07f, .06f), 6, 3); continue; }
                        k.Prism(p, .12f, .1f, 3.6f, 6, post); Vector3 arm = alongZ ? new Vector3(-sd * .7f, 0, 0) : new Vector3(0, 0, sd * .7f);
                        k.Beam(p + new Vector3(0, 3.45f, 0), p + arm + new Vector3(0, 3.45f, 0), .08f, .08f, post);
                        Vector3 lp = p + arm + new Vector3(0, 2.85f, 0); k.Beam(lp + new Vector3(0, .3f, 0), lp + new Vector3(0, .6f, 0), .02f, .02f, post);
                        k.Prism(lp + new Vector3(0, .26f, 0), .12f, .12f, .07f, 6, new Color(.15f, .1f, .08f));
                        k.Sub = lit ? 1 : 0; k.Ellipsoid(lp, new Vector3(.24f, .3f, .24f), lit ? new Color(1f, .32f, .16f) : new Color(.3f, .07f, .06f), 8, 4); k.Sub = 0;
                        if (lit) { TownKit.Glow(pr, lp, 1.5f, new Color(1f, .35f, .15f, .55f)); LampLights.Add(lp); }
                    }
            }
            // 街上杂物与血迹
            Color[] junk = { new Color(.38f, .27f, .18f), new Color(.3f, .22f, .15f), new Color(.55f, .48f, .32f), new Color(.45f, .42f, .4f) };
            for (int i = 0, made = 0; i < 400 && made < 90; i++)
            {
                var st = Qingyun.Core.TownPlan.Streets[rnd.Next(Qingyun.Core.TownPlan.Streets.Count)]; float x = st.X + ((float)rnd.NextDouble() - .5f) * st.W * .9f, z = st.Z + ((float)rnd.NextDouble() - .5f) * st.D * .9f;
                if (Mathf.Abs(x) > 128 || Mathf.Abs(z) > 128 || x * x + z * z < 33 * 33 || NearStructure(plan, x, z, .8f)) continue;
                var k = g.At(x, -z); var p = P(x, 0, z); made++; int kind = rnd.Next(5);
                if (kind == 0) k.Quad(p + new Vector3(-1.2f, .045f, -.8f), p + new Vector3(1.4f, .045f, -.6f), p + new Vector3(1f, .045f, .9f), p + new Vector3(-.9f, .045f, 1.1f), new Color(.22f, .02f, .03f), Vector3.up);
                else if (kind == 1) { k.Push(p + new Vector3(0, .35f, 0), Quaternion.Euler(90, rnd.Next(360), 0)); k.Prism(new Vector3(0, -.4f, 0), .35f, .38f, .8f, 8, junk[0]); k.Pop(); }
                else if (kind == 2) for (int q = 0; q < 3; q++) k.Box(p + new Vector3((float)rnd.NextDouble() * 2 - 1, .05f, (float)rnd.NextDouble() * 2 - 1), new Vector3(1.6f, .06f, .22f), junk[1], Quaternion.Euler(0, rnd.Next(180), 0));
                else if (kind == 3) k.Prism(p, .3f, .4f, .4f, 8, junk[2]);
                else k.Box(p + new Vector3(0, .3f, 0), new Vector3(.6f, .6f, .6f), junk[3] * .8f, Quaternion.Euler(0, rnd.Next(90), rnd.Next(2) * 25));
            }
            // 坟地补几座无碑小坟与枯树(没有碰撞, 只是远景)
            var graves = plan.FindAll(s => (s.Name ?? "").Contains("坟"));
            if (graves.Count > 0)
            {
                float cx = 0, cz = 0; foreach (var s in graves) { cx += s.X; cz += s.Z; } cx /= graves.Count; cz /= graves.Count;
                for (int i = 0, made = 0; i < 80 && made < 12; i++)
                {
                    float x = cx + ((float)rnd.NextDouble() - .5f) * 26, z = cz + ((float)rnd.NextDouble() - .5f) * 22; if (NearStructure(plan, x, z, 1.2f) || Mathf.Abs(x) < 137 && Mathf.Abs(z) < 137) continue;
                    var k = g.At(x, -z); var p = P(x, 0, z); made++;
                    k.Ellipsoid(p, new Vector3(.8f, .55f, 1.1f), new Color(.28f, .27f, .2f), 7, 3);
                    if (rnd.NextDouble() < .6) k.Box(p + new Vector3(0, .4f, -1.2f), new Vector3(.45f, .8f, .12f), new Color(.42f, .42f, .4f), Quaternion.Euler(rnd.Next(-15, 15), 0, rnd.Next(-15, 15)));
                    if (made % 4 == 0) TownKit.BroadTree(k, p + new Vector3(2.5f, 0, 1.5f), 6f, rnd, true, false);
                }
            }
            TownKit.GlowBatchEnd();
            g.Build(pr, "props");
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
