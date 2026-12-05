using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 第五章飞舟「青鸾号」的动态外观(RescueView 建、每帧驱动; 只读 Sim, 不改模拟):
    /// 船身(RescueShipModel 合并好的网格)摆到过涧 / 被拽落 / 迫降的姿态; 部件打坏 → 改「已毁部件表」露出残骸(同观星楼 GuanxingParts);
    /// 四座床弩的弩头跟着操弩手的朝向转(射界内), 开火时往后一坐, 床弩打坏就没了; 灵核(舱底的青光球 + 两道转环)随气血变暗, 碎了就灭;
    /// 护舟十人队(Ship.Army 的凡人兵)交给 GuanxingCrowd 按兵种 × 动作帧画(操弩手摇绞盘、弓手拉弓、刀盾挥砍), 箭和弩矢另画。
    /// 灵核与凡人兵都不建 ActorView(WorldView.Skip)。QYSurf 的花纹按世界坐标取, 过场里船在动时木纹会"游走"(迫降后不动, 暂接受)。
    /// </summary>
    public sealed class RescueShipView
    {
        public Transform Root;
        Transform _model; Transform[] _heads; float[] _aim;
        BuildKit.PartTable _table; WorldEnv _bound; readonly List<(Structure S, int Ix)> _live = new List<(Structure, int)>();
        Transform _orb, _ringA, _ringB; Material _orbMat;
        GuanxingCrowd _crowd; WorldEnv _crowdEnv;
        static Mesh _cube; Material _shotMat; readonly List<Matrix4x4> _arrows = new List<Matrix4x4>(); readonly Matrix4x4[] _buf = new Matrix4x4[1023];
        static System.Func<Actor, bool> _skip; static readonly Actor _probe = new Actor { Kind = Sim.ShipCoreKind };
        /// <summary>上一帧: 已毁部件数 / 画了几个船员 / 几支箭矢(AutoShot rsship 用)。</summary>
        public int DeadParts, CrewDrawn, ShotsDrawn;

        public static RescueShipView Build(Transform parent)
        {
            var v = new RescueShipView();
            v.Root = Prim.Empty("QingluanShip", parent).transform;
            var flip = new GameObject("flip").transform; flip.SetParent(v.Root, false); flip.localRotation = Quaternion.Euler(0, 180, 0);      // 模型的船首朝 Unity -z(web 空间 +z 取反), 转 180° 后与 U.YawRot 的 +z 朝前一致
            v._model = RescueShipModel.Build(flip, out v._heads);
            v._aim = new float[RescueShipPlan.Mounts.Length];
            v._table = new BuildKit.PartTable(); v._table.Apply();
            // 灵核: 莲台在合并网格里, 光球 + 两道转环在这里(要随气血明暗、碎了熄灭)
            var c = RescueShipPlan.CorePos; var at = new Vector3(c.X, c.Y + 2.05f, -c.Z);
            v._orbMat = Mats.Glow(new Color(.55f, 1.5f, 1.9f), 2.2f, false);
            v._orb = Prim.Make(PrimitiveType.Sphere, flip, v._orbMat, at, Vector3.one * 1.24f, "coreOrb").transform;
            var ringMat = Mats.Toon(new Color(.78f, .6f, .23f), 0f, new Color(.4f, .3f, .1f));
            v._ringA = Ring(flip, ringMat, at, .95f); v._ringB = Ring(flip, ringMat, at, 1.05f);
            InstallSkip();
            return v;
        }
        static Transform Ring(Transform parent, Material m, Vector3 at, float r)
        {
            var g = new GameObject("coreRing"); g.transform.SetParent(parent, false); g.transform.localPosition = at;
            var t = BuildKit.Torus(r, .05f, 6, 40); var mesh = BuildKit.ToMesh("coreRing", t.V, t.N, t.UV, t.T);
            g.AddComponent<MeshFilter>().sharedMesh = mesh; var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = m; mr.shadowCastingMode = ShadowCastingMode.Off;
            return g.transform;
        }

        /// <summary>WorldView.Skip 是单个委托(观星楼、皇城、骑手也会设): 包在已有的外面 —— 灵核不画人形; 精模可用时凡人兵也不建 ActorView。</summary>
        static void InstallSkip()
        {
            var cur = WorldView.Skip; if (cur != null && cur(_probe)) return;
            bool crowd = GuanxingCrowd.Ok;
            _skip = a => a.Kind == Sim.ShipCoreKind || (crowd && a.Kind == Sim.GxSoldierKind) || (cur != null && cur(a)); WorldView.Skip = _skip;
        }

        public void Dispose() { if (_table != null) _table.Dispose(); _table = null; }

        /// <summary>每帧(RescueView.LateUpdate): 姿态 + 部件 + 弩头 + 灵核 + 船员。</summary>
        public void Tick(Sim sim, float u, float t, int layer)
        {
            if (Root == null) return;
            SuolongGorge.BoatPose(u, out var p, out float yaw, out float pitch, out float roll);
            bool flying = u < 1.98f; float bob = flying ? Mathf.Sin(t * .9f) * .25f : 0;
            Root.position = U.V(p) + Vector3.up * bob;
            Root.rotation = U.YawRot(yaw) * Quaternion.Euler(-pitch * Mathf.Rad2Deg + (flying ? Mathf.Sin(t * .6f) * .8f : 0), 0, -roll * Mathf.Rad2Deg + (flying ? Mathf.Sin(t * .45f) * 1.2f : 0));
            if (_model == null) return;
            InstallSkip();
            var S = sim.Ship;
            Parts(sim);
            Heads(sim, S, t);
            Core(S, t);
            Crew(sim, S, layer);
        }

        void Parts(Sim sim)
        {
            if (sim.Env is GorgeEnv && sim.Env != _bound)
            {
                _bound = sim.Env; _live.Clear();
                foreach (var s in sim.Env.Structures) if (RescueShipModel.PartIx.TryGetValue(s.Id, out int ix)) _live.Add((s, ix));
            }
            int dead = 0;
            foreach (var (s, ix) in _live) { bool gone = s.State == StructState.Destroyed; if (gone) dead++; _table.Set(ix, gone); }
            DeadParts = dead; _table.Apply();
        }

        void Heads(Sim sim, RescueShipState S, float t)
        {
            for (int i = 0; i < _heads.Length; i++)
            {
                var h = _heads[i]; if (h == null) continue; var d = RescueShipPlan.Mounts[i];
                ShipMount m = S != null && i < S.Mounts.Count ? S.Mounts[i] : null;
                bool alive = m == null || m.Alive; if (h.gameObject.activeSelf != alive) h.gameObject.SetActive(alive);
                if (!alive) continue;
                if (m != null && m.Op != null && !m.Op.A.Dead && !m.Op.A.Gone && m.Op.A.Pos.DistanceTo(m.Seat) < 1.2f)
                {   // 操弩手在座: 弩头跟着他的朝向(射界内)
                    float rel = Mathf.DeltaAngle(0, (m.Op.A.Yaw - S.Yaw - d.Face) * Mathf.Rad2Deg) * Mathf.Deg2Rad;
                    rel = Mathf.Clamp(rel, -d.Arc, d.Arc); _aim[i] = Mathf.Lerp(_aim[i], rel, .2f);
                }
                float r = d.Face + _aim[i], since = m != null ? sim.Time - m.LastShotT : 99, kick = since >= 0 && since < .35f ? (1 - since / .35f) * .3f : 0;
                var c = RescueShipPlan.Seat(d); float cs = Mathf.Cos(r), sn = Mathf.Sin(r);
                float lx = d.X + 1.25f * sn - kick * sn, lz = d.Z + 1.25f * cs - kick * cs;      // 弩架中心在座位前 1.25 米(随朝向转), 开火往后一坐
                h.localPosition = new Vector3(lx, c.Y + .55f, -lz); h.localRotation = Quaternion.Euler(0, -r * Mathf.Rad2Deg, 0);
            }
        }

        void Core(RescueShipState S, float t)
        {
            bool alive = S == null || (S.Core != null && !S.Core.Dead);
            if (_orb.gameObject.activeSelf != alive) { _orb.gameObject.SetActive(alive); _ringA.gameObject.SetActive(alive); _ringB.gameObject.SetActive(alive); }
            if (!alive) return;
            float k = S != null && S.Core != null ? Mathf.Clamp01(S.Core.Hp / Mathf.Max(1, S.Core.MaxHp)) : 1;
            float g = (.6f + 1.6f * k) * (.9f + .1f * Mathf.Sin(t * 3.1f)), sc = 1.24f * (.75f + .25f * k);
            var col = new Color(.55f * g, 1.5f * g, 1.9f * g); if (_orbMat.HasProperty("_Color")) _orbMat.SetColor("_Color", col); if (_orbMat.HasProperty("_BaseColor")) _orbMat.SetColor("_BaseColor", col);
            _orb.localScale = Vector3.one * sc;
            _ringA.localRotation = Quaternion.Euler(t * 40f, 20, 90); _ringB.localRotation = Quaternion.Euler(-t * 28f, 80, 60);
        }

        void Crew(Sim sim, RescueShipState S, int layer)
        {
            CrewDrawn = 0; ShotsDrawn = 0; if (S == null || S.Army == null) return;
            if (_crowd == null && GuanxingCrowd.Ok) _crowd = new GuanxingCrowd();
            if (sim.Env != _crowdEnv) { _crowdEnv = sim.Env; if (_crowd != null) _crowd.Clear(); }
            float now = sim.Time;
            if (_crowd != null) { foreach (var u in S.Army.Units) { if (u.A.Gone && !u.A.Dead) continue; _crowd.Add(u.S, now); CrewDrawn++; } _crowd.Flush(layer); }
            // 箭(kind 0, 受重力) / 弩矢(kind 1, 平直; 粗长)
            _arrows.Clear();
            foreach (var sh in S.Army.Shots)
            {
                var v = new Vector3(sh.Vel.X, sh.Vel.Y, -sh.Vel.Z); if (v.sqrMagnitude < 1e-4f) continue;
                var sc = sh.Kind == 0 ? new Vector3(.04f, .04f, .85f) : new Vector3(.12f, .12f, 2.2f);
                _arrows.Add(Matrix4x4.TRS(new Vector3(sh.Pos.X, sh.Pos.Y, -sh.Pos.Z), Quaternion.LookRotation(v), sc));
            }
            ShotsDrawn = _arrows.Count; if (_arrows.Count == 0) return;
            if (_cube == null) { var g = GameObject.CreatePrimitive(PrimitiveType.Cube); _cube = g.GetComponent<MeshFilter>().sharedMesh; Object.Destroy(g); }
            if (_shotMat == null) { _shotMat = Mats.Toon(new Color(.32f, .22f, .13f)); _shotMat.enableInstancing = true; }
            for (int i = 0; i < _arrows.Count; i += _buf.Length)
            {
                int n = Mathf.Min(_buf.Length, _arrows.Count - i); _arrows.CopyTo(i, _buf, 0, n);
                Graphics.DrawMeshInstanced(_cube, 0, _shotMat, _buf, n, null, ShadowCastingMode.Off, false, layer);
            }
        }
    }
}
