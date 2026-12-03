using System;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>战斗/城内场景环境: plaza(演武平台) / cloud(云海全程空战) / 城内圆形边界。</summary>
    public class ArenaEnv : WorldEnv
    {
        public float Radius = 44;
        public override float TerrainH(float x, float z)
        {
            if (Kind == "cloud") return -6;
            return Math.Sqrt(x * x + z * z) <= Radius + 6 ? 0 : -30;
        }
        public override bool Walkable(float x, float z)
        {
            if (Kind == "cloud" || Math.Sqrt(x * x + z * z) > Radius) return false;
            if (Kind == "mortal_town") foreach (var r in TownPlan.River) if (Math.Abs(x - r.X) < r.W * .5f && Math.Abs(z - r.Z) < r.D * .5f) return OnBridge(x, z);      // 河渠不能涉水, 走桥
            return true;
        }
        bool OnBridge(float x, float z)
        {
            foreach (var s in Structures)
            {
                if (s.Kind != StructureKind.Bridge || s.State == StructState.Destroyed) continue;
                foreach (var b in s.Boxes) if (b.PointInside(new Vec3(x, (b.Y0 + b.Y1) * .5f, z), .2f)) return true;
            }
            return false;
        }

        public static ArenaEnv Make(string kind)
        {
            var e = new ArenaEnv { Kind = kind };
            if (kind == "cloud") { e.SpawnX = 10; e.SpawnZ = 6; e.AirOnly = true; e.Radius = 120; }
            else { e.SpawnX = 0; e.SpawnZ = 6; e.AirOnly = false; e.Radius = 44; }
            if (kind == "plaza" || kind == "duel")
            {
                for (int i = 0; i < 8; i++) { float a = i * Mathf.PI * 2 / 8 + .2f; e.Colliders.Add(new Qingyun.Core.Collider(Mathf.Cos(a) * 30, Mathf.Sin(a) * 30 - 8, 1.1f, 0, 9)); }
            }
            return e;
        }
        public static ArenaEnv MakeTown(string kind, float radius)
        {
            var e = new ArenaEnv { Kind = kind, Radius = radius, SpawnX = 0, SpawnZ = 9 };
            if (kind == "mortal_town") { e.SpawnX=0; e.SpawnZ=150; e.FlyRadius=205; e.Destructible=true; e.Structures=TownPlan.Build(1); TownBuilder.MortalColliders(e.Colliders); }
            return e;
        }
    }
}
