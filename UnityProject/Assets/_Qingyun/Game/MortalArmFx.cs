using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 凡人兵器用坏了的碎片(GameEvents.ArmBroken ← Core/Sim/Sim.MortalArms.cs 的 ArmBreak): 盾碎 = 十来片木板碎块带两块铁边飞散;
    /// 刀断 / 枪折 = 两三截断刃 / 断杆弹开; 弓断 = 两截弓臂。碎片抛起、带旋转落地, 在地上躺几秒后缩小消失。
    /// 对象池(小方块, 懒创建挂在 GameApp 下), 每帧无分配; 粒子与"盾碎 / 刀断"飘字由 Sim 另发(Burst / Text)。
    /// </summary>
    public class MortalArmFx : MonoBehaviour
    {
        static MortalArmFx _i;
        public static MortalArmFx Get()
        {
            if (_i != null) return _i;
            var g = new GameObject("QY_MortalArmFx");
            if (GameApp.I != null) g.transform.SetParent(GameApp.I.transform, false);
            _i = g.AddComponent<MortalArmFx>(); return _i;
        }

        const int PoolN = 64; const float Rest = 3.5f, Fade = .6f;
        struct Shard { public Transform T; public Vector3 V, W, Size; public float Age, Ground; public bool Live, Down; }
        readonly Shard[] _pool = new Shard[PoolN]; int _next;
        Material _wood, _iron, _steel, _haft;

        void EnsureMats()
        {
            if (_wood != null) return;
            _wood = Mats.Solid(new Color(.42f, .27f, .14f)); _iron = Mats.Solid(new Color(.3f, .3f, .32f), .5f); _steel = Mats.Solid(new Color(.78f, .8f, .84f), .7f); _haft = Mats.Solid(new Color(.33f, .22f, .12f));
        }

        Shard Make()
        {
            var g = Prim.Make(PrimitiveType.Cube, transform, _wood, Vector3.zero, Vector3.one * .1f, "armShard"); g.SetActive(false);
            return new Shard { T = g.transform };
        }

        void Spawn(Vector3 at, float ground, Vector3 size, Material m, Vector3 v)
        {
            int i = _next; _next = (_next + 1) % PoolN;
            var s = _pool[i]; if (s.T == null) s = Make();
            s.T.GetComponent<Renderer>().sharedMaterial = m;
            s.T.position = at; s.T.rotation = Random.rotation; s.T.localScale = size; s.Size = size;
            s.V = v; s.W = Random.insideUnitSphere * 540f; s.Age = 0; s.Ground = ground; s.Live = true; s.Down = false;
            s.T.gameObject.SetActive(true); _pool[i] = s;
        }

        /// <summary>at = 碎的位置(Sim 坐标, 持有者胸前); holder 用来取朝向(碎片往前上方崩开)与脚下的地面高度。</summary>
        public void Break(ArmKind kind, Vec3 at, Actor holder)
        {
            EnsureMats();
            var p = U.V(at); float ground = holder != null ? holder.Pos.Y : at.Y - 1.2f;
            var fwd = holder != null ? U.YawRot(holder.Yaw) * Vector3.forward : Vector3.forward;
            var side = Vector3.Cross(Vector3.up, fwd);
            switch (kind)
            {
                case ArmKind.Shield:
                    for (int k = 0; k < 10; k++)
                    {
                        var v = fwd * Random.Range(1.5f, 4.5f) + side * Random.Range(-3.5f, 3.5f) + Vector3.up * Random.Range(2f, 5f);
                        Spawn(p + Random.insideUnitSphere * .25f, ground, new Vector3(Random.Range(.12f, .26f), Random.Range(.1f, .22f), .035f), _wood, v);
                    }
                    for (int k = 0; k < 2; k++)      // 铁箍 / 包边
                        Spawn(p + Random.insideUnitSphere * .2f, ground, new Vector3(.32f, .03f, .02f), _iron, fwd * 2f + side * (k == 0 ? 2.5f : -2.5f) + Vector3.up * 3.5f);
                    break;
                case ArmKind.Bow:
                    for (int k = 0; k < 2; k++) Spawn(p + side * (k == 0 ? .2f : -.2f), ground, new Vector3(.025f, .55f, .025f), _haft, side * (k == 0 ? 1.8f : -1.8f) + Vector3.up * 2.5f);
                    break;
                case ArmKind.Spear: case ArmKind.Lance:
                    Spawn(p + fwd * .6f, ground, new Vector3(.04f, .04f, .9f), _haft, fwd * 2.5f + Vector3.up * 3f);
                    Spawn(p + fwd * 1.1f, ground, new Vector3(.05f, .015f, .28f), _steel, fwd * 3.5f + side * Random.Range(-1.5f, 1.5f) + Vector3.up * 4f);
                    break;
                default:      // 腰刀 / 短刀: 断成两三截
                    Spawn(p + fwd * .5f, ground, new Vector3(.045f, .012f, .4f), _steel, fwd * 2.5f + side * Random.Range(-1.5f, 1.5f) + Vector3.up * 4f);
                    Spawn(p + fwd * .3f, ground, new Vector3(.04f, .012f, .14f), _steel, fwd * 1.5f + side * Random.Range(-2f, 2f) + Vector3.up * 3f);
                    if (Random.value < .5f) Spawn(p + fwd * .4f, ground, new Vector3(.035f, .01f, .08f), _steel, side * Random.Range(-2.5f, 2.5f) + Vector3.up * 3.5f);
                    break;
            }
        }

        void Update()
        {
            float dt = Time.deltaTime;
            for (int i = 0; i < PoolN; i++)
            {
                var s = _pool[i]; if (!s.Live) continue;
                s.Age += dt;
                if (!s.Down)
                {
                    s.V.y -= 18f * dt; var q = s.T.position + s.V * dt;
                    float g = s.Ground + s.Size.y * .5f;
                    if (q.y <= g && s.V.y < 0) { q.y = s.Ground + s.Size.z * .5f; s.Down = true; s.V = Vector3.zero; s.Age = 0; s.T.rotation = Quaternion.Euler(90f, Random.Range(0f, 360f), 0); }      // 躺平在地上
                    else s.T.Rotate(s.W * dt, Space.World);
                    s.T.position = q;
                    if (s.Age > 4f) { s.Down = true; s.Age = 0; }      // 掉进坑里 / 落在高处: 别一直掉
                }
                else if (s.Age > Rest)
                {
                    float k = 1 - (s.Age - Rest) / Fade;
                    if (k <= 0) { s.Live = false; s.T.gameObject.SetActive(false); }
                    else s.T.localScale = s.Size * k;
                }
                _pool[i] = s;
            }
        }

        /// <summary>换关时收起所有碎片。</summary>
        public void Clear() { for (int i = 0; i < PoolN; i++) { var s = _pool[i]; if (s.T != null) s.T.gameObject.SetActive(false); s.Live = false; _pool[i] = s; } }
    }
}
