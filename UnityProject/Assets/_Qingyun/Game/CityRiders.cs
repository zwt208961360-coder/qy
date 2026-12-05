using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 邪道第五章「皇城」· 骑妖禽的凡人(只读 Sim.E5Riders, 玩法见 Core/Sim/Sim.Evil5.Riders.cs)。
    /// 妖禽 = 普通 Actor(blood_bird), 由 ActorView 的血羽妖禽低模照常画; 这里只画鸟背上的骑手(MortalCrowd 凡人精模, 不建 ActorView):
    /// 跨坐(骑兵骑姿, 随鸟起伏) / 俯冲前倾 / 放箭(弓手拉弓、撒放) / 投火罐(弓手挥臂) / 落鞍翻滚坠落 / 摔死倒地;
    /// 以及骑手射出的箭、火罐(带火的抛物线)、着火器械上的火光(火星与黑烟走 Core 的 Burst 粒子)。
    /// 骑手的模型、骑姿是借用凡人骑兵 / 弓手的, 骑在鸟上的比例与细节以后精修。
    /// </summary>
    public sealed class CityRiders : MonoBehaviour
    {
        static CityRiders _i;
        static Mesh _cube, _sphere;
        static Material _shaft, _clay, _fire, _fireCore;
        static System.Func<Actor, bool> _mine;
        readonly Dictionary<Actor, float> _deadAt = new Dictionary<Actor, float>();
        readonly List<MortalCrowd.Kit> _used = new List<MortalCrowd.Kit>();
        E5RiderState _for;
        static readonly Actor _probe = new Actor { Kind = E5R.RiderKind };
        /// <summary>骑手髋部在鸟原点之上的高度(血羽妖禽低模背脊约 2.15 米) / 骑兵精模鞍面高度(MortalCrowd 默认 1.42)。</summary>
        const float HipY = 2.12f, SaddleY = 1.42f, HipStand = .93f;

        /// <summary>GameApp.BeginEvil5Fight 调用: 挂上常驻组件, 并让 WorldView 不给骑手建 ActorView(在第一次 Sync 之前)。</summary>
        public static void Ensure(Transform parent)
        {
            if (_i == null) { var g = new GameObject("QY_CityRiders"); g.transform.SetParent(parent, false); _i = g.AddComponent<CityRiders>(); }
            InstallSkip();
        }

        /// <summary>WorldView.Skip 是单个委托, 别的关卡视图也会设: 包在已有的外面, 不覆盖; 已经能跳过骑手就不再包。</summary>
        static void InstallSkip()
        {
            if (!MortalCrowd.Supported) return;      // 精模不可用: 退回 ActorView 的人形
            var cur = WorldView.Skip; if (cur != null && cur(_probe)) return;
            _mine = a => a.Kind == E5R.RiderKind || (cur != null && cur(a)); WorldView.Skip = _mine;
        }

        static void Res()
        {
            if (_cube != null) return;
            var p = GameObject.CreatePrimitive(PrimitiveType.Cube); _cube = p.GetComponent<MeshFilter>().sharedMesh; Destroy(p);
            p = GameObject.CreatePrimitive(PrimitiveType.Sphere); _sphere = p.GetComponent<MeshFilter>().sharedMesh; Destroy(p);
            _shaft = Mats.Toon(new Color(.42f, .32f, .2f), .2f); _clay = Mats.Toon(new Color(.36f, .22f, .14f), .2f);
            _fire = Mats.Glow(new Color(1f, .45f, .12f, .85f), 3f); _fireCore = Mats.Glow(new Color(1f, .8f, .4f), 4f);
        }

        void Put(MortalCrowd.Kit k, Matrix4x4 m, MortalCrowd.C c, float u)
        {
            if (k == null || !k.Has(c)) return; if (k.Pending == 0) _used.Add(k); k.Add(m, c, u);
        }

        void LateUpdate()
        {
            var app = GameApp.I; if (app == null || app.Sim == null) return;
            var sim = app.Sim; var R = sim.E5Riders;
            if (!sim.Evil5On || R == null) return;
            if (R != _for) { _for = R; _deadAt.Clear(); _landAt.Clear(); }
            InstallSkip();
            Res();
            int layer = gameObject.layer; float now = sim.Time;
            bool crowd = MortalCrowd.Supported;
            var rk = crowd ? MortalCrowd.Get(MortalCrowd.Kind.Rider, false) : null;
            var ak = crowd ? MortalCrowd.Get(MortalCrowd.Kind.Archer, false) : null;
            foreach (var r in R.Riders) if (crowd && !r.Lead) Rider(r, rk, ak, now);      // 队正是修士, 由 ActorView 照常画(立在鸟背上)
            if (crowd) foreach (var k in _used) k.Flush(layer);
            _used.Clear();
            // —— 箭 ——
            foreach (var s in R.Arrows)
            {
                if (!s.On) continue; var v = U.V(s.Vel); if (v.sqrMagnitude < 1e-4f) continue;
                Graphics.DrawMesh(_cube, Matrix4x4.TRS(U.V(s.Pos), Quaternion.LookRotation(v), new Vector3(.035f, .035f, .95f)), _shaft, layer, null, 0, null, ShadowCastingMode.Off, false);
            }
            // —— 火罐: 陶罐 + 罐口的火 ——
            foreach (var p in R.Pots)
            {
                if (!p.On) continue; var pos = U.V(p.Pos); float f = 1f + .25f * Mathf.Sin(now * 37f + p.Age * 11f);
                Graphics.DrawMesh(_sphere, Matrix4x4.TRS(pos, Quaternion.Euler(p.Age * 400f, p.Age * 260f, 0), Vector3.one * .3f), _clay, layer, null, 0, null, ShadowCastingMode.Off, false);
                Graphics.DrawMesh(_sphere, Matrix4x4.TRS(pos + Vector3.up * .12f, Quaternion.identity, Vector3.one * .34f * f), _fire, layer, null, 0, null, ShadowCastingMode.Off, false);
                var back = -U.V(p.Vel).normalized; Graphics.DrawMesh(_sphere, Matrix4x4.TRS(pos + back * .45f, Quaternion.identity, Vector3.one * .22f * f), _fire, layer, null, 0, null, ShadowCastingMode.Off, false);
            }
            // —— 着火的器械: 跳动的火团(火星 / 黑烟由 Core 的 Burst 粒子出) ——
            foreach (var kv in R.Burn)
            {
                var m = kv.Key; if (!m.Alive) continue; var c = U.V(m.Muzzle); float k = Mathf.Clamp01(kv.Value / 4f);
                for (int i = 0; i < 4; i++)
                {
                    float ph = i * 1.7f, fl = .75f + .35f * Mathf.Sin(now * (9f + i * 2.3f) + ph);
                    var o = new Vector3(Mathf.Sin(ph * 2.1f) * .7f, .2f + i * .35f + .25f * Mathf.Sin(now * 5f + ph), Mathf.Cos(ph * 1.3f) * .6f);
                    Graphics.DrawMesh(_sphere, Matrix4x4.TRS(c + o, Quaternion.identity, new Vector3(.8f, 1.3f, .8f) * fl * (1.1f - i * .18f) * k), i == 0 ? _fireCore : _fire, layer, null, 0, null, ShadowCastingMode.Off, false);
                }
            }
        }

        void Rider(E5Rider r, MortalCrowd.Kit rk, MortalCrowd.Kit ak, float now)
        {
            var M = r.Man; var B = r.Bird; if (M.Gone) return;
            float ph = Mathf.Repeat(M.Id * .6180339f, 1f);
            if (r.ManState != 0 || M.Dead)
            {
                // 落鞍 / 被打死: 翻滚着往下掉, 着地后倒地
                float t0; if (!_deadAt.TryGetValue(M, out t0)) { t0 = now; _deadAt[M] = t0; }
                var pos = U.V(M.Pos); var rot = U.YawRot(M.Yaw);
                if (!M.Dead || !M.OnGround)
                {
                    float tt = now - t0;
                    rot *= Quaternion.Euler(tt * 260f, 0, tt * 140f);      // 翻滚
                    Put(ak, Matrix4x4.TRS(pos + Vector3.up * .9f, rot, Vector3.one) * Matrix4x4.Translate(new Vector3(0, -.9f, 0)), MortalCrowd.C.Dead, .15f);
                    return;
                }
                float lt; if (!_landAt.TryGetValue(M, out lt)) { lt = now; _landAt[M] = lt; }      // 着地时刻: 第一次看到着地
                Put(ak, Matrix4x4.TRS(pos, rot, Vector3.one), MortalCrowd.C.Dead, Mathf.Clamp01((now - lt) / .9f) * .85f + .15f);
                return;
            }
            if (B.Dead || B.Gone) return;
            // 鞍上: 跟着鸟的朝向; 俯冲时整个人随鸟头前压
            var bp = U.V(B.Pos); var yr = U.YawRot(B.Yaw);
            float hs = Mathf.Sqrt(r.Vel.X * r.Vel.X + r.Vel.Z * r.Vel.Z), pitch = Mathf.Atan2(-r.Vel.Y, Mathf.Max(.5f, hs)) * Mathf.Rad2Deg;
            pitch = Mathf.Clamp(pitch, -25f, 40f) * (r.Diving ? .8f : .35f);
            var rot2 = yr * Quaternion.Euler(pitch, 0, 0);
            var hip = bp + Vector3.up * HipY + yr * new Vector3(0, 0, -.12f);
            float sinceShot = now - r.ShotT, sinceThrow = now - r.ThrowT;
            if (sinceThrow >= 0 && sinceThrow < .55f) { Put(ak, Matrix4x4.TRS(hip, rot2, Vector3.one) * Matrix4x4.Translate(new Vector3(0, -HipStand, 0)), MortalCrowd.C.Swing, sinceThrow / .55f); return; }      // 投罐: 挥臂
            if (sinceShot >= 0 && sinceShot < .4f) { Put(ak, Matrix4x4.TRS(hip, rot2, Vector3.one) * Matrix4x4.Translate(new Vector3(0, -HipStand, 0)), MortalCrowd.C.Release, sinceShot / .4f); return; }      // 撒放
            if (r.Mode != 7 && r.ShootCd < .6f && r.ShootCd > 0 && (r.Tgt != null || r.Mode == 3 || r.Mode == 4))
            { Put(ak, Matrix4x4.TRS(hip, rot2, Vector3.one) * Matrix4x4.Translate(new Vector3(0, -HipStand, 0)), MortalCrowd.C.Draw, 1f - r.ShootCd / .6f); return; }      // 拉弓
            var c = r.Diving ? MortalCrowd.C.Charge : MortalCrowd.C.Gallop;
            float u = now * (r.Diving ? 2.4f : 1.1f) + ph;
            Put(rk, Matrix4x4.TRS(hip, rot2, Vector3.one) * Matrix4x4.Translate(new Vector3(0, -SaddleY, 0)), c, u);
        }
        readonly Dictionary<Actor, float> _landAt = new Dictionary<Actor, float>();
    }
}
