using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 正道第四章 撼山兕的外观(挂在断云谷场景根上): 程序生成的巨兽(放样曲面, 平滑法线 + 顶点色) + 关节动画,
    /// 地面预警(踏地圈 / 吐息锥 / 甩尾扇 / 落石圈)、困兽旗与阵壁、掷出的巨石、碎甲落石。
    /// 只读 Sim.Hunt, 不改模拟; 兽身与玄甲在 Sim 里是 Actor, 这里把它们的默认人形外观藏掉。
    /// 坐标: 兽身局部用 Unity 约定(x 右, y 上, z 前); Core 的兽身局部 x 与此相反(见 L())。
    /// </summary>
    public class HuntView : MonoBehaviour
    {
        // ------------------------------------------------------------ 构件
        Transform _beast, _body, _head, _jaw, _tail0, _tail1, _tail2; readonly Transform[] _legs = new Transform[4];
        readonly GameObject[] _plates = new GameObject[4], _wounds = new GameObject[4]; readonly Material[] _plateMats = new Material[4]; readonly float[] _plateEm = { -1, -1, -1, -1 };
        Material _eyeMat, _mouthMat; GameObject _mouthGlow, _heldRock;
        Transform _stompFill, _stompEdge, _breathFill, _breathEdge, _tailFill, _tailEdge, _fire; Material _mStomp, _mBreath, _mTail, _mFire, _mRockMark;
        readonly List<Transform> _rockViews = new List<Transform>(), _rockMarks = new List<Transform>();
        // 冲撞长条 / 跃扑落点圈与光柱 / 落地冲击环
        Transform _laneFill, _laneEdge, _leapFill, _leapEdge, _leapPillar, _shock; Material _mLane, _mLeap, _mLeapPillar, _mShock;
        float _bk;      // 后腿收起(跃扑腾空)
        readonly Transform[] _flagPole = new Transform[4], _flagBanner = new Transform[4], _flagGlow = new Transform[4], _flagPillar = new Transform[4]; readonly Material[] _flagGlowMat = new Material[4];
        Transform _ring; Material _ringMat;
        struct Debris { public Transform T; public Vector3 V, W; public float Age; }
        readonly List<Debris> _debris = new List<Debris>();
        readonly bool[] _plateSeen = new bool[4];
        int _lastSeq = -1; float _deadAt = -1; HuntState _lastHunt;
        // 平滑后的姿态
        float _bp, _br, _bd, _hp, _hy, _jw, _tw, _fl;

        static Vector3 L(float x, float y, float z) => new Vector3(-x, y, z);      // Core 兽身局部 → Unity 兽身局部
        const float PivotY = 8.6f;

        void Start()
        {
            BuildBeast();
            BuildDecals();
            BuildFlags();
        }

        // ============================================================ 每帧
        void LateUpdate()
        {
            var app = GameApp.I; if (app == null || app.Sim == null) return;
            var sim = app.Sim; var H = sim.Hunt; bool on = H != null && sim.Env is ValleyEnv;
            if (H != _lastHunt) { ResetFor(H); _lastHunt = H; }
            // 兽身 / 玄甲在 Sim 里是 Actor: 藏掉默认人形外观
            if (on && app.World != null) foreach (var kv in app.World.Actors) if (sim.IsBeastPart(kv.Key) && kv.Value.Root != null && kv.Value.Root.activeSelf) kv.Value.Root.SetActive(false);
            float dt = Mathf.Min(Time.deltaTime, .1f);
            if (!on)
            {
                // 开场对白: 兽刚出兽穴, 在谷北峡口
                var ip = BeastValley.Lair + new Vec3(0, 0, 34); ip.Y = BeastValley.Height(ip.X, ip.Z);
                _beast.position = U.V(ip); _beast.rotation = U.YawRot(.25f);
                Pose(null, dt); HideDecals(); for (int i = 0; i < 4; i++) SetFlag(i, 0, false, false); _ring.gameObject.SetActive(false); HideRocks(0);
                return;
            }
            _beast.position = U.V(H.Pos); _beast.rotation = U.YawRot(H.Yaw);
            Pose(H, dt);
            Plates(H);
            Decals(sim, H);
            Rocks(sim, H);
            Flags(sim, H);
            DebrisTick(sim, dt);
        }

        void ResetFor(HuntState H)
        {
            _deadAt = -1; _lastSeq = -1;
            for (int i = 0; i < 4; i++) { _plateSeen[i] = false; _plates[i].SetActive(true); _wounds[i].SetActive(false); }
            foreach (var d in _debris) if (d.T != null) Destroy(d.T.gameObject); _debris.Clear();
        }

        // ------------------------------------------------------------ 姿态
        void Pose(HuntState H, float dt)
        {
            float t = Time.time;
            float bp = 0, br = 0, bd = Mathf.Sin(t * 1.1f) * .12f, hp = Mathf.Sin(t * .7f) * 3f, hy = Mathf.Sin(t * .37f) * 6f, jw = 2, tw = 0, fl = 0;
            float legAmp = 0, phase = 0, mouth = 0, bk = 0; bool fire = false, held = false, enr = false, dead = false;
            if (H != null)
            {
                enr = H.Enraged; phase = H.Gait * Mathf.PI * 2 / 10f;
                legAmp = Mathf.Clamp01(H.Speed / 4f) * (H.Act == BeastAct.Run ? 30f : 20f);
                float w = H.Wind > 0 ? Ease(Mathf.Clamp01(H.ActT / H.Wind)) : 1, r = H.ActT - H.Wind; int side = (H.ActSeq & 1) == 0 ? 1 : -1;
                switch (H.Act)
                {
                    case BeastAct.Stomp:
                        if (!H.Released) { bp = -15 * w; fl = 34 * w; hp = -8 * w; }
                        else { float k = Mathf.Clamp01(r / .12f); bp = r < .12f ? Mathf.Lerp(-15, 5, k) : 5 * (1 - Mathf.Clamp01((r - .12f) / .6f)); fl = r < .12f ? 34 * (1 - k) : 0; hp = 10 * (1 - Mathf.Clamp01(r / .8f)); }
                        break;
                    case BeastAct.Breath:
                        if (!H.Released) { hp = 9 * w; jw = 20 * w; mouth = w; }
                        else { jw = 34 + Mathf.Sin(t * 30) * 3; hp = 6; mouth = 1.3f; fire = true; hy = -Mathf.Clamp(Mathf.DeltaAngle(0, (H.AimYaw - H.Yaw) * Mathf.Rad2Deg), -40, 40); }
                        break;
                    case BeastAct.Tail:
                        if (!H.Released) { tw = -side * 48 * w; br = side * 3 * w; hy = side * 14 * w; }
                        else { float k = Mathf.Clamp01(r / .28f); tw = Mathf.Lerp(-side * 48, side * 70, k) * (1 - Mathf.Clamp01((r - .28f) / .8f)); hy = side * 14 * (1 - k); }
                        break;
                    case BeastAct.Throw:
                        if (!H.Released) { hp = 30 * w; held = w > .35f; }
                        else hp = r < .15f ? Mathf.Lerp(30, -24, r / .15f) : -24 * (1 - Mathf.Clamp01((r - .15f) / .5f));
                        break;
                    case BeastAct.Roar:
                        if (!H.Released) { hp = -10 * w; jw = 15 * w; mouth = .3f * w; }
                        else { hp = -32; jw = 44; bp = -6; hy = Mathf.Sin(t * 18) * 4; mouth = .6f; }
                        break;
                    case BeastAct.Ram:
                        if (!H.Released) { hp = 24 * w; bp = 4 * w; bd -= .7f * w; }
                        else { hp = 24 * (1 - Mathf.Clamp01(r / .6f)); bp = -3 * (1 - Mathf.Clamp01(r / .6f)); }
                        break;
                    case BeastAct.Charge:
                        if (!H.Released) { hp = 26 * w; bd -= .9f * w; bp = 3 * w; fl = Mathf.Sin(t * 13f) * 12f * w; jw = 6; }      // 低头、刨地
                        else if (H.ChargeLeft > 0) { hp = 20; bp = 4 + Mathf.Sin(phase * 2) * 2; legAmp = 36; bd += Mathf.Abs(Mathf.Sin(phase)) * .5f; jw = 10; }      // 狂奔
                        else { hp = 8; bp = -4; legAmp = Mathf.Clamp01(H.Speed / 6f) * 20; jw = 14; }      // 收势喘息
                        break;
                    case BeastAct.Leap:
                    {
                        if (!H.Released) { bd -= 1.8f * w; hp = -16 * w; bp = -3 * w; fl = -10 * w; bk = 14 * w; }      // 伏身蓄力, 抬头盯住目标
                        else if (!H.Landed)
                        {
                            float k = Mathf.Clamp01(r / HB.LEAP_AIR);
                            bp = Mathf.Lerp(-14, 12, k); fl = 42 * Mathf.Sin(k * Mathf.PI); bk = -38 * Mathf.Sin(k * Mathf.PI); hp = Mathf.Lerp(-18, 16, k); jw = 30; mouth = .3f; legAmp = 0;
                        }
                        else { float k = Mathf.Clamp01((r - HB.LEAP_AIR) / .5f); bd = -1.4f * (1 - k); hp = 14 * (1 - k); bp = 4 * (1 - k); }      // 落地顿挫
                        break;
                    }
                    case BeastAct.Stagger:
                        bd = -1.6f; br = Mathf.Sin(t * 2.6f) * 7; hp = 24 + Mathf.Sin(t * 3) * 5; jw = 12; legAmp = 0; hy = Mathf.Sin(t * 1.7f) * 10;
                        break;
                    case BeastAct.Dead:
                        dead = true; if (_deadAt < 0) _deadAt = Time.time;
                        float d = Ease(Mathf.Clamp01((Time.time - _deadAt) / 2.2f));
                        br = 82 * d; bd = -3.4f * d; hp = 22 * d; jw = 22; legAmp = 0; hy = 0; tw = 10 * d;
                        break;
                }
            }
            float a = 1 - Mathf.Exp(-dt * 14f);
            _bp = Mathf.Lerp(_bp, bp, a); _br = Mathf.Lerp(_br, br, a); _bd = Mathf.Lerp(_bd, bd, a); _hp = Mathf.Lerp(_hp, hp, a); _hy = Mathf.Lerp(_hy, hy, a); _jw = Mathf.Lerp(_jw, jw, a); _tw = Mathf.Lerp(_tw, tw, a); _fl = Mathf.Lerp(_fl, fl, a); _bk = Mathf.Lerp(_bk, bk, a);
            _body.localPosition = new Vector3(0, PivotY + _bd, 0); _body.localRotation = Quaternion.Euler(_bp, 0, _br);
            _head.localRotation = Quaternion.Euler(_hp, _hy, 0); _jaw.localRotation = Quaternion.Euler(_jw, 0, 0);
            for (int i = 0; i < 4; i++)
            {
                bool front = i < 2; float off = (i == 0 || i == 3) ? 0 : Mathf.PI;
                float ang = Mathf.Sin(phase + off) * legAmp + (front ? -_fl : -_bp + _bk);
                _legs[i].localRotation = Quaternion.Euler(ang, 0, dead ? (i % 2 == 0 ? -12 : 12) * Mathf.Clamp01(_br / 80f) : 0);
            }
            float sway = Mathf.Sin(t * .9f) * 6 + Mathf.Sin(phase) * 5 * Mathf.Clamp01(legAmp / 20f);
            _tail0.localRotation = Quaternion.Euler(6, _tw * .45f + sway, 0); _tail1.localRotation = Quaternion.Euler(-4, _tw * .35f + sway * .6f, 0); _tail2.localRotation = Quaternion.Euler(-6, _tw * .3f + sway * .5f, 0);
            // 眼 / 口
            var eye = dead ? new Color(.05f, .02f, .01f) : enr ? new Color(1f, .12f, .05f) * 3.2f : new Color(1f, .62f, .18f) * 2.2f;
            _eyeMat.SetColor("_Color", eye);
            bool mg = mouth > .02f; if (_mouthGlow.activeSelf != mg) _mouthGlow.SetActive(mg);
            if (mg) { _mouthGlow.transform.localScale = Vector3.one * (1.4f + mouth * 2.2f + Mathf.Sin(t * 25) * .2f); _mouthMat.SetColor("_Color", new Color(1f, .5f, .12f, .6f) * (1.2f + mouth * 1.6f)); }
            if (_heldRock.activeSelf != held) _heldRock.SetActive(held);
            if (_fire.gameObject.activeSelf != fire) _fire.gameObject.SetActive(fire);
            if (fire && H != null)
            {
                var sim = GameApp.I.Sim; _fire.position = U.V(sim.BeastMouth); _fire.rotation = U.YawRot(H.AimYaw) * Quaternion.Euler(7, 0, 0);
                float len = HB.BREATH_LEN, R = Mathf.Tan(HB.BREATH_HALF) * len; float fl2 = 1 + Mathf.Sin(t * 37) * .06f;
                _fire.localScale = new Vector3(R * fl2, R * .45f, len * (1 + Mathf.Sin(t * 23) * .04f));
                _mFire.SetColor("_Color", new Color(1f, .38f, .08f, .22f) * (1.1f + Mathf.Sin(t * 41) * .2f));
            }
        }
        static float Ease(float x) => x * x * (3 - 2 * x);

        void Plates(HuntState H)
        {
            for (int i = 0; i < H.Plates.Count && i < 4; i++)
            {
                var p = H.Plates[i];
                if (p.Broken && !_plateSeen[i])
                {
                    _plateSeen[i] = true; _plates[i].SetActive(false); _wounds[i].SetActive(true);
                    var sim = GameApp.I.Sim;
                    for (int k = 0; k < 5; k++)
                    {
                        var g = Art.MeshObj("plate shard", transform, _shardMesh, _plateMats[i], U.V(p.World) + UnityEngine.Random.insideUnitSphere * 2f, Vector3.one * UnityEngine.Random.Range(.9f, 1.6f), UnityEngine.Random.rotation);
                        var n = U.V(p.WorldN); _debris.Add(new Debris { T = g.transform, V = n * UnityEngine.Random.Range(5f, 9f) + UnityEngine.Random.insideUnitSphere * 4f + Vector3.up * 4f, W = UnityEngine.Random.insideUnitSphere * 200f });
                    }
                }
                if (!p.Broken && p.A != null)
                {
                    float k = 1 - Mathf.Clamp01(p.A.Hp / Mathf.Max(1, p.A.MaxHp)); k = Mathf.Round(k * 20) / 20f;
                    if (k != _plateEm[i]) { _plateEm[i] = k; _plateMats[i].SetColor("_Emission", new Color(1f, .42f, .1f) * (k * k * 1.6f)); }
                }
            }
        }

        void DebrisTick(Sim sim, float dt)
        {
            for (int i = 0; i < _debris.Count; i++)
            {
                var d = _debris[i]; if (d.T == null) continue; d.Age += dt;
                var p = d.T.position; float g = sim.Env.TerrainH(p.x, -p.z) + .6f;
                if (p.y > g || d.V.y > 0) { d.V.y -= 22f * dt; p += d.V * dt; d.T.Rotate(d.W * dt, Space.World); if (p.y < g) { p.y = g; d.V = Vector3.zero; d.W = Vector3.zero; } d.T.position = p; }
                _debris[i] = d;
            }
        }

        // ------------------------------------------------------------ 地面预警
        void HideDecals()
        {
            Act(_stompFill, false); Act(_stompEdge, false); Act(_breathFill, false); Act(_breathEdge, false); Act(_tailFill, false); Act(_tailEdge, false);
            Act(_laneFill, false); Act(_laneEdge, false); Act(_leapFill, false); Act(_leapEdge, false); Act(_leapPillar, false); Act(_shock, false);
        }
        static void Act(Transform t, bool on) { if (t.gameObject.activeSelf != on) t.gameObject.SetActive(on); }
        static void Act(GameObject g, bool on) { if (g.activeSelf != on) g.SetActive(on); }

        void Decals(Sim sim, HuntState H)
        {
            HideDecals();
            // 落地 / 踏地 / 撞壁的冲击环: 0.6 秒内由小扩到 1.25 倍半径, 渐隐
            float st = sim.Time - H.ShockT;
            if (st >= 0 && st < .6f && H.ShockR > 0)
            {
                float k = st / .6f, R = Mathf.Lerp(.25f, 1.25f, 1 - (1 - k) * (1 - k)) * H.ShockR;
                Place(_shock, sim, H.ShockPos, 0, R, R); _mShock.SetColor("_Color", new Color(1f, .86f, .6f, .9f) * (2.2f * (1 - k)));
            }
            if (H.Dead) return;
            float w = H.Wind > 0 ? Mathf.Clamp01(H.ActT / H.Wind) : 1, pulse = .75f + .25f * Mathf.Sin(Time.time * 18f);
            switch (H.Act)
            {
                case BeastAct.Charge:
                {   // 冲撞长条: 前摇时由兽首向前铺开; 冲出后只剩前方的余程
                    if (H.Released && H.ChargeLeft <= 0) break;
                    var o = sim.BeastLocal(0, 0, 4f); float len = HB.CHARGE_LEN + 14f;
                    if (H.Released) len = H.ChargeLeft + 14f;
                    Place(_laneEdge, sim, o, H.Yaw, HB.CHARGE_HW, len); Place(_laneFill, sim, o, H.Yaw, HB.CHARGE_HW, H.Released ? len : len * w);
                    _mLane.SetColor("_Color", (H.Released ? new Color(1f, .2f, .08f, .5f) : new Color(1f, .3f, .1f, .42f)) * (.9f + w * pulse * .7f));
                    break;
                }
                case BeastAct.Leap:
                {   // 跃扑落点: 红圈内圈随蓄力填满; 盯的是半空的人时, 落点上竖一道光柱提示"往上躲不掉"
                    if (H.Landed) break;
                    float k = H.Released ? 1 : w;
                    Place(_leapEdge, sim, H.AimPos, 0, HB.LEAP_R, HB.LEAP_R); Place(_leapFill, sim, H.AimPos, 0, HB.LEAP_R * k, HB.LEAP_R * k);
                    _mLeap.SetColor("_Color", new Color(1f, .25f, .1f, .45f) * (.9f + k * pulse * .7f));
                    var lt = H.LeapTgt; float th = lt != null ? lt.Pos.Y - sim.Env.TerrainH(lt.Pos.X, lt.Pos.Z) : 0;
                    if (th > HB.LEAP_FLY_H)
                    {
                        Act(_leapPillar, true); float g = sim.Env.TerrainH(H.AimPos.X, H.AimPos.Z), ph = H.LeapApex + 16f;
                        _leapPillar.position = new Vector3(H.AimPos.X, g + ph * .5f, -H.AimPos.Z); _leapPillar.localScale = new Vector3(HB.LEAP_R * .5f, ph * .5f, HB.LEAP_R * .5f);
                        _mLeapPillar.SetColor("_Color", new Color(1f, .3f, .12f, .16f) * (1f + k * pulse));
                    }
                    break;
                }
                case BeastAct.Stomp:
                    if (H.Released) break;
                    Place(_stompEdge, sim, H.AimPos, H.Yaw, HB.STOMP_R, HB.STOMP_R); Place(_stompFill, sim, H.AimPos, H.Yaw, HB.STOMP_R * w, HB.STOMP_R * w);
                    _mStomp.SetColor("_Color", new Color(1f, .3f, .1f, .4f) * (.85f + w * pulse * .6f));
                    break;
                case BeastAct.Breath:
                {
                    var m = sim.BeastMouth; float len = HB.BREATH_LEN, s = H.Released ? len : len * w;
                    Place(_breathEdge, sim, m, H.AimYaw, len, len); Place(_breathFill, sim, m, H.AimYaw, s, s);
                    _mBreath.SetColor("_Color", (H.Released ? new Color(1f, .4f, .08f, .5f) : new Color(1f, .45f, .12f, .32f)) * (.8f + w * pulse * .6f));
                    break;
                }
                case BeastAct.Tail:
                    if (H.Released && H.ActT - H.Wind > .3f) break;
                    Place(_tailEdge, sim, sim.TailCenter, H.Yaw + Mathf.PI, HB.TAIL_R, HB.TAIL_R); Place(_tailFill, sim, sim.TailCenter, H.Yaw + Mathf.PI, HB.TAIL_R * w, HB.TAIL_R * w);
                    _mTail.SetColor("_Color", new Color(1f, .28f, .12f, .4f) * (.85f + w * pulse * .6f));
                    break;
            }
        }

        void Place(Transform t, Sim sim, Vec3 c, float yaw, float sx, float sz)
        {
            Act(t, true); float g = sim.Env.TerrainH(c.X, c.Z);
            t.position = new Vector3(c.X, g + .3f, -c.Z); t.rotation = U.YawRot(yaw); t.localScale = new Vector3(Mathf.Max(.01f, sx), 1, Mathf.Max(.01f, sz));
        }

        // ------------------------------------------------------------ 掷石
        void HideRocks(int from) { for (int i = from; i < _rockViews.Count; i++) { Act(_rockViews[i], false); Act(_rockMarks[i], false); } }
        void Rocks(Sim sim, HuntState H)
        {
            int n = 0;
            foreach (var r in H.Rocks)
            {
                if (!r.Live) continue;
                if (n >= _rockViews.Count)
                {
                    _rockViews.Add(Art.MeshObj("thrown rock", transform, HuntScene.Boulder(n), HuntScene.RockMat, Vector3.zero, Vector3.one * HB.ROCK_R * 1.1f).transform);
                    var mk = new GameObject("rock mark"); mk.transform.SetParent(transform, false); mk.AddComponent<MeshFilter>().sharedMesh = _annulus; mk.AddComponent<MeshRenderer>().sharedMaterial = _mRockMark; _rockMarks.Add(mk.transform);
                }
                var v = _rockViews[n]; Act(v, true); v.position = U.V(r.Pos); v.rotation = Quaternion.Euler(r.Age * 220, r.Age * 140, 0);
                var mkT = _rockMarks[n]; var tg = r.Tgt != null && !r.Tgt.Dead ? r.Tgt.Pos : r.Pos;
                Place(mkT, sim, tg, 0, HB.ROCK_SPLASH, HB.ROCK_SPLASH); _mRockMark.SetColor("_Color", new Color(1f, .5f, .2f, .6f) * (1.4f + .4f * Mathf.Sin(Time.time * 20)));
                n++;
            }
            HideRocks(n);
        }

        // ------------------------------------------------------------ 困兽旗 / 阵壁
        void SetFlag(int i, float prog, bool planted, bool fallen)
        {
            float h = 9f * Mathf.Clamp01(prog);
            Act(_flagPole[i], prog > .01f || fallen);
            _flagPole[i].localScale = new Vector3(.32f, Mathf.Max(.01f, h) * .5f, .32f); _flagPole[i].localPosition = new Vector3(0, h * .5f, 0);
            _flagPole[i].parent.localRotation = fallen ? Quaternion.Euler(0, 0, 74) : Quaternion.identity;
            Act(_flagBanner[i], planted || fallen); Act(_flagPillar[i], planted && !fallen);
            Act(_flagGlow[i], prog > .01f && !fallen);
        }

        void Flags(Sim sim, HuntState H)
        {
            float t = Time.time;
            for (int i = 0; i < 4 && i < H.Flags.Count; i++)
            {
                var f = H.Flags[i]; bool fallen = H.FormationBroken;
                SetFlag(i, f.Planted || fallen ? 1 : f.Progress, f.Planted, fallen);
                if (_flagGlow[i].gameObject.activeSelf)
                {
                    float k = f.Planted ? 1.6f + .3f * Mathf.Sin(t * 3 + i) : (.6f + f.Progress * 1.4f) * (.7f + .3f * Mathf.Sin(t * 12));
                    _flagGlowMat[i].SetColor("_Color", new Color(.45f, .9f, 1f, .6f) * k);
                    _flagGlow[i].localScale = new Vector3(4f + f.Progress * 2, .05f, 4f + f.Progress * 2);
                }
                if (f.Planted) _flagBanner[i].localRotation = Quaternion.Euler(0, Mathf.Sin(t * 2.3f + i) * 12, Mathf.Sin(t * 3.1f + i) * 3);
            }
            bool ring = H.Formation && !H.FormationBroken; Act(_ring, ring);
            if (ring)
            {
                float hp = HB.BARRIER_HITS > 0 ? H.BarrierHp / (float)HB.BARRIER_HITS : 1;
                var c = Color.Lerp(new Color(1f, .3f, .2f, .5f), new Color(.5f, .9f, 1f, .5f), hp) * (1.1f + H.BarrierFlash * 3f + .15f * Mathf.Sin(t * 4));
                _ringMat.SetColor("_Color", c); _ring.localScale = new Vector3(HB.RING_R, 7f + H.BarrierFlash * 5f, HB.RING_R);
            }
        }

        // ============================================================ 搭建
        static Mesh _shardMesh, _annulus;
        void BuildBeast()
        {
            _beast = new GameObject("撼山兕").transform; _beast.SetParent(transform, false);
            var hide = Mats.Toon(Color.white, .35f, null, .32f);
            _body = Prim.Empty("body", _beast).transform; _body.localPosition = new Vector3(0, PivotY, 0);
            Obj("torso", _body, BeastMesh.Torso(), hide);
            // 头颈
            _head = Prim.Empty("head", _body).transform; _head.localPosition = new Vector3(0, 8.8f - PivotY, 13.6f);
            Obj("head", _head, BeastMesh.Head(), hide);
            _jaw = Prim.Empty("jaw", _head).transform; _jaw.localPosition = new Vector3(0, -1.3f, 2.2f);
            Obj("jaw", _jaw, BeastMesh.Jaw(), hide);
            _eyeMat = Mats.Glow(new Color(1f, .62f, .18f), 2.2f, false);
            for (int s = -1; s <= 1; s += 2) Prim.Make(PrimitiveType.Sphere, _head, _eyeMat, new Vector3(s * 2.35f, .95f, 3.6f), new Vector3(.55f, .42f, .55f), "eye");
            _mouthMat = Mats.Glow(new Color(1f, .5f, .12f, .6f), 1.5f);
            _mouthGlow = Prim.Make(PrimitiveType.Sphere, _head, _mouthMat, new Vector3(0, -1.6f, 6.4f), Vector3.one * 2, "mouth glow"); _mouthGlow.SetActive(false);
            _heldRock = Art.MeshObj("held rock", _head, HuntScene.Boulder(2), HuntScene.RockMat, new Vector3(0, 4.6f, 7.4f), Vector3.one * 2.2f); _heldRock.SetActive(false);
            // 腿
            Vector3[] hips = { new Vector3(-4.3f, -1f, 7.5f), new Vector3(4.3f, -1f, 7.5f), new Vector3(-4.5f, -1f, -8.5f), new Vector3(4.5f, -1f, -8.5f) };
            var leg = BeastMesh.Leg(PivotY - 1f);
            for (int i = 0; i < 4; i++) { _legs[i] = Prim.Empty("leg" + i, _body).transform; _legs[i].localPosition = hips[i]; Obj("leg", _legs[i], leg, hide); }
            // 尾
            _tail0 = Prim.Empty("tail0", _body).transform; _tail0.localPosition = new Vector3(0, 1.2f, -13f); Obj("tail", _tail0, BeastMesh.TailSeg(2.4f, 1.8f), hide);
            _tail1 = Prim.Empty("tail1", _tail0).transform; _tail1.localPosition = new Vector3(0, -1.4f, -6f); Obj("tail", _tail1, BeastMesh.TailSeg(1.8f, 1.2f), hide);
            _tail2 = Prim.Empty("tail2", _tail1).transform; _tail2.localPosition = new Vector3(0, -1.0f, -6f); Obj("tail", _tail2, BeastMesh.TailEnd(), hide);
            // 玄甲(位置同 Sim.PlateDefs)
            Vector3[] pl = { L(-5.4f, 11.4f, 6f), L(5.4f, 11.4f, 6f), L(0, 14.8f, -2f), L(0, 11f, -14.2f) };
            Vector3[] pn = { L(-.8f, .6f, .1f), L(.8f, .6f, .1f), L(0, 1f, -.1f), L(0, .55f, -.85f) };
            Vector3[] ps = { new Vector3(3.2f, 1.6f, 4.4f), new Vector3(3.2f, 1.6f, 4.4f), new Vector3(3.6f, 2.0f, 7.5f), new Vector3(3.0f, 1.5f, 3.6f) };
            var woundMat = Mats.Glow(new Color(1f, .3f, .12f, .8f), 1.8f);
            for (int i = 0; i < 4; i++)
            {
                _plateMats[i] = Mats.Toon(Color.white, .45f, Color.black, .3f);
                var lp = pl[i] - new Vector3(0, PivotY, 0); var rot = Quaternion.FromToRotation(Vector3.up, pn[i].normalized);
                _plates[i] = Obj("plate" + i, _body, BeastMesh.Plate(ps[i], 300 + i, i == 2), _plateMats[i]); _plates[i].transform.localPosition = lp - pn[i].normalized * .9f; _plates[i].transform.localRotation = rot;
                _wounds[i] = Prim.Make(PrimitiveType.Sphere, _body, woundMat, lp - pn[i].normalized * 1.4f, new Vector3(ps[i].x * 1.5f, .6f, ps[i].z * 1.5f), "wound"); _wounds[i].transform.localRotation = rot; _wounds[i].SetActive(false);
            }
            _shardMesh = BeastMesh.Plate(new Vector3(1.1f, .6f, 1.3f), 999, false);
            foreach (var r in _beast.GetComponentsInChildren<Renderer>()) r.shadowCastingMode = ShadowCastingMode.On;
            foreach (var r in _beast.GetComponentsInChildren<Renderer>(true)) if (r.sharedMaterial == _eyeMat || r.sharedMaterial == _mouthMat || r.sharedMaterial == woundMat) r.shadowCastingMode = ShadowCastingMode.Off;
        }

        static GameObject Obj(string name, Transform parent, Mesh m, Material mat)
        {
            var g = new GameObject(name); g.transform.SetParent(parent, false);
            g.AddComponent<MeshFilter>().sharedMesh = m; g.AddComponent<MeshRenderer>().sharedMaterial = mat; return g;
        }

        Transform Decal(string name, Mesh m, Material mat)
        {
            var g = new GameObject(name); g.transform.SetParent(transform, false);
            g.AddComponent<MeshFilter>().sharedMesh = m; var r = g.AddComponent<MeshRenderer>(); r.sharedMaterial = mat; r.shadowCastingMode = ShadowCastingMode.Off; r.receiveShadows = false;
            g.SetActive(false); return g.transform;
        }

        void BuildDecals()
        {
            _annulus = BeastMesh.Sector(Mathf.PI, .9f, 1f, 1f, 1f, 64);
            var disc = BeastMesh.Sector(Mathf.PI, 0, 1f, .12f, .45f, 64);
            _mStomp = Mats.Glow(new Color(1f, .35f, .12f, .55f), 1f, false); _mBreath = Mats.Glow(new Color(1f, .5f, .1f, .5f), 1f, false); _mTail = Mats.Glow(new Color(1f, .3f, .15f, .5f), 1f, false); _mRockMark = Mats.Glow(new Color(1f, .5f, .2f, .6f), 1f, false);
            _stompFill = Decal("stomp fill", disc, _mStomp); _stompEdge = Decal("stomp edge", _annulus, _mStomp);
            _breathFill = Decal("breath fill", BeastMesh.Sector(HB.BREATH_HALF, 0, 1f, .1f, .5f, 24), _mBreath); _breathEdge = Decal("breath edge", BeastMesh.SectorEdge(HB.BREATH_HALF, .025f, 24), _mBreath);
            _tailFill = Decal("tail fill", BeastMesh.Sector(HB.TAIL_HALF, 0, 1f, .1f, .5f, 24), _mTail); _tailEdge = Decal("tail edge", BeastMesh.SectorEdge(HB.TAIL_HALF, .03f, 24), _mTail);
            _mFire = Mats.Glow(new Color(1f, .45f, .1f, .55f), 1.8f, false);
            _fire = Decal("breath fire", BeastMesh.FireCone(), _mFire);
            _mLane = Mats.Glow(new Color(1f, .3f, .1f, .5f), 1f, false); _mLeap = Mats.Glow(new Color(1f, .25f, .1f, .5f), 1f, false);
            _mLeapPillar = Mats.Glow(new Color(1f, .3f, .12f, .16f), 1.2f, false); _mShock = Mats.Glow(new Color(1f, .86f, .6f, .9f), 1.5f, false);
            _laneFill = Decal("charge lane fill", BeastMesh.Lane(.12f, .5f), _mLane); _laneEdge = Decal("charge lane edge", BeastMesh.LaneEdge(.06f), _mLane);
            _leapFill = Decal("leap fill", disc, _mLeap); _leapEdge = Decal("leap edge", _annulus, _mLeap);
            _shock = Decal("shock ring", BeastMesh.Sector(Mathf.PI, .82f, 1f, 0f, .8f, 64), _mShock);
            var pil = Prim.Make(PrimitiveType.Cylinder, transform, _mLeapPillar, Vector3.zero, Vector3.one, "leap pillar");
            var pc = pil.GetComponent<UnityEngine.Collider>(); if (pc != null) Destroy(pc);
            pil.GetComponent<Renderer>().shadowCastingMode = ShadowCastingMode.Off; pil.SetActive(false); _leapPillar = pil.transform;
        }

        void BuildFlags()
        {
            var poleMat = Mats.Toon(new Color(.36f, .26f, .16f), .3f); var clothMat = Mats.Toon(new Color(.82f, .9f, .95f), .3f, new Color(.08f, .2f, .26f), .5f);
            var runeMat = Mats.Glow(new Color(.4f, .85f, 1f), 2f, false);
            for (int i = 0; i < 4; i++)
            {
                float ang = Mathf.PI * .25f + i * Mathf.PI * .5f, x = Mathf.Sin(ang) * HB.FLAG_R, z = Mathf.Cos(ang) * HB.FLAG_R, h = BeastValley.Height(x, z);
                var root = Prim.Empty("hunt flag " + i, transform).transform; root.localPosition = new Vector3(x, h + .4f, -z);
                var tilt = Prim.Empty("tilt", root).transform;
                _flagPole[i] = Prim.Make(PrimitiveType.Cylinder, tilt, poleMat, Vector3.zero, Vector3.one, "pole").transform;
                var bn = Prim.Empty("banner", tilt).transform; bn.localPosition = new Vector3(0, 8.6f, 0); _flagBanner[i] = bn;
                Prim.Make(PrimitiveType.Cube, bn, clothMat, new Vector3(1.4f, -1.8f, 0), new Vector3(2.6f, 3.8f, .08f), "cloth");
                Prim.Make(PrimitiveType.Cube, bn, runeMat, new Vector3(1.4f, -1.8f, .06f), new Vector3(1.0f, 1.6f, .02f), "rune");
                Prim.Make(PrimitiveType.Cube, bn, poleMat, new Vector3(1.4f, 0, 0), new Vector3(3f, .18f, .18f), "crossbar");
                _flagGlowMat[i] = Mats.Glow(new Color(.45f, .9f, 1f, .6f), 1.5f);
                _flagGlow[i] = Prim.Make(PrimitiveType.Cylinder, root, _flagGlowMat[i], new Vector3(0, .05f, 0), new Vector3(4, .05f, 4), "plant glow").transform;
                _flagPillar[i] = Prim.Make(PrimitiveType.Cylinder, root, Mats.Glow(new Color(.45f, .85f, 1f, .25f), 1.4f), new Vector3(0, 30, 0), new Vector3(1.2f, 30, 1.2f), "light pillar").transform;
                SetFlag(i, 0, false, false);
            }
            _ringMat = Mats.Glow(new Color(.5f, .9f, 1f, .5f), 1.2f, false);
            var rg = new GameObject("formation ring"); rg.transform.SetParent(transform, false); rg.transform.localPosition = new Vector3(0, BeastValley.Height(0, 0) - .5f, 0);
            rg.AddComponent<MeshFilter>().sharedMesh = BeastMesh.RingWall(96); var rr = rg.AddComponent<MeshRenderer>(); rr.sharedMaterial = _ringMat; rr.shadowCastingMode = ShadowCastingMode.Off;
            _ring = rg.transform; rg.SetActive(false);
        }
    }

    /// <summary>撼山兕的程序网格: 放样曲面(沿脊线的椭圆截面, Perlin 起伏)+ 顶点色(背深/腹浅/苔斑/岩纹)。</summary>
    public static class BeastMesh
    {
        sealed class B
        {
            public readonly List<Vector3> V = new List<Vector3>(); public readonly List<Color> C = new List<Color>(); public readonly List<int> T = new List<int>();
            public void Tri(int a, int b, int c, Vector3 center)
            {
                var n = Vector3.Cross(V[b] - V[a], V[c] - V[a]); var mid = (V[a] + V[b] + V[c]) / 3f;
                if (Vector3.Dot(n, mid - center) < 0) { T.Add(a); T.Add(c); T.Add(b); } else { T.Add(a); T.Add(b); T.Add(c); }
            }
            public Mesh Make(string name)
            {
                var lin = QualitySettings.activeColorSpace == ColorSpace.Linear; if (lin) for (int i = 0; i < C.Count; i++) C[i] = C[i].linear;
                var m = new Mesh { name = name }; if (V.Count > 65000) m.indexFormat = IndexFormat.UInt32;
                m.SetVertices(V); m.SetColors(C); m.SetTriangles(T, 0); m.RecalculateNormals(); m.RecalculateBounds(); return m;
            }
        }

        static readonly Color Hide = new Color(.40f, .36f, .32f), HideDark = new Color(.24f, .22f, .21f), Belly = new Color(.62f, .55f, .45f), Moss = new Color(.34f, .40f, .22f), Horn = new Color(.86f, .80f, .66f), HornDark = new Color(.28f, .24f, .20f);

        /// <summary>沿 pts 放样; rx/ry 截面半径; col(t, 截面角 sin=上) 着色; noise 起伏幅度; 两端封口。</summary>
        static void Loft(B b, Vector3[] pts, float[] rx, float[] ry, int seg, Func<float, float, float, Color> col, float noise, int seed, bool capStart = true, bool capEnd = true)
        {
            int n = pts.Length, first = b.V.Count; float s0 = seed * 1.37f;
            for (int i = 0; i < n; i++)
            {
                var tg = (pts[Mathf.Min(n - 1, i + 1)] - pts[Mathf.Max(0, i - 1)]).normalized;
                var up = Mathf.Abs(tg.y) > .95f ? Vector3.forward : Vector3.up;
                var side = Vector3.Cross(up, tg).normalized; var u = Vector3.Cross(tg, side).normalized;
                float tt = i / (float)(n - 1);
                for (int j = 0; j < seg; j++)
                {
                    float a = j * Mathf.PI * 2 / seg, ca = Mathf.Cos(a), sa = Mathf.Sin(a);
                    float nz = 1 + noise * (Mathf.PerlinNoise(s0 + tt * 6f + ca * .8f, s0 * .5f + sa * 1.3f) - .5f) * 2f;
                    var p = pts[i] + side * (ca * rx[i] * nz) + u * (sa * ry[i] * nz);
                    b.V.Add(p); b.C.Add(col(tt, sa, Mathf.PerlinNoise(p.x * .11f + p.y * .07f + s0, p.z * .11f + s0 * .3f)));
                }
            }
            for (int i = 0; i + 1 < n; i++)
            {
                var cen = (pts[i] + pts[i + 1]) * .5f;
                for (int j = 0; j < seg; j++)
                {
                    int a = first + i * seg + j, c = first + i * seg + (j + 1) % seg, d = first + (i + 1) * seg + j, e = first + (i + 1) * seg + (j + 1) % seg;
                    b.Tri(a, c, d, cen); b.Tri(c, e, d, cen);
                }
            }
            if (capStart) Cap(b, first, seg, pts[0], pts[0] - (pts[1] - pts[0]).normalized * .3f, col(0, 0, .5f));
            if (capEnd) Cap(b, first + (n - 1) * seg, seg, pts[n - 1], pts[n - 1] + (pts[n - 1] - pts[n - 2]).normalized * .3f, col(1, 0, .5f));
        }
        static void Cap(B b, int ring, int seg, Vector3 c, Vector3 tip, Color col)
        {
            int ci = b.V.Count; b.V.Add(tip); b.C.Add(col); var inner = c + (c - tip) * 3f;
            for (int j = 0; j < seg; j++) b.Tri(ring + j, ring + (j + 1) % seg, ci, inner);
        }
        /// <summary>Catmull-Rom 加密控制点。</summary>
        static void Spline(Vector3[] p, float[] a, float[] b, int per, out Vector3[] op, out float[] oa, out float[] ob)
        {
            int n = (p.Length - 1) * per + 1; op = new Vector3[n]; oa = new float[n]; ob = new float[n];
            for (int i = 0; i < n; i++)
            {
                float f = i / (float)per; int k = Mathf.Min(p.Length - 2, (int)f); float t = f - k;
                Vector3 p0 = p[Mathf.Max(0, k - 1)], p1 = p[k], p2 = p[k + 1], p3 = p[Mathf.Min(p.Length - 1, k + 2)];
                op[i] = .5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t);
                oa[i] = CR(a, k, t); ob[i] = CR(b, k, t);      // 半径也走 Catmull-Rom: 逐段 Ease 会在控制点处起棱, 卡通光照下成一圈圈条纹
            }
        }
        static float Ease(float x) => x * x * (3 - 2 * x);
        static float CR(float[] v, int k, float t)
        {
            float p0 = v[Mathf.Max(0, k - 1)], p1 = v[k], p2 = v[k + 1], p3 = v[Mathf.Min(v.Length - 1, k + 2)];
            return Mathf.Max(.02f, .5f * (2 * p1 + (-p0 + p2) * t + (2 * p0 - 5 * p1 + 4 * p2 - p3) * t * t + (-p0 + 3 * p1 - 3 * p2 + p3) * t * t * t));
        }

        static Color HideCol(float t, float up, float n)
        {
            var c = up > 0 ? Color.Lerp(Hide, HideDark, up * .6f) : Color.Lerp(Hide, Belly, -up * .9f);
            if (up > .45f && n > .58f) c = Color.Lerp(c, Moss, Mathf.Clamp01((n - .58f) * 3f) * .55f * Mathf.Clamp01((up - .45f) * 3f));
            c *= .93f + n * .12f; c.a = 1; return c;
        }

        /// <summary>躯干 + 颈(枢轴在肩高 8.6 处; 坐标相对枢轴)。背上一列岩刺。</summary>
        public static Mesh Torso()
        {
            var b = new B(); float y0 = -8.6f;
            Vector3[] p = { new Vector3(0, 9.4f + y0, -14.5f), new Vector3(0, 9.1f + y0, -12.2f), new Vector3(0, 8.8f + y0, -8f), new Vector3(0, 8.5f + y0, -3f), new Vector3(0, 8.9f + y0, 2f), new Vector3(0, 9.7f + y0, 6f), new Vector3(0, 9.5f + y0, 10f), new Vector3(0, 9.0f + y0, 13f), new Vector3(0, 8.7f + y0, 15f) };
            float[] rx = { 2.4f, 4.6f, 5.5f, 5.5f, 5.8f, 6.1f, 5.2f, 3.9f, 3.1f }, ry = { 2.3f, 4.4f, 5.0f, 4.9f, 5.4f, 5.9f, 5.0f, 3.9f, 3.3f };
            Spline(p, rx, ry, 6, out var sp, out var sx, out var sy);
            Loft(b, sp, sx, sy, 36, HideCol, .04f, 1);
            // 背脊岩刺(玄甲之间)
            for (int i = 0; i < 9; i++)
            {
                float z = -12 + i * 2.9f; if (z > -6 && z < 2) continue; float top = 0;
                for (int k = 0; k + 1 < p.Length; k++) if (z >= p[k].z && z <= p[k + 1].z) { float t = (z - p[k].z) / (p[k + 1].z - p[k].z); top = Mathf.Lerp(p[k].y + ry[k], p[k + 1].y + ry[k + 1], t); }
                Spike(b, new Vector3(0, top - .4f, z), new Vector3(0, 1f, -.35f), 1.0f + (i % 3) * .35f, 2.2f + (i % 2) * .8f, 50 + i);
            }
            return b.Make("hanshan torso");
        }

        static void Spike(B b, Vector3 basePt, Vector3 dir, float r, float len, int seed)
        {
            dir.Normalize(); var pts = new[] { basePt, basePt + dir * len * .5f, basePt + dir * len };
            Loft(b, pts, new[] { r, r * .55f, .05f }, new[] { r, r * .55f, .05f }, 7, (t, up, n) => Color.Lerp(HornDark, Horn, t * .8f) * (.9f + n * .15f), .1f, seed, true, false);
        }

        static void HornLoft(B b, Vector3[] pts, float r0, int seed)
        {
            var rr = new float[pts.Length]; for (int i = 0; i < pts.Length; i++) rr[i] = Mathf.Lerp(r0, .04f, Mathf.Pow(i / (float)(pts.Length - 1), .8f));
            Loft(b, pts, rr, rr, 12, (t, up, n) => { var c = Color.Lerp(HornDark, Horn, Mathf.Clamp01(t * 1.4f)); float ring = Mathf.Repeat(t * 7, 1) < .12f ? .85f : 1f; c *= ring * (.92f + n * .1f); c.a = 1; return c; }, .04f, seed, true, false);
        }

        /// <summary>头(枢轴在颈根)。独角 + 两只后掠眉角 + 眉骨棱。</summary>
        public static Mesh Head()
        {
            var b = new B();
            Vector3[] p = { new Vector3(0, .2f, -.6f), new Vector3(0, .4f, 1.8f), new Vector3(0, -.2f, 4.4f), new Vector3(0, -.9f, 6.6f), new Vector3(0, -1.4f, 8.2f), new Vector3(0, -1.6f, 9.0f) };
            float[] rx = { 3.2f, 3.4f, 3.0f, 2.4f, 1.8f, .9f }, ry = { 3.3f, 3.1f, 2.5f, 1.9f, 1.4f, .8f };
            Spline(p, rx, ry, 4, out var sp, out var sx, out var sy);
            Loft(b, sp, sx, sy, 22, (t, up, n) => { var c = HideCol(t, up, n); if (t > .85f) c = Color.Lerp(c, HornDark, .5f); return c; }, .06f, 7);
            // 眉骨
            for (int s = -1; s <= 1; s += 2) Loft(b, new[] { new Vector3(s * .6f, 1.9f, 1.6f), new Vector3(s * 1.9f, 1.75f, 3.3f), new Vector3(s * 2.6f, 1.4f, 4.4f) }, new[] { .5f, .7f, .35f }, new[] { .4f, .55f, .3f }, 8, (t, up, n) => HideDark * (.9f + n * .2f), .08f, 20 + s);
            // 独角(鼻上, 向上前弯)
            HornLoft(b, new[] { new Vector3(0, .5f, 6.2f), new Vector3(0, 2.4f, 7.2f), new Vector3(0, 4.4f, 7.6f), new Vector3(0, 6.2f, 7.1f), new Vector3(0, 7.4f, 6.0f) }, 1.35f, 30);
            HornLoft(b, new[] { new Vector3(0, -.2f, 7.9f), new Vector3(0, .9f, 8.6f), new Vector3(0, 1.8f, 8.7f) }, .6f, 31);
            // 眉角(后掠)
            for (int s = -1; s <= 1; s += 2) HornLoft(b, new[] { new Vector3(s * 2.0f, 2.2f, 1.6f), new Vector3(s * 3.0f, 3.2f, .2f), new Vector3(s * 3.6f, 3.8f, -1.8f), new Vector3(s * 3.7f, 3.6f, -3.4f) }, .75f, 32 + s);
            // 颈后岩领
            for (int i = 0; i < 5; i++) { float a = (i - 2) * .55f; Spike(b, new Vector3(Mathf.Sin(a) * 2.6f, 1.6f + Mathf.Cos(a) * 1.4f, -.6f), new Vector3(Mathf.Sin(a) * .7f, 1f, -.9f), .7f, 2.2f - Mathf.Abs(i - 2) * .4f, 60 + i); }
            return b.Make("hanshan head");
        }

        public static Mesh Jaw()
        {
            var b = new B();
            Vector3[] p = { new Vector3(0, 0, -.4f), new Vector3(0, -.5f, 2f), new Vector3(0, -.6f, 4.2f), new Vector3(0, -.4f, 5.8f) };
            float[] rx = { 2.3f, 2.1f, 1.6f, .9f }, ry = { 1.0f, .9f, .7f, .4f };
            Loft(b, p, rx, ry, 14, (t, up, n) => up > .3f ? new Color(.35f, .1f, .09f) : HideCol(t, up, n), .05f, 9);
            for (int s = -1; s <= 1; s += 2) Spike(b, new Vector3(s * 1.2f, .2f, 4.6f), new Vector3(s * .2f, 1f, .2f), .3f, 1.1f, 70 + s);      // 獠牙
            return b.Make("hanshan jaw");
        }

        /// <summary>柱腿(枢轴在髋/肩, 向下 len 到地)。三趾角质蹄。</summary>
        public static Mesh Leg(float len)
        {
            var b = new B();
            Vector3[] p = { new Vector3(0, .8f, 0), new Vector3(0, -len * .35f, .3f), new Vector3(0, -len * .62f, .1f), new Vector3(0, -len * .86f, .35f), new Vector3(0, -len + .05f, .55f) };
            float[] r = { 2.7f, 2.3f, 1.65f, 1.75f, 2.05f };
            Loft(b, p, r, r, 16, (t, up, n) => { var c = Color.Lerp(Hide, HideDark, t * .7f); if (t > .9f) c = HornDark; c *= .9f + n * .2f; c.a = 1; return c; }, .08f, 11);
            for (int i = -1; i <= 1; i++) Loft(b, new[] { new Vector3(i * 1.1f, -len + .5f, 1.4f), new Vector3(i * 1.25f, -len + .25f, 2.4f), new Vector3(i * 1.3f, -len + .05f, 2.9f) }, new[] { .7f, .5f, .15f }, new[] { .55f, .4f, .12f }, 8, (t, up, n) => Color.Lerp(HornDark, Horn * .7f, t), .05f, 80 + i);
            return b.Make("hanshan leg");
        }

        public static Mesh TailSeg(float r0, float r1)
        {
            var b = new B();
            Loft(b, new[] { new Vector3(0, 0, .6f), new Vector3(0, -.6f, -3f), new Vector3(0, -1.4f, -6.4f) }, new[] { r0, (r0 + r1) * .5f, r1 }, new[] { r0 * .95f, (r0 + r1) * .47f, r1 * .95f }, 14, HideCol, .07f, (int)(r0 * 10));
            Spike(b, new Vector3(0, r0 * .85f - .3f, -2.4f), new Vector3(0, 1f, -.6f), r0 * .35f, r0 * .9f, (int)(r0 * 17));
            return b.Make("hanshan tail");
        }

        /// <summary>尾梢 + 岩锤。</summary>
        public static Mesh TailEnd()
        {
            var b = new B();
            Loft(b, new[] { new Vector3(0, 0, .6f), new Vector3(0, -.4f, -3f), new Vector3(0, -.8f, -5.6f) }, new[] { 1.2f, .9f, .8f }, new[] { 1.1f, .85f, .75f }, 12, HideCol, .07f, 41);
            Loft(b, new[] { new Vector3(0, -.8f, -5f), new Vector3(0, -.9f, -7f), new Vector3(0, -.9f, -9.2f), new Vector3(0, -.8f, -10.4f) }, new[] { 1.2f, 2.3f, 2.0f, .6f }, new[] { 1.1f, 1.9f, 1.7f, .5f }, 10, (t, up, n) => Color.Lerp(HornDark, new Color(.4f, .36f, .3f), n), .22f, 42);
            for (int i = 0; i < 6; i++) { float a = i * Mathf.PI / 3; Spike(b, new Vector3(Mathf.Cos(a) * 1.7f, -.9f + Mathf.Sin(a) * 1.4f, -7.6f), new Vector3(Mathf.Cos(a), Mathf.Sin(a), -.3f), .45f, 1.6f, 90 + i); }
            return b.Make("hanshan tail end");
        }

        /// <summary>玄甲: 隆起的岩壳(半椭球 + 棱纹 + 边缘赭色), size = 半宽/厚/半长; ridge: 背脊甲多一排岩峰。</summary>
        public static Mesh Plate(Vector3 size, int seed, bool ridge, Color? ironC = null, Color? veinC = null, Color? topC = null)
        {
            var b = new B(); int seg = 18, rings = 7; float s0 = seed * .71f;
            Color iron = ironC ?? new Color(.29f, .28f, .27f), ochre = new Color(.46f, .39f, .30f), vein = veinC ?? new Color(.44f, .41f, .37f);
            int top = b.V.Count; b.V.Add(new Vector3(0, size.y, 0)); b.C.Add(iron);
            for (int i = 1; i <= rings; i++)
            {
                float th = i / (float)rings * Mathf.PI * .5f, y = Mathf.Cos(th), s = Mathf.Sin(th);
                for (int j = 0; j < seg; j++)
                {
                    float a = j * Mathf.PI * 2 / seg, n = Mathf.PerlinNoise(s0 + Mathf.Cos(a) * 1.4f + i * .3f, s0 + Mathf.Sin(a) * 1.4f);
                    float facet = 1 + .12f * Mathf.Abs(Mathf.Sin(a * 5 + s0)) + (n - .5f) * .25f;
                    b.V.Add(new Vector3(Mathf.Cos(a) * s * size.x * facet, y * size.y * (1 + (n - .5f) * .3f), Mathf.Sin(a) * s * size.z * facet));
                    var c = Color.Lerp(iron, vein, n); if (i >= rings - 1) c = Color.Lerp(c, ochre, topC.HasValue ? .2f : .5f);
                    if (topC.HasValue && i <= 3 && n > .48f) c = Color.Lerp(c, topC.Value, Mathf.Clamp01((n - .48f) * 5f) * .75f);
                    c.a = 1; b.C.Add(c);
                }
            }
            int bot = b.V.Count; b.V.Add(new Vector3(0, -size.y * .2f, 0)); b.C.Add(iron);
            var cen = new Vector3(0, -size.y * .5f, 0);
            Func<int, int, int> R = (i, j) => 1 + top + (i - 1) * seg + ((j % seg) + seg) % seg;
            for (int j = 0; j < seg; j++) { b.Tri(top, R(1, j), R(1, j + 1), cen); b.Tri(bot, R(rings, j), R(rings, j + 1), new Vector3(0, size.y, 0)); }
            for (int i = 1; i < rings; i++) for (int j = 0; j < seg; j++) { b.Tri(R(i, j), R(i, j + 1), R(i + 1, j + 1), cen); b.Tri(R(i, j), R(i + 1, j + 1), R(i + 1, j), cen); }
            if (ridge) for (int k = 0; k < 4; k++) Spike(b, new Vector3(0, size.y * .85f, -size.z * .6f + k * size.z * .4f), new Vector3(0, 1, -.3f), 1.1f, 2.6f + (k % 2) * .9f, seed + k);
            return b.Make("hanshan plate");
        }

        /// <summary>地面扇形(局部 +z 为正前, 半角 half, 半径 r0..r1); 顶点 alpha 从 aIn(内) 到 aOut(外), 外缘一道亮边。</summary>
        public static Mesh Sector(float half, float r0, float r1, float aIn, float aOut, int seg)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); var uv = new List<Vector2>();
            for (int j = 0; j <= seg; j++)
            {
                float a = -half + 2 * half * j / seg, s = Mathf.Sin(a), co = Mathf.Cos(a);
                v.Add(new Vector3(s * r0, 0, co * r0)); c.Add(new Color(1, 1, 1, aIn));
                v.Add(new Vector3(s * r1 * .97f, 0, co * r1 * .97f)); c.Add(new Color(1, 1, 1, aOut));
                v.Add(new Vector3(s * r1, 0, co * r1)); c.Add(new Color(1, 1, 1, 1));
                if (j > 0) { int b = (j - 1) * 3, n = j * 3; t.AddRange(new[] { b, n, b + 1, b + 1, n, n + 1, b + 1, n + 1, b + 2, b + 2, n + 1, n + 2 }); }
            }
            for (int i = 0; i < v.Count; i++) uv.Add(new Vector2(.5f, .5f));
            var m = new Mesh { name = "sector" }; m.SetVertices(v); m.SetColors(c); m.SetUVs(0, uv); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
        }
        /// <summary>扇形轮廓(两条边 + 外弧), 线宽 w(单位半径的比例)。</summary>
        public static Mesh SectorEdge(float half, float w, int seg)
        {
            var v = new List<Vector3>(); var t = new List<int>(); var c = new List<Color>();
            void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e) { int k = v.Count; v.Add(a); v.Add(b); v.Add(d); v.Add(e); for (int i = 0; i < 4; i++) c.Add(Color.white); t.AddRange(new[] { k, k + 1, k + 2, k, k + 2, k + 3 }); }
            for (int s = -1; s <= 1; s += 2)
            {
                float a = s * half; var d = new Vector3(Mathf.Sin(a), 0, Mathf.Cos(a)); var n = new Vector3(d.z, 0, -d.x) * w * .5f;
                Quad(-n, n, d + n, d - n);
            }
            for (int j = 0; j < seg; j++)
            {
                float a0 = -half + 2 * half * j / seg, a1 = -half + 2 * half * (j + 1) / seg;
                Vector3 p0 = new Vector3(Mathf.Sin(a0), 0, Mathf.Cos(a0)), p1 = new Vector3(Mathf.Sin(a1), 0, Mathf.Cos(a1));
                Quad(p0 * (1 - w), p1 * (1 - w), p1, p0);
            }
            var m = new Mesh { name = "sector edge" }; m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
        }
        /// <summary>冲撞长条(x -1..1, z 0..1): 中线淡、两侧亮, 末端一道箭头状亮边; alpha 从 aIn(中) 到 aOut(边)。</summary>
        public static Mesh Lane(float aIn, float aOut)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); int n = 24;
            float[] xs = { -1f, -.92f, 0f, .92f, 1f }; float[] al = { 1f, aOut, aIn, aOut, 1f };
            for (int i = 0; i <= n; i++)
            {
                float z = i / (float)n, fade = 1 - .35f * z;
                for (int j = 0; j < xs.Length; j++) { v.Add(new Vector3(xs[j], 0, z)); c.Add(new Color(1, 1, 1, al[j] * fade)); }
                if (i > 0) for (int j = 0; j + 1 < xs.Length; j++) { int a = (i - 1) * xs.Length + j, b = a + 1, d = a + xs.Length, e = d + 1; t.AddRange(new[] { a, b, d, b, e, d }); }
            }
            var m = new Mesh { name = "lane" }; m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
        }
        /// <summary>冲撞长条外框(两侧 + 末端), 线宽 w(单位半宽的比例)。</summary>
        public static Mesh LaneEdge(float w)
        {
            var v = new List<Vector3>(); var t = new List<int>(); var c = new List<Color>();
            void Quad(Vector3 a, Vector3 b, Vector3 d, Vector3 e) { int k = v.Count; v.Add(a); v.Add(b); v.Add(d); v.Add(e); for (int i = 0; i < 4; i++) c.Add(Color.white); t.AddRange(new[] { k, k + 2, k + 1, k, k + 3, k + 2 }); }
            Quad(new Vector3(-1, 0, 0), new Vector3(-1, 0, 1), new Vector3(-1 + w * 2, 0, 1), new Vector3(-1 + w * 2, 0, 0));
            Quad(new Vector3(1 - w * 2, 0, 0), new Vector3(1 - w * 2, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, 0));
            Quad(new Vector3(-1, 0, 1 - w * .15f), new Vector3(-1, 0, 1), new Vector3(1, 0, 1), new Vector3(1, 0, 1 - w * .15f));
            var m = new Mesh { name = "lane edge" }; m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
        }
        /// <summary>吐息火锥(单位: 长 1, 末端半径 1; 沿 +z), 根部亮、末端淡出。</summary>
        public static Mesh FireCone()
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>(); int seg = 20, rings = 8;
            for (int i = 0; i <= rings; i++)
            {
                float z = i / (float)rings, r = .08f + z * .92f, a = i == 0 ? 1f : Mathf.Lerp(.9f, 0f, Mathf.Pow(z, 1.3f));
                for (int j = 0; j < seg; j++) { float an = j * Mathf.PI * 2 / seg; v.Add(new Vector3(Mathf.Cos(an) * r, Mathf.Sin(an) * r, z)); c.Add(new Color(1, 1, 1, a)); }
            }
            for (int i = 0; i < rings; i++) for (int j = 0; j < seg; j++) { int a = i * seg + j, b = i * seg + (j + 1) % seg, d = a + seg, e = b + seg; t.AddRange(new[] { a, b, d, b, e, d }); }
            var m = new Mesh { name = "fire cone" }; m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
        }
        /// <summary>阵壁: 单位半径、高 1 的圆筒壁, 底亮顶淡。</summary>
        public static Mesh RingWall(int seg)
        {
            var v = new List<Vector3>(); var c = new List<Color>(); var t = new List<int>();
            for (int j = 0; j <= seg; j++) { float a = j * Mathf.PI * 2 / seg; var d = new Vector3(Mathf.Cos(a), 0, Mathf.Sin(a)); v.Add(d); v.Add(d + Vector3.up); float k = .7f + .3f * Mathf.Abs(Mathf.Sin(a * 8)); c.Add(new Color(1, 1, 1, k)); c.Add(new Color(1, 1, 1, 0)); }
            for (int j = 0; j < seg; j++) { int a = j * 2; t.AddRange(new[] { a, a + 1, a + 2, a + 1, a + 3, a + 2 }); }
            var m = new Mesh { name = "ring wall" }; m.SetVertices(v); m.SetColors(c); m.SetTriangles(t, 0); m.RecalculateBounds(); return m;
        }
    }
}
