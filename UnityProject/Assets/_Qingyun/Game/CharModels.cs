using System.Collections.Generic;
using System.IO;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// Blender 管线生成的精致人物(Tools/Blender/chars): 读 Resources/CharModels/&lt;id&gt;.bytes(QYC2) + &lt;id&gt;_tex.png,
    /// 建一个蒙皮网格(一材质一贴图, 13 根骨), 骨骼由 ActorView 原有的程序化枢轴(腿/臂摆动、出招抬臂)驱动。
    /// 找不到资源或 Enabled=false 时 ActorView 照旧用 LP.Humanoid / VRM(回退路径)。
    /// </summary>
    public static class CharModels
    {
        public static bool Enabled = true;

        public class Data
        {
            public string Tex; public string[] Bones; public int[] Parent; public Vector3[] BonePos;
            public string[] RoleName, RoleKey; public Color[] RoleRgb;
            public Vector3[] P, N; public Vector2[] UV; public float[] Shade; public byte[] Role, MType; public BoneWeight[] BW; public int[] Idx;
            public int Bone(string n) { for (int i = 0; i < Bones.Length; i++) if (Bones[i] == n) return i; return -1; }
        }

        /// <summary>按 Look 换色(门派弟子/联机按门派): 只改 key 为 robe/trim/belt/hair/outer 的部位, 其余(皮肤/玉/内衫)保持原设计。</summary>
        public class Palette { public Color? Robe, Trim, Belt, Hair, Outer; public string Key; }

        static readonly Dictionary<string, Data> _data = new Dictionary<string, Data>();
        static readonly Dictionary<string, Mesh> _mesh = new Dictionary<string, Mesh>();
        static readonly Dictionary<string, Texture2D> _tex = new Dictionary<string, Texture2D>();
        static Shader _sh; static bool _shTried;

        public static Data Get(string id)
        {
            Data d; if (_data.TryGetValue(id, out d)) return d;
            d = null;
            var ta = Resources.Load<TextAsset>("CharModels/" + id);
            if (ta != null) { try { d = Parse(ta.bytes); } catch (System.Exception e) { Debug.LogWarning("[CharModels] " + id + ": " + e.Message); d = null; } }
            _data[id] = d; return d;
        }

        static Data Parse(byte[] b)
        {
            var r = new BinaryReader(new MemoryStream(b));
            if (new string(r.ReadChars(4)) != "QYC2") throw new System.Exception("bad magic");
            System.Func<string> S = () => { int n = r.ReadInt32(); return System.Text.Encoding.UTF8.GetString(r.ReadBytes(n)); };
            var d = new Data(); d.Tex = S();
            int nb = r.ReadInt32(); d.Bones = new string[nb]; d.Parent = new int[nb]; d.BonePos = new Vector3[nb];
            for (int i = 0; i < nb; i++) { d.Bones[i] = S(); d.Parent[i] = r.ReadInt32(); d.BonePos[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); }
            int nr = r.ReadInt32(); d.RoleName = new string[nr]; d.RoleKey = new string[nr]; d.RoleRgb = new Color[nr];
            for (int i = 0; i < nr; i++) { d.RoleName[i] = S(); d.RoleKey[i] = S(); d.RoleRgb[i] = new Color(r.ReadSingle(), r.ReadSingle(), r.ReadSingle(), 1); }
            int nv = r.ReadInt32();
            d.P = new Vector3[nv]; d.N = new Vector3[nv]; d.UV = new Vector2[nv]; d.Shade = new float[nv]; d.Role = new byte[nv]; d.MType = new byte[nv]; d.BW = new BoneWeight[nv];
            for (int i = 0; i < nv; i++)
            {
                d.P[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle()); d.N[i] = new Vector3(r.ReadSingle(), r.ReadSingle(), r.ReadSingle());
                d.UV[i] = new Vector2(r.ReadSingle(), r.ReadSingle()); d.Shade[i] = r.ReadSingle(); d.Role[i] = r.ReadByte(); d.MType[i] = r.ReadByte();
                byte b0 = r.ReadByte(), b1 = r.ReadByte(), b2 = r.ReadByte(), b3 = r.ReadByte();
                byte w0 = r.ReadByte(), w1 = r.ReadByte(), w2 = r.ReadByte(), w3 = r.ReadByte();
                d.BW[i] = new BoneWeight { boneIndex0 = b0, boneIndex1 = b1, boneIndex2 = b2, boneIndex3 = b3, weight0 = w0 / 255f, weight1 = w1 / 255f, weight2 = w2 / 255f, weight3 = w3 / 255f };
            }
            int ni = r.ReadInt32(); d.Idx = new int[ni]; for (int i = 0; i < ni; i++) d.Idx[i] = r.ReadInt32();
            return d;
        }

        public static Mesh MeshFor(string id, Palette pal)
        {
            string key = id + "|" + (pal != null ? pal.Key : "");
            Mesh m; if (_mesh.TryGetValue(key, out m) && m != null) return m;
            var d = Get(id); if (d == null) return null;
            var roleC = new Color[d.RoleRgb.Length];
            for (int i = 0; i < roleC.Length; i++)
            {
                Color c = d.RoleRgb[i]; string k = d.RoleKey[i];
                if (pal != null)
                {
                    if (k == "robe" && pal.Robe.HasValue) c = pal.Robe.Value; else if (k == "trim" && pal.Trim.HasValue) c = pal.Trim.Value;
                    else if (k == "belt" && pal.Belt.HasValue) c = pal.Belt.Value; else if (k == "hair" && pal.Hair.HasValue) c = pal.Hair.Value;
                    else if (k == "outer" && pal.Outer.HasValue) c = pal.Outer.Value;
                }
                roleC[i] = c;
            }
            int nv = d.P.Length; var cols = new Color[nv];
            for (int i = 0; i < nv; i++)
            {
                var c = roleC[d.Role[i]] * d.Shade[i]; c.a = 1;
                c = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1).linear; c.a = d.MType[i] / 255f; cols[i] = c;
            }
            m = new Mesh { name = "char_" + id };
            if (nv > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = d.P; m.normals = d.N; m.uv = d.UV; m.colors = cols; m.boneWeights = d.BW; m.triangles = d.Idx;
            var bp = new Matrix4x4[d.Bones.Length]; for (int i = 0; i < bp.Length; i++) bp[i] = Matrix4x4.Translate(-d.BonePos[i]);
            m.bindposes = bp; m.RecalculateBounds(); m.UploadMeshData(true);
            _mesh[key] = m; return m;
        }

        /// <summary>顶点色(同 MeshFor: 部位色 × 明暗, alpha = 材质类型), 供拼网格(子网格 / 凡人群众)复用。</summary>
        public static Color[] VertexColors(Data d, Palette pal)
        {
            var roleC = new Color[d.RoleRgb.Length];
            for (int i = 0; i < roleC.Length; i++)
            {
                Color c = d.RoleRgb[i]; string k = d.RoleKey[i];
                if (pal != null)
                {
                    if (k == "robe" && pal.Robe.HasValue) c = pal.Robe.Value; else if (k == "trim" && pal.Trim.HasValue) c = pal.Trim.Value;
                    else if (k == "belt" && pal.Belt.HasValue) c = pal.Belt.Value; else if (k == "hair" && pal.Hair.HasValue) c = pal.Hair.Value;
                    else if (k == "outer" && pal.Outer.HasValue) c = pal.Outer.Value;
                }
                roleC[i] = c;
            }
            var cols = new Color[d.P.Length];
            for (int i = 0; i < cols.Length; i++)
            {
                var c = roleC[d.Role[i]] * d.Shade[i];
                c = new Color(Mathf.Clamp01(c.r), Mathf.Clamp01(c.g), Mathf.Clamp01(c.b), 1).linear; c.a = d.MType[i] / 255f; cols[i] = c;
            }
            return cols;
        }

        /// <summary>只含「权重主要落在 bones 上」的三角面的蒙皮子网格(与 MeshFor 同骨骼顺序/绑定姿势), 例如第一人称时单独显示的前臂。</summary>
        public static Mesh SubMesh(string id, Palette pal, string[] bones, float minW)
        {
            var d = Get(id); if (d == null) return null;
            var on = new bool[d.Bones.Length]; foreach (var n in bones) { int k = d.Bone(n); if (k >= 0) on[k] = true; }
            var keep = new List<int>();
            System.Func<int, bool> V = v => { var b = d.BW[v]; float w = 0; if (on[b.boneIndex0]) w += b.weight0; if (on[b.boneIndex1]) w += b.weight1; if (on[b.boneIndex2]) w += b.weight2; if (on[b.boneIndex3]) w += b.weight3; return w >= minW; };
            for (int t = 0; t + 2 < d.Idx.Length; t += 3) if (V(d.Idx[t]) && V(d.Idx[t + 1]) && V(d.Idx[t + 2])) { keep.Add(d.Idx[t]); keep.Add(d.Idx[t + 1]); keep.Add(d.Idx[t + 2]); }
            if (keep.Count == 0) return null;
            var m = new Mesh { name = "char_" + id + "_sub" };
            if (d.P.Length > 65000) m.indexFormat = UnityEngine.Rendering.IndexFormat.UInt32;
            m.vertices = d.P; m.normals = d.N; m.uv = d.UV; m.colors = VertexColors(d, pal); m.boneWeights = d.BW; m.SetTriangles(keep, 0);
            var bp = new Matrix4x4[d.Bones.Length]; for (int i = 0; i < bp.Length; i++) bp[i] = Matrix4x4.Translate(-d.BonePos[i]);
            m.bindposes = bp; m.RecalculateBounds(); m.UploadMeshData(true);
            return m;
        }

        public static Material NewMaterial(string id)
        {
            if (!_shTried) { _shTried = true; _sh = Shader.Find("Qingyun/Char"); }
            if (_sh == null) return null;
            var d = Get(id); Texture2D t = null;
            if (d != null && !_tex.TryGetValue(d.Tex, out t)) { t = Resources.Load<Texture2D>("CharModels/" + d.Tex + "_tex"); _tex[d.Tex] = t; }
            var m = new Material(_sh) { name = "char_" + id };
            if (t != null) m.SetTexture("_MainTex", t);
            return m;
        }

        // ------------------------------------------------------------------ 选人
        static Color Calm(int rgb, float sat = .55f, float val = .92f)
        {
            var c = U.Col(rgb); float h, s, v; Color.RGBToHSV(c, out h, out s, out v);
            return Color.HSVToRGB(h, s * sat, Mathf.Clamp01(v * val));      // 收敛饱和度: 国漫写实的克制配色
        }
        /// <summary>深色发的贴图把顶点色当"高光色"再压暗(build.py paint_hair dark), 所以 Look 里的深发色要提亮约 2.4 倍。</summary>
        static Color HairTone(Color c)
        {
            float l = (c.r + c.g + c.b) / 3f; if (l >= .4f) return c;
            return new Color(Mathf.Clamp01(c.r * 2.4f + .03f), Mathf.Clamp01(c.g * 2.4f + .03f), Mathf.Clamp01(c.b * 2.4f + .04f), 1);
        }
        public static Palette PaletteOf(Look L)
        {
            var p = new Palette { Robe = Calm(L.Robe), Trim = Calm(L.Trim, .45f, .95f), Hair = L.Hair != 0 ? (Color?)HairTone(U.Col(L.Hair)) : null };
            if (L.Belt != 0) p.Belt = Calm(L.Belt, .6f, .85f);
            if (L.Outer != 0) p.Outer = Calm(L.Outer);
            p.Key = L.Robe + "_" + L.Trim + "_" + L.Hair + "_" + L.Belt + "_" + L.Outer;
            return p;
        }

        /// <summary>actor → 模型 id; recolor=true 表示按 Look 换色。null = 不换(用旧画法)。</summary>
        public static string PickId(Actor a, Look L, out bool recolor)
        {
            recolor = false;
            if (a.DecoyOf != null) a = a.DecoyOf;      // 匿众纱影子: 与本人同一个模型
            if (a.Kind == "blood_bird" || a.Kind == Sim.PhantomKind) return null;
            string sid; if (SiegeLooks.TryModel(a, out sid, out recolor)) return sid;      // 邪道第五章 皇城(SiegeLooks.cs)
            switch (a.Tag)
            {
                case "mohan": return "wudu";
                case "hansong": case "linchuan": case "qinyue": recolor = true; return "disciple_m";
                case "suzhi": case "bailu": recolor = true; return "disciple_f";
                case "mingdeng": return "monk";
                case "lin": return "linshuang";
                case "yanwu": return "yanwu";
                case "guishou": recolor = true; return "wudu";
                case "xueying": recolor = true; return "evil_m";
                case "zhaoling": recolor = true; return "disciple_m";
                case "puppet": return "puppet";
                case "blood_crow": return null;
                case "longhu": case "fl_shield": case "fl_thunder": case "fl_general": case "fl_heaven": recolor = true; return "disciple_m";      // 符箓两派与兵马(Sim.Fulu.cs): 借弟子模型换色
                case "mingyue": recolor = true; return "evil_m";
                case "fl_bone": case "fl_shade": recolor = true; return "puppet";
            }
            string sect = a.Sect;
            if (!string.IsNullOrEmpty(sect) && (a.Kind == "player" || a.Kind == "fighter"))
            {
                if (sect == "xindeng") return "monk";
                if (sect == "wudu") return "wudu";
                if (sect == "fengyu") return "fengyu";
                if (a.Kind == "player") return "luchen";
                recolor = true; return L.Female ? "disciple_f" : "disciple_m";
            }
            switch (a.Kind)
            {
                case "player": return "luchen";
                case "lin": return "linshuang";
                case "junior": recolor = true; return "disciple_m";
                case "zhaoling": recolor = true; return "disciple_m";
                case "puppet": return "puppet";
                case "yanwu": return "yanwu";
                case "xueying": case "town_raider": recolor = true; return "evil_m";
                case "guishou": recolor = true; return "wudu";
                case "mingdeng": return "monk";
            }
            if (L.HairStyle == "bald") return "monk";
            recolor = true;
            if (L.Beard || L.Elder) return "elder";
            if (a.Team == Team.Player || !a.Evil) return L.Female ? "disciple_f" : "disciple_m";
            return "evil_m";
        }
    }
}
