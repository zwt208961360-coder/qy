using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 观星楼的几样外观补充(只读 Sim.Gx / 部件状态):
    /// · 四层机关柱(GuanxingPlan.MarkedPillar): 柱身缠一圈朱红符带 + 朝天井一面嵌一块微光铜盘(靠近时 HUD 另有提示, Hud.Wuxing.cs);
    /// · 带伤部件(开局旧伤或打出来的伤): 两个大面上的裂纹, 耐久越低越多(已毁部件由 GuanxingParts 隐去);
    /// · 浑天仪炸开: 观星台一圈冲击波 + 内层转环碎成铜片飞散落在台面上; 被震荡的人头顶转几颗金星。
    /// </summary>
    public partial class GuanxingView
    {
        // ============================================================ 机关柱
        Transform _mark; Renderer[] _markGlow; Renderer _markDiscGlow; Structure _markFor;
        void MarkedPillar(Sim sim, GuanxingState G, float t)
        {
            var m = G != null ? G.Marked : null;
            if (m != _markFor) { if (_mark != null) Destroy(_mark.gameObject); _mark = null; _markFor = m; if (m != null && m.Boxes.Count > 0) BuildMark(m); }
            if (_mark == null) return;
            bool on = m.State != StructState.Destroyed; if (_mark.gameObject.activeSelf != on) _mark.gameObject.SetActive(on); if (!on) return;
            float k = 1.3f + .5f * Mathf.Sin(t * 2.4f);
            foreach (var r in _markGlow) r.sharedMaterial.SetColor("_Color", new Color(1f * k, .55f * k, .18f * k, 1));
            _markDiscGlow.sharedMaterial.SetColor("_Color", new Color(1f, .75f, .35f, .18f + .12f * Mathf.Sin(t * 2.4f)));      // 两块共用一份材质
        }

        void BuildMark(Structure m)
        {
            var b = m.Boxes[0]; float hw = b.HW, hd = b.HD, h = b.Y1 - b.Y0;
            _mark = Prim.Empty("gxMarkedPillar", transform).transform; _mark.position = new Vector3(b.X, b.Y0, -b.Z); _mark.rotation = U.YawRot(b.Yaw);
            var red = Mats.Toon(new Color(.62f, .08f, .06f), 0f, new Color(.25f, .02f, .01f), .3f);
            var rune = Mats.Glow(new Color(1f, .55f, .18f), 1.6f, false); rune.mainTexture = FormationFx.RuneTex;
            var glows = new List<Renderer>();
            foreach (float y in new[] { h * .42f, h * .58f })
            {   // 两道符带: 朱红底 + 四面金色符文
                Prim.Make(PrimitiveType.Cube, _mark, red, new Vector3(0, y, 0), new Vector3(hw * 2 + .08f, .42f, hd * 2 + .08f), "band");
                for (int f = 0; f < 4; f++)
                {
                    var q = Quaternion.Euler(0, f * 90f, 0); float e = (f % 2 == 0 ? hd : hw) + .05f;
                    var g = Prim.Make(PrimitiveType.Quad, _mark, rune, q * new Vector3(0, 0, -e) + new Vector3(0, y, 0), new Vector3((f % 2 == 0 ? hw : hd) * 2f, .34f, 1), "rune"); g.transform.localRotation = q; glows.Add(g.GetComponent<Renderer>());
                }
                for (int f = 0; f < 2; f++)
                {   // 垂下的两条符纸
                    var p = Prim.Make(PrimitiveType.Cube, _mark, Mats.Glass(new Color(.85f, .72f, .4f, 1f)), new Vector3((f - .5f) * hw, y - .5f, -hd - .07f), new Vector3(.22f, .7f, .02f), "paper"); p.transform.localRotation = Quaternion.Euler(4, 0, (f - .5f) * 10f);
                }
            }
            _markGlow = glows.ToArray();
            // 铜盘: 嵌在朝天井(楼中心)那一面, 盘心微光
            var toC = new Vector3(GuanxingPlan.TC.X - b.X, 0, -(GuanxingPlan.TC.Z - b.Z)); if (toC.sqrMagnitude < .01f) toC = Vector3.forward; toC.Normalize();
            var local = Quaternion.Inverse(_mark.rotation) * toC; Vector3 n; float off;
            if (Mathf.Abs(local.x) > Mathf.Abs(local.z)) { n = new Vector3(Mathf.Sign(local.x), 0, 0); off = hw; } else { n = new Vector3(0, 0, Mathf.Sign(local.z)); off = hd; }
            var bronze = GuanxingModel.Mat("bronze") ?? Mats.Solid(new Color(.72f, .5f, .25f), .7f);
            var ringM = Art.GlowTex(Art.RingTex, new Color(1f, .72f, .32f, .55f)); var glowM = Art.GlowTex(Art.SoftPuffTex, new Color(1f, .75f, .35f, .25f));
            var dg = new List<Renderer>();
            foreach (var nn in new[] { n, -n })
            {   // 两面各嵌一块: 朝天井一面(飞过天井看得见)与朝回廊一面(走上四层看得见)
                float o2 = off;
                var disc = Prim.Make(PrimitiveType.Cylinder, _mark, bronze, nn * (o2 + .03f) + new Vector3(0, h * .5f, 0), new Vector3(.95f, .04f, .95f), "disc"); disc.transform.localRotation = Quaternion.FromToRotation(Vector3.up, nn);
                Prim.Make(PrimitiveType.Sphere, _mark, bronze, nn * (o2 + .07f) + new Vector3(0, h * .5f, 0), new Vector3(.24f, .24f, .24f), "boss");
                var ring = Prim.Make(PrimitiveType.Quad, _mark, ringM, nn * (o2 + .09f) + new Vector3(0, h * .5f, 0), Vector3.one * .82f, "discRing"); ring.transform.localRotation = Quaternion.LookRotation(-nn);
                var gl = Prim.Make(PrimitiveType.Quad, _mark, glowM, nn * (o2 + .11f) + new Vector3(0, h * .5f, 0), Vector3.one * 1.3f, "discGlow"); gl.transform.localRotation = Quaternion.LookRotation(-nn); dg.Add(gl.GetComponent<Renderer>());
            }
            _markDiscGlow = dg[0];
        }

        // ============================================================ 带伤部件的裂纹
        readonly Dictionary<Structure, (GameObject Go, int Tier)> _cracks = new Dictionary<Structure, (GameObject, int)>();
        WorldEnv _crackEnv; static Material _crackMat; float _crackScanT;
        void Cracks(Sim sim)
        {
            if (sim.Env != _crackEnv) { foreach (var kv in _cracks) if (kv.Value.Go != null) Destroy(kv.Value.Go); _cracks.Clear(); _crackEnv = sim.Env; }
            if (Time.time - _crackScanT < .25f) return; _crackScanT = Time.time;      // 部件状态变化不频繁: 四分之一秒查一次
            if (_crackMat == null) _crackMat = Mats.Toon(new Color(.09f, .06f, .045f), 0f, null, 0f);
            foreach (var s in sim.Env.Structures)
            {
                if (s.Indestructible || s.Boxes.Count == 0 || !GuanxingModel.PartIx.ContainsKey(s.Id)) continue;
                float r = s.MaxHp > 0 ? Mathf.Clamp01(s.Hp / s.MaxHp) : 1;
                int tier = s.State == StructState.Destroyed ? 0 : r < .4f ? 3 : r < .65f ? 2 : (r < .92f || s.State == StructState.Damaged) ? 1 : 0;
                _cracks.TryGetValue(s, out var cur);
                if (cur.Go != null && cur.Tier == tier) continue;
                if (cur.Go != null) Destroy(cur.Go);
                if (tier == 0) { _cracks.Remove(s); continue; }
                _cracks[s] = (BuildCracks(s, tier), tier);
            }
        }

        GameObject BuildCracks(Structure s, int tier)
        {
            var V = new List<Vector3>(); var T = new List<int>(); var rnd = new System.Random(s.Id * 31 + 7);
            float R() => (float)rnd.NextDouble();
            int nb = Mathf.Min(2, s.Boxes.Count);
            for (int bi = 0; bi < nb; bi++)
            {
                var b = s.Boxes[bi]; float h = b.Y1 - b.Y0, ax = b.HD * 2 * h, az = b.HW * 2 * h, ay = b.HW * 2 * b.HD * 2;
                var rot = U.YawRot(b.Yaw); var c = new Vector3(b.X, (b.Y0 + b.Y1) * .5f, -b.Z);
                // 取面积最大的一对面(墙: 正反两面; 楼面: 顶面)
                for (int side = -1; side <= 1; side += 2)
                {
                    Vector3 n, u, v; float hu, hv;
                    if (ay > ax && ay > az) { if (side < 0) continue; n = Vector3.up; u = Vector3.right; v = Vector3.forward; hu = b.HW; hv = b.HD; }
                    else if (az >= ax) { n = new Vector3(0, 0, side); u = Vector3.right; v = Vector3.up; hu = b.HW; hv = h * .5f; }
                    else { n = new Vector3(side, 0, 0); u = Vector3.forward; v = Vector3.up; hu = b.HD; hv = h * .5f; }
                    float depth = n.y > 0 ? h * .5f : (n.z != 0 ? b.HD : b.HW);
                    int count = tier * 2 + (hu * hv > 4 ? tier : 0);
                    float scale = Mathf.Clamp(Mathf.Min(hu, hv) * 1.4f, .5f, 2.4f);
                    for (int k = 0; k < count; k++)
                    {
                        var p = new Vector2((R() - .5f) * hu * 1.5f, (R() - .5f) * hv * 1.5f); float ang = R() * Mathf.PI * 2f, len = scale * (.35f + .25f * tier) * (.7f + R() * .6f);
                        int segs = 3 + tier;
                        for (int q = 0; q < segs; q++)
                        {
                            ang += (R() - .5f) * 1.3f; var p1 = p + new Vector2(Mathf.Cos(ang), Mathf.Sin(ang)) * len / segs;
                            p1.x = Mathf.Clamp(p1.x, -hu * .95f, hu * .95f); p1.y = Mathf.Clamp(p1.y, -hv * .95f, hv * .95f);
                            float w = (.045f + .015f * tier) * (1f - q / (float)(segs + 1));
                            var dl = (p1 - p); var perp = new Vector2(-dl.y, dl.x).normalized * w;
                            Vector3 W(Vector2 a) => c + rot * (n * (depth + .025f) + u * a.x + v * a.y);
                            int i0 = V.Count; V.Add(W(p - perp)); V.Add(W(p + perp)); V.Add(W(p1 + perp * .7f)); V.Add(W(p1 - perp * .7f));
                            T.Add(i0); T.Add(i0 + 1); T.Add(i0 + 2); T.Add(i0); T.Add(i0 + 2); T.Add(i0 + 3);
                            T.Add(i0); T.Add(i0 + 2); T.Add(i0 + 1); T.Add(i0); T.Add(i0 + 3); T.Add(i0 + 2);      // 双面
                            p = p1;
                            if (tier >= 2 && q == 1 && R() < .6f) { ang += (R() < .5f ? 1 : -1) * 1.1f; }      // 伤得重的分叉
                        }
                    }
                }
            }
            var mesh = new Mesh { name = "gx_cracks" }; mesh.SetVertices(V); mesh.SetTriangles(T, 0); mesh.RecalculateNormals(); mesh.RecalculateBounds();
            var g = new GameObject("cracks_" + s.Name); g.transform.SetParent(transform, false); g.AddComponent<MeshFilter>().sharedMesh = mesh;
            var mr = g.AddComponent<MeshRenderer>(); mr.sharedMaterial = _crackMat; mr.shadowCastingMode = ShadowCastingMode.Off; mr.receiveShadows = false;
            return g;
        }

        // ============================================================ 浑天仪炸开
        float _blastSeen = -2; Transform _shock, _shock2; Material _shockMat, _shockMat2; float _shockT = -9;
        readonly List<(Transform T, Vector3 V, Vector3 W)> _frags = new List<(Transform, Vector3, Vector3)>();
        void Blast(Sim sim, GuanxingState G, float t)
        {
            bool blasted = G != null && G.Blasted;
            var hub = _ring1 != null ? _ring1.parent : null;
            if (!blasted)
            {
                if (_blastSeen > -2) { _blastSeen = -2; foreach (var f in _frags) if (f.T != null) Destroy(f.T.gameObject); _frags.Clear(); if (hub != null) hub.gameObject.SetActive(true); }
                return;
            }
            var a = GuanxingPlan.Armillary; var c = new Vector3(a.X, GuanxingPlan.SummitY, -a.Z); float hubY = GuanxingPlan.SummitY + GuanxingModel.ArmHub;
            if (_blastSeen != G.BlastT)
            {
                _blastSeen = G.BlastT; _shockT = Time.time;
                if (hub != null) hub.gameObject.SetActive(false);      // 内层三道转环与环心的光碎掉
                if (_shock == null)
                {
                    _shockMat = Art.GlowTex(Art.RingTex, new Color(1f, .8f, .4f, 1f)); _shock = Prim.Make(PrimitiveType.Quad, transform, _shockMat, Vector3.zero, Vector3.one, "armShock").transform;
                    _shockMat2 = Art.GlowTex(Art.SoftPuffTex, new Color(1f, .8f, .45f, 1f)); _shock2 = Prim.Make(PrimitiveType.Quad, transform, _shockMat2, Vector3.zero, Vector3.one, "armFlash").transform; _shock2.gameObject.AddComponent<Billboard>();
                }
                var bronze = GuanxingModel.Mat("bronze") ?? Mats.Solid(new Color(.72f, .5f, .25f), .7f); var rnd = new System.Random(7);
                for (int i = 0; i < 28; i++)
                {   // 铜环碎片: 弧形小段(细长方块), 往外上方炸开
                    float ang = i / 28f * Mathf.PI * 2f + (float)rnd.NextDouble() * .3f; var dir = new Vector3(Mathf.Cos(ang), .4f + (float)rnd.NextDouble() * .9f, Mathf.Sin(ang));
                    var g = Prim.Make(PrimitiveType.Cube, transform, bronze, Vector3.zero, new Vector3(.12f, .12f, .7f + (float)rnd.NextDouble() * .8f), "armFrag");
                    g.transform.position = new Vector3(c.x, hubY, c.z) + new Vector3(dir.x, 0, dir.z) * GuanxingModel.ArmR0 * .8f; g.transform.rotation = Random.rotation;
                    _frags.Add((g.transform, dir.normalized * (7f + (float)rnd.NextDouble() * 6f), Random.insideUnitSphere * 540f));
                }
            }
            // 冲击波: 观星台面一圈金色光环向外扩到台沿以外, 中心一团闪光
            float u = (Time.time - _shockT) / 1.3f;
            bool sh = u < 1f; if (_shock.gameObject.activeSelf != sh) { _shock.gameObject.SetActive(sh); _shock2.gameObject.SetActive(sh); }
            if (sh)
            {
                float e = 1f - (1f - u) * (1f - u);
                _shock.position = c + Vector3.up * .4f; _shock.rotation = Quaternion.Euler(90, 0, 0); _shock.localScale = Vector3.one * (4f + 60f * e);
                _shockMat.SetColor("_Color", new Color(1f, .8f, .4f, 1f - u) * 2.2f);
                _shock2.position = new Vector3(c.x, hubY, c.z); _shock2.localScale = Vector3.one * (6f + 14f * e); _shockMat2.SetColor("_Color", new Color(1f, .85f, .5f, (1f - u) * .9f) * 2f);
            }
            // 碎片落到台面
            float dt = Time.deltaTime, floor = GuanxingPlan.SummitY + .08f;
            for (int i = 0; i < _frags.Count; i++)
            {
                var f = _frags[i]; if (f.T == null) continue; if (f.V == Vector3.zero) continue;
                var v = f.V; v.y -= 18f * dt; var p = f.T.position + v * dt;
                if (p.y <= floor && v.y < 0) { p.y = floor; v *= .35f; v.y = -v.y * .3f; if (v.sqrMagnitude < .5f) { v = Vector3.zero; f.T.rotation = Quaternion.Euler(0, f.T.eulerAngles.y, 0); } }
                else f.T.rotation *= Quaternion.Euler(f.W * dt);
                f.T.position = p; _frags[i] = (f.T, v, f.W);
            }
        }

        // ============================================================ 被震荡的人: 头顶转金星
        readonly List<Transform> _stars = new List<Transform>(); static Material _starMatS;
        void Shocked(Sim sim, GuanxingState G, float t)
        {
            int n = 0;
            if (G != null && G.ShockLeft > 0)
                foreach (var A in G.Shocked)
                {
                    if (A == null || A.Dead || A.Gone) continue;
                    var top = U.V(A.Chest) + Vector3.up * 1.15f;
                    for (int k = 0; k < 3; k++)
                    {
                        if (n >= _stars.Count) { if (_starMatS == null) _starMatS = Mats.Glow(new Color(1f, .85f, .35f), 2.6f, false); var g = Prim.Make(PrimitiveType.Sphere, transform, _starMatS, Vector3.zero, Vector3.one * .16f, "shockStar"); _stars.Add(g.transform); }
                        var s = _stars[n++]; if (!s.gameObject.activeSelf) s.gameObject.SetActive(true);
                        float a = t * 5f + k * 2.094f; s.position = top + new Vector3(Mathf.Cos(a) * .45f, .06f * Mathf.Sin(a * 2f), Mathf.Sin(a) * .45f);
                    }
                }
            for (int i = n; i < _stars.Count; i++) if (_stars[i].gameObject.activeSelf) _stars[i].gameObject.SetActive(false);
        }
    }
}
