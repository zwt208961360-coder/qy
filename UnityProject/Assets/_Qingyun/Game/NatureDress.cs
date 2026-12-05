using System;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Rendering;
using K = Qingyun.Game.BuildKit;
using N = Qingyun.Game.NatureKit;

namespace Qingyun.Game
{
    /// <summary>
    /// 各关地面 / 山换装(Docs/BUILD_KIT.md「各关地面 / 山换装清单」)的公用部分: 锁龙涧(RescueScene.BuildNature)那套做法收成几个函数。
    /// 地形网格 = 种类 23 溪谷地表(平处土草、陡处自动转崖壁) + 路 / 滩(N.AddRoad / AddBeach); 石头 = 种类 22 / 24; 草 / 树冠 / 飘落叶 = NatureKit 实例化。
    /// 只换外观: 高度一律取各关原来的高度函数(与碰撞同源), 碰撞 / 站位 / 玩法数据一个不动。全部在 web 空间(z 取反进 Unity)。
    /// 用法: var fx = Begin(root, 种子); 路 / 滩; Terrain(...); Props(...) 摆石头树; Grass(...); 最后 EnvPolish.Apply 里调 Light(...) 设天光(QYSurf / NatFx 的全局量)。
    /// </summary>
    public static class NatureDress
    {
        /// <summary>每帧: 推时间 / 风、画实例; 销毁时释放缓冲与材质, 只有当前占着全局量的才清路 / 滩 / 烘焙图(N.Owner)。</summary>
        [DefaultExecutionOrder(5000)]
        public class Fx : MonoBehaviour
        {
            public readonly List<N.Inst> Insts = new List<N.Inst>(); public readonly List<UnityEngine.Object> Objs = new List<UnityEngine.Object>(); public N.Grid G; public string Tag = "";
            /// <summary>AutoShot「dressfx off|on」: 关掉草 / 树冠 / 落叶(测帧时间对照用)。</summary>
            public static bool Skip;
            void Awake() { N.Owner = this; }
            void LateUpdate()
            {
                if (NatureScene.On) return;
                if (N.Owner == this) N.PushGlobals(Time.time); if (Skip) return;
                foreach (var I in Insts) I?.Draw();
            }
            void OnDestroy()
            {
                foreach (var I in Insts) I?.Dispose(); Insts.Clear();
                foreach (var o in Objs) if (o != null) Destroy(o);
                if (N.Owner == this) { N.Owner = null; N.Clear(); N.WindA = N.DefaultWind; }
            }
        }

        /// <summary>开始一关的换装: 清掉上一关留下的路 / 滩 / 水石, 挂驱动。wind = (风向 x, 风向 z, 基础风速, 阵风追加)。</summary>
        public static Fx Begin(Transform root, int seed, string tag, Vector4? wind = null)
        {
            N.ResetMR(seed); N.Road.Clear(); N.RoadW.Clear(); N.Beach.Clear(); N.Rocks.Clear(); N.FallA0 = N.FallA1 = new Vector4(0, 0, 1, 0);
            var w = wind ?? new Vector4(.8f, .6f, 1.6f, 4.5f); N.SetWind(w.x, w.y, w.z, w.w);
            var fx = root.gameObject.AddComponent<Fx>(); fx.Tag = tag; N.Clear(); N.ApplyRoads(); N.ApplyRocks(); return fx;
        }

        // ---------------- 材质 ----------------
        public static Material Mat(Fx fx, string name, int kind, int hex, float bump = 1.5f, float bx = 1.2f, float by = .4f)
        {
            var m = K.SurfMat("dress_" + fx.Tag + "_" + name, new K.MatDef(kind, hex, bx, by, bump)); fx.Objs.Add(m); return m;
        }
        /// <summary>地形用的溪谷地表(种类 23) + 近水 / 积叶(QY_WET)。</summary>
        public static Material Ground(Fx fx, string name = "ground", int hex = 0x625c53, float bump = 1.3f, float pebble = 0, float litter = 0)
        {
            var m = Mat(fx, name, 23, hex, bump); return pebble > 0 || litter > 0 ? NatureScene.Wet(m, pebble: pebble, litter: litter) : m;
        }

        // ---------------- 地形网格 ----------------
        /// <summary>
        /// 一块地形(web 空间): 中心 (cx, cz), x 向宽 w、z 向深 d, 每格 cell 米, 高 hT(x, z)。keep(x, z) = false 的格子不出三角(给原有的台面 / 建筑让地方)。
        /// 法线按高度函数的差分算(比网格面法线稳, 与锁龙涧 K.Normals 同效果)。
        /// </summary>
        public static MeshRenderer Terrain(Fx fx, Transform parent, string name, float cx, float cz, float w, float d, float cell, Func<float, float, float> hT, Material m, Func<float, float, bool> keep = null, bool shadow = false)
        {
            int nx = Mathf.Max(1, Mathf.CeilToInt(w / cell)), nz = Mathf.Max(1, Mathf.CeilToInt(d / cell)); float x0 = cx - w / 2, z0 = cz - d / 2, sx = w / nx, sz = d / nz;
            var v = new Vector3[(nx + 1) * (nz + 1)]; var nr = new Vector3[v.Length]; var uv = new Vector2[v.Length];
            for (int j = 0; j <= nz; j++) for (int i = 0; i <= nx; i++)
                {
                    float x = x0 + i * sx, z = z0 + j * sz, y = hT(x, z); int k = j * (nx + 1) + i;
                    v[k] = new Vector3(x, y, -z); uv[k] = new Vector2(x, z);
                    float e = Mathf.Max(.5f, cell * .5f), gx = (hT(x + e, z) - hT(x - e, z)) / (2 * e), gz = (hT(x, z + e) - hT(x, z - e)) / (2 * e);
                    nr[k] = new Vector3(-gx, 1, gz).normalized;      // web 法线 (-gx, 1, -gz) → Unity z 取反
                }
            var t = new List<int>(nx * nz * 6);
            for (int j = 0; j < nz; j++) for (int i = 0; i < nx; i++)
                {
                    if (keep != null && !keep(x0 + (i + .5f) * sx, z0 + (j + .5f) * sz)) continue;
                    int a = j * (nx + 1) + i, b = a + nx + 1;      // b = web z 增大一行 = Unity z 减小一行
                    t.Add(a); t.Add(a + 1); t.Add(b); t.Add(a + 1); t.Add(b + 1); t.Add(b);
                }
            var mesh = new Mesh { name = "dress_" + name, indexFormat = IndexFormat.UInt32 }; mesh.vertices = v; mesh.normals = nr; mesh.uv = uv; mesh.SetTriangles(t, 0); mesh.RecalculateBounds(); fx.Objs.Add(mesh);
            var go = new GameObject(name); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = mesh;
            var r = go.AddComponent<MeshRenderer>(); r.sharedMaterial = m; r.shadowCastingMode = shadow ? ShadowCastingMode.On : ShadowCastingMode.Off; r.receiveShadows = true;
            r.lightProbeUsage = LightProbeUsage.Off; r.reflectionProbeUsage = ReflectionProbeUsage.Off; return r;
        }

        // ---------------- 石头 / 树(BuildKit 网格 + 实例化树冠) ----------------
        public sealed class Kit
        {
            public readonly N.LeafSet LG = new N.LeafSet(), LM = new N.LeafSet(), LP = new N.LeafSet();
            /// <summary>一块石头: 圆球按噪声捏出棱角(同锁龙涧)。mk = 材质键: crag(崖石 22) / boulder(大河石 24) / stone(碎石 24)。</summary>
            public void Rock(float x, float y, float z, float r, float sq, string mk = "stone")
            {
                var g = K.Ball(1, 18, 13, false); float sd = K.Rnd() * 50;
                for (int i = 0; i < g.V.Count; i++) { var v = g.V[i]; float f = .7f + .6f * (float)K.Fbm2(v.x * 1.3 + sd + v.y, v.z * 1.3 + v.y * .7 + sd); g.V[i] = new Vector3(v.x * f * r, v.y * f * r * sq, v.z * f * r); }
                K.Normals(g); K.Put(mk, g, x, y, z, K.Rnd() * 6);
            }
            /// <summary>坡上的石头: 按脚下一圈最低处沉下去, 下坡一侧不悬空。</summary>
            public void RockOnSlope(Func<float, float, float> hT, float x, float z, float r, float sq, string mk, float sink = .25f)
            {
                float lo = hT(x, z); for (int k = 0; k < 8; k++) { float a = k * .785f; lo = Mathf.Min(lo, hT(x + Mathf.Cos(a) * r * .9f, z + Mathf.Sin(a) * r * .9f)); }
                Rock(x, lo - r * sq * sink, z, r, sq, mk);
            }
            public void Pine(float x, float y, float z, float H, float dens = 1.15f) { N.Pine(x, y, z, H, LP, dens); }
            public void Ginkgo(float x, float y, float z, float H) { N.Tree("ginkgo", x, y, z, H, LG); }
            public void Maple(float x, float y, float z, float H) { N.Tree("maple", x, y, z, H, LM); }
        }
        public static readonly Vector3 GinkgoA = new Vector3(.72f, .48f, .05f), GinkgoB = new Vector3(.62f, .56f, .1f), GinkgoC = new Vector3(.34f, .4f, .08f);
        public static readonly Vector3 MapleA = new Vector3(.5f, .07f, .025f), MapleB = new Vector3(.68f, .26f, .04f), MapleC = new Vector3(.42f, .2f, .04f);

        /// <summary>
        /// 摆石头与树: body 里调 kit.Rock / Pine / Maple / Ginkgo, 之后合并成网格(每种材质一个)并建树冠实例。
        /// leafFall: 有枫 / 银杏时加飘落叶(要先 Bake, 飘落叶从烘焙图里的树冠下出发)。返回 kit(树冠的叶团 Blobs 给 Bake 用)。
        /// </summary>
        public static Kit Props(Fx fx, Transform parent, int seed, Action<Kit> body, int cragHex = 0x6a655c, int stoneHex = 0x86807a, bool canopyShadow = true)
        {
            K.Begin(seed); var kit = new Kit(); body(kit);
            var meshes = K.End("dress_" + fx.Tag + "_", out int nv);
            var M = new Dictionary<string, Material>
            {
                ["crag"] = Mat(fx, "crag", 22, cragHex, 2.2f), ["boulder"] = NatureScene.Wet(Mat(fx, "boulder", 24, 0x77716a, 2.2f)), ["stone"] = NatureScene.Wet(Mat(fx, "stone", 24, stoneHex, 2f)),
                ["barkG"] = Mat(fx, "barkG", 0, 0x5a5146), ["barkM"] = Mat(fx, "barkM", 0, 0x3d2f26), ["barkP"] = Mat(fx, "barkP", 0, 0x4a3a2e),
            };
            foreach (var kv in meshes)
            {
                var go = new GameObject(kv.Key); go.transform.SetParent(parent, false); go.AddComponent<MeshFilter>().sharedMesh = kv.Value; fx.Objs.Add(kv.Value);
                string key = kv.Key;      // K.End 的键是 Put 时的材质键(前缀只进网格名)
                var mr = go.AddComponent<MeshRenderer>(); mr.sharedMaterial = M.TryGetValue(key, out var mm) ? mm : M["stone"];
                mr.shadowCastingMode = key == "crag" ? ShadowCastingMode.Off : ShadowCastingMode.On; mr.lightProbeUsage = LightProbeUsage.Off; mr.reflectionProbeUsage = ReflectionProbeUsage.Off;
            }
            if (kit.LG.Base.Count > 0) fx.Insts.Add(N.MakeCanopy(kit.LG, N.GinkgoGeo(), GinkgoA, GinkgoB, GinkgoC));
            if (kit.LM.Base.Count > 0) fx.Insts.Add(N.MakeCanopy(kit.LM, N.MapleGeo(), MapleA, MapleB, MapleC));
            // 松针簇的投影最贵(级联阴影里每片都要再画一遍): 夜景关掉(canopyShadow = false)
            if (kit.LP.Base.Count > 0) { var c = N.MakeCanopy(kit.LP, N.PineGeo(), new Vector3(.035f, .07f, .03f), new Vector3(.06f, .1f, .04f), new Vector3(.09f, .1f, .045f), canopyShadow); c.Mat.SetFloat("_Rough", .92f); fx.Insts.Add(c); }
            Debug.Log("[Dress " + fx.Tag + "] props verts=" + nv + " leaves G/M/P=" + kit.LG.Base.Count / 4 + "/" + kit.LM.Base.Count / 4 + "/" + kit.LP.Base.Count / 4);
            return kit;
        }
        /// <summary>烘焙图(飘落叶的出发高度、积叶、水面反射都查它)。有溪就传 paths。</summary>
        public static void Bake(Fx fx, Kit kit, float cx, float cz, float size, int n, Func<float, float, float> hT, List<N.Path> paths = null)
        {
            foreach (var b in kit.LG.Blobs) b.col = new Vector3(.5f, .36f, .06f); foreach (var b in kit.LM.Blobs) b.col = new Vector3(.36f, .09f, .035f);
            var blobs = new List<N.Blob>(kit.LG.Blobs); blobs.AddRange(kit.LM.Blobs);
            fx.G = N.Bake(cx, cz, size, n, hT, paths ?? new List<N.Path>(), null, blobs, (x, z, h, sl) => sl > .9f ? new Vector3(.2f, .19f, .17f) : new Vector3(.1f, .14f, .05f));
            fx.Objs.Add(fx.G.A); fx.Objs.Add(fx.G.B);
        }
        /// <summary>飘落叶(GPU, 跟着镜头的盒子): 有枫 / 银杏且已 Bake 才有意义。</summary>
        public static void LeafFall(Fx fx, Kit kit, int n = 3000)
        {
            if (kit.LG.Base.Count > 0) fx.Insts.Add(N.MakeLeafFall(N.GinkgoGeo(), n, .15f, new Vector2(40, 14), GinkgoA, GinkgoB, GinkgoC));
            if (kit.LM.Base.Count > 0) fx.Insts.Add(N.MakeLeafFall(N.MapleGeo(), n, .19f, new Vector2(40, 11), MapleA, MapleB, MapleC));
        }

        // ---------------- 草 ----------------
        /// <summary>
        /// 草: 在 web 空间矩形 (x0, z0)–(x1, z1) 里成丛成片(N.GrassTufts)。ok(x, z) 额外的排除(台面、建筑、站位); 坡陡(法线 y &lt; minNy)、在路 / 滩上的自动不种。
        /// </summary>
        public static N.Inst Grass(Fx fx, int blades, float x0, float z0, float x1, float z1, Func<float, float, float> hT, Func<float, float, bool> ok = null, float minNy = .8f, float patchScale = .05f, float patchCut = .42f,
            Vector2? h = null, Vector3? root = null, Vector3? tip = null)
        {
            var pts = N.GrassTufts(blades, () => new Vector2(Mathf.Lerp(x0, x1, N.MR()), Mathf.Lerp(z0, z1, N.MR())), (x, z) =>
            {
                if (ok != null && !ok(x, z)) return false;
                if (N.Road.Count > 0 && N.RoadDist(x, z) < .4f) return false; if (N.Beach.Count > 0 && N.BeachDist(x, z) < .2f) return false;
                float gx = hT(x + .7f, z) - hT(x - .7f, z), gz = hT(x, z + .7f) - hT(x, z - .7f); return 1 / Mathf.Sqrt(1 + (gx * gx + gz * gz) / 1.96f) >= minNy;
            }, hT, patchScale, patchCut);
            var I = N.MakeGrass(pts, h, null, root, tip); fx.Insts.Add(I);
            if (pts.Count >= 3) Debug.Log("[Dress " + fx.Tag + "] grass=" + pts.Count / 3 + " first=(" + pts[0].ToString("F1") + ", " + pts[1].ToString("F1") + ", " + pts[2].ToString("F1") + ")");
            return I;
        }

        // ---------------- 天光(QYSurf / NatFx 的全局量) ----------------
        /// <summary>
        /// 旧画法的夜景关卡(天空 / 雾走引擎与 QYSky)里, 新地表要的全局量: 月光方向与颜色、半球环境光、雾(与引擎雾同色)、天色。
        /// _QYAtmo 保持 0(旧着色器不进氛围路径, 画面其余部分不变)。sunU = Unity 空间里指向光源的方向。
        /// </summary>
        public static void Light(Vector3 sunU, Color sun, Color ambSky, Color ambGnd, Color fog, float density, Color skyTop, Color skyHor, float fogFalloff = .02f, float fogMax = .9f)
        {
            MeadowKit.ApplyDay(new MeadowKit.Day
            {
                Sun = sunU, SunCol = sun, CloudShade = 0, AmbSky = ambSky, AmbGnd = ambGnd, Fog = fog, Density = density, Scatter = fog * 1.3f, ScatterPow = 6f,
                FogBase = 0f, FogFalloff = fogFalloff, GroundFog = 0f, FogMax = fogMax, SkyTop = skyTop, SkyHor = skyHor, Cloud = 0, CloudCol = fog, CloudLit = fog,
                WindDir = new Vector2(N.WindA.x, N.WindA.y), Wind = .6f, Gust = .3f,
            });
        }
    }
}
