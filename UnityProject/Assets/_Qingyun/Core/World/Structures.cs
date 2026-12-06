using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    public enum StructureKind { Dwelling, CourtyardHouse, Shop, Restaurant, Inn, Yamen, Temple, Pagoda, BellTower, Granary, Stable, Smithy, Workshop, Shrine, AncestralHall, Warehouse, Farmhouse, Pavilion, Archway, Bridge, Well, Wall, Gate, CornerTower, Stall, Tree, Statue, Lamp, Stairs, Rubble }
    public enum StructState { Intact, Damaged, Destroyed }

    public struct BoxCol
    {
        public float X, Z, HW, HD, Yaw, Y0, Y1;
        public BoxCol(float x, float z, float hw, float hd, float yaw, float y0, float y1) { X=x; Z=z; HW=hw; HD=hd; Yaw=yaw; Y0=y0; Y1=y1; }
        public float BoundR => MathF.Sqrt(HW*HW+HD*HD);
        public bool PointInside(Vec3 p, float pad)
        {
            if (p.Y < Y0-pad || p.Y > Y1+pad) return false;
            float c=MathF.Cos(Yaw), s=MathF.Sin(Yaw), dx=p.X-X, dz=p.Z-Z;
            return MathF.Abs(dx*c-dz*s)<=HW+pad && MathF.Abs(dx*s+dz*c)<=HD+pad;
        }
        public Vec3 PushOut(Vec3 p, float rad)
        {
            if (p.Y < Y0 || p.Y > Y1+1.7f) return p;
            float c=MathF.Cos(Yaw), s=MathF.Sin(Yaw), dx=p.X-X, dz=p.Z-Z;
            float lx=dx*c-dz*s, lz=dx*s+dz*c, ex=HW+rad-MathF.Abs(lx), ez=HD+rad-MathF.Abs(lz);
            if(ex<=0 || ez<=0) return p;
            if(ex<ez) lx += (lx<0?-ex:ex); else lz += (lz<0?-ez:ez);
            return new Vec3(X+lx*c+lz*s,p.Y,Z-lx*s+lz*c);
        }
    }

    public class Structure
    {
        /// <summary>器械(守城器械、床弩、拒马; 符箓的法坛 / 契坛也算): 近身斩可以拆(Sim.Combat.cs MeleeStructure)。按名字认, 各关建器械时名字以这几种开头。</summary>
        public bool IsMachine => Name.StartsWith("器械") || Name.StartsWith("床弩") || Name.StartsWith("拒马") || Name.StartsWith("法坛") || Name.StartsWith("契坛");
        public int Id; public StructureKind Kind; public string Name=""; public float X,Z,Yaw,W,D,H,Hp,MaxHp; public bool Indestructible; public StructState State;
        /// <summary>
        /// 大体量 / 承重的部件(城墙、角楼、城门楼、梁架、台沿、香炉这类): 五行诀摄取它不掉耐久(AI 只摄这类, 慢一倍), 开局破损也不碰它。
        /// 与能不能打坏无关 —— 2026-12-06 起敌方的部件一律可破坏(耐久调高), 原来靠 Indestructible 区分"摄不摄"的地方改看这个标记。
        /// </summary>
        public bool Massive;
        /// <summary>外壳参数(与 BuildingShell.Hollow 的入参一致, 外观层按它画墙/门洞/楼层): 层数、门洞宽、后墙是否开门、屋顶高。</summary>
        public int Floors = 1; public float DoorW = 2.2f; public bool BackDoor; public float RoofH = 1.6f; public bool Hollow; public List<BoxCol> Boxes=new List<BoxCol>(); public int Variant,Seed;
        /// <summary>
        /// 建筑耐久总系数(作用于各地图手填的耐久)。配合 Sim.StructRealmK(境界越高拆得越狠):
        /// 凡人建筑(民居 ~180、商铺 ~250、酒楼 ~420) 结丹 2~3 剑倒; 寺庙大殿/宝塔(~1000~1260) 元婴 3~4 剑倒, 剑气一下。
        /// </summary>
        public const float HpK = .3f;
        /// <summary>倒塌后瓦砾堆的底高 / 高度 / 占地系数(默认: 落在地面、高 1.2 米、占地 84%)。楼上的楼板块这类部件改成落在下一层、矮到能跨过去。</summary>
        public float RubbleY = 0, RubbleH = 1.2f, RubbleK = .42f;
        public void SetDestroyedBox()
        {
            Boxes.Clear(); Boxes.Add(new BoxCol(X,Z,MathF.Max(.5f,W*RubbleK),MathF.Max(.5f,D*RubbleK),Yaw,RubbleY,RubbleY+RubbleH));
        }
    }

    public enum MortalState { Hide, Cower, Flee, Rescued, Dead }
    public class Mortal
    {
        public int Id; public Vec3 Pos, FleeTarget; public float Yaw; public MortalState State; public int LookSeed; public bool Child,Female,Elder,HasFleeTarget; public float Hp=30; public int HouseId;
    }
}
