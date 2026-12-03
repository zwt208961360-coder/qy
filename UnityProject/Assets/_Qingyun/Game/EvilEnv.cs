using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>邪道线第一关: 青云山道(地形/可走/山石碰撞与 MountainPath 同源)。</summary>
    public class MountainEnv : WorldEnv
    {
        public MountainEnv()
        {
            Kind = "mountain_path"; AirOnly = false; FlyRadius = MountainPath.Radius; SpawnX = -22; SpawnZ = 18;
            MinFlyY = MountainPath.WaterY + .6f; FallY = -20;      // 江面以上可低飞; 谷底低于默认 -9
            Colliders.AddRange(MountainPath.Rocks(11));      // 与 EvilScenes.BuildMountainPath 的山石同一种子
        }
        public override float TerrainH(float x, float z) => MountainPath.Height(x, z);
        public override bool Walkable(float x, float z) => MountainPath.Walkable(x, z);
    }

    /// <summary>邪道线第二关: 灵光寺(台地/石阶/悬崖 + TemplePlan 的可破坏建筑)。</summary>
    public class TempleEnv : WorldEnv
    {
        public TempleEnv()
        {
            Kind = "lingguang_temple"; AirOnly = false; FlyRadius = 150; Destructible = true;
            SpawnX = 0; SpawnZ = EvilSpawnZ;      // 石阶底部(高约 -14); 坠崖阈值按本场景放宽
            MinFlyY = -80; FallY = -70;
            Structures = TemplePlan.Build();
        }
        public const float EvilSpawnZ = 118;
        public override float TerrainH(float x, float z) => TemplePlan.Height(x, z);
        public override bool Walkable(float x, float z) => TemplePlan.Walkable(x, z);
    }

    /// <summary>邪道线第三关: 古修洞府(地下溶洞里的宫阙 + PalacePlan 的可破坏建筑; 洞壁之外不可走)。</summary>
    public class PalaceEnv : WorldEnv
    {
        public PalaceEnv()
        {
            Kind = "gu_palace"; AirOnly = false; FlyRadius = PalacePlan.Radius; Destructible = true;
            SpawnX = PalacePlan.PlayerSpawn.X; SpawnZ = PalacePlan.PlayerSpawn.Z;
            MinFlyY = -6; FallY = -9;      // 宫内地面 0, 灵池浅凹 -0.9
            Structures = PalacePlan.Build();
        }
        public override float TerrainH(float x, float z) => PalacePlan.Height(x, z);
        public override bool Walkable(float x, float z) => PalacePlan.Walkable(x, z);
    }
}

namespace Qingyun.Game
{
    /// <summary>邪道线新角色的外观补丁: 灯师光头(去掉 LP.Humanoid 的发罩/发髻/鬓发) + 胸前念珠。</summary>
    public static class EvilLooks
    {
        static readonly string[] HairParts = { "hair", "hairBack", "bangs", "bangsSideL", "bangsSideR", "lockL", "lockR", "sideBurnL", "sideBurnR", "sideburnL", "sideburnR", "bun", "bunBand", "pin", "longHairBack", "hairLockL", "hairLockR" };

        public static void Monk(UnityEngine.Transform body, UnityEngine.Transform head, UnityEngine.Material mat)
        {
            if (head != null)
                foreach (var n in HairParts) { var c = head.Find(n); if (c != null) UnityEngine.Object.DestroyImmediate(c.gameObject); }
            if (body == null) return;
            // 念珠: 一圈深褐木珠挂在颈前, 正前方垂下一颗赤色母珠
            var bead = LP.Ball(new UnityEngine.Color(.32f, .18f, .1f), 8, 4); var red = LP.Ball(new UnityEngine.Color(.7f, .16f, .1f), 8, 4);
            const int N = 18;
            for (int i = 0; i < N; i++)
            {
                float a = i * UnityEngine.Mathf.PI * 2 / N, front = UnityEngine.Mathf.Max(0, UnityEngine.Mathf.Cos(a));
                var p = new UnityEngine.Vector3(UnityEngine.Mathf.Sin(a) * .16f, 1.43f - front * .13f, UnityEngine.Mathf.Cos(a) * .15f + front * .035f);
                LP.Part("bead" + i, body, bead, mat, p, null, UnityEngine.Vector3.one * .028f);
            }
            LP.Part("beadMother", body, red, mat, new UnityEngine.Vector3(0, 1.25f, .2f), null, UnityEngine.Vector3.one * .04f);
        }
    }
}
