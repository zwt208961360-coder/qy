# -*- coding: utf-8 -*-
import io
p = r'E:\wentao\青云\qy-main\UnityProject\Assets\_Qingyun\Game\Lowpoly.cs'
s = io.open(p, encoding='utf-8-sig').read()

# ---------- 1) 脸贴片网格 ----------
anchor = '        /// <summary>程序化右手'
assert anchor in s
mesh_code = '''        /// <summary>贴着头部曲面的贴片, 坐标是 headRig 局部坐标(下巴 y0 -> 额头 y1), UV 的 v 由下到上。</summary>
        public static Mesh FaceCurve(float halfW, float y0, float y1, float zScale)
        {
            const int nx = 12, ny = 16;
            var verts = new List<Vector3>(); var uvs = new List<Vector2>(); var cols = new List<Color>(); var tris = new List<int>();
            float yc = (y0 + y1) * .5f, ry = (y1 - y0) * .56f, rx = halfW * 1.2f;
            for (int j = 0; j <= ny; j++)
            {
                for (int i = 0; i <= nx; i++)
                {
                    float u = i / (float)nx, v = j / (float)ny;
                    float x = (u * 2f - 1f) * halfW;
                    float y = Mathf.Lerp(y0, y1, v);
                    float k = 1f - (x / rx) * (x / rx) - ((y - yc) / ry) * ((y - yc) / ry);
                    float z = zScale * Mathf.Sqrt(Mathf.Clamp(k, .16f, 1f));
                    verts.Add(new Vector3(x, y, z)); uvs.Add(new Vector2(u, v)); cols.Add(Color.white);
                }
            }
            for (int j = 0; j < ny; j++)
                for (int i = 0; i < nx; i++)
                {
                    int a = j * (nx + 1) + i, b = a + 1, c = a + nx + 1, dd = c + 1;
                    tris.Add(a); tris.Add(c); tris.Add(b); tris.Add(b); tris.Add(c); tris.Add(dd);
                }
            var m = new Mesh { name = "facePanel" };
            m.SetVertices(verts); m.SetUVs(0, uvs); m.SetColors(cols); m.SetTriangles(tris, 0);
            m.RecalculateNormals(); m.RecalculateBounds();
            return m;
        }

'''
s = s.replace(anchor, mesh_code + anchor, 1)

# ---------- 2) 用贴图替代几何五官 ----------
i0 = s.index('                var eyeC = new Color(.95f, .93f, .91f);')
i1 = s.index('            Part("noseBridge", headRig,')
new_block = '''                Part("ear" + s, headRig, Lathe(new List<Ring> { new Ring(.012f, 1.605f, skin), new Ring(.028f, 1.648f, skin), new Ring(.03f, 1.672f, skin), new Ring(.012f, 1.7f, skin) }, 10), mat, new Vector3(.112f * s, 0, -.004f), null, new Vector3(.85f, 1f, .62f));
            }
'''
s = s[:i0] + new_block + s[i1:]

# 去掉之前那套 3D 鼻子/嘴唇/下巴条, 换成贴片
i0 = s.index('            Part("noseBridge", headRig,')
i1 = s.index('            // ---------------- 头发: 发罩 + 刘海 + 发髻 + 发簪')
face_panel = '''            // 脸: 用脸贴图贴在头部曲面上(几何五官做不出人味, 改成贴图)
            var faceTex = Resources.Load<Texture2D>("Faces/face");
            Part("chin", headRig, Ball(skin, 10, 5), mat, new Vector3(0, 0.042f, .081f), null, new Vector3(.03f, .018f, .022f));
            if (faceTex != null)
            {
                var fm = Mats.Toon(Color.white, 0f, null, .35f);
                fm.SetTexture("_MainTex", faceTex);
                fm.SetColor("_BaseColor", Color.white);
                fm.SetFloat("_Flat", 0f);
                fm.SetFloat("_Dim", 1f);
                fm.SetFloat("_RimAmt", .25f);
                fm.SetFloat("_SrcBlend", 5f); fm.SetFloat("_DstBlend", 10f); fm.SetFloat("_ZWrite", 0f);
                fm.renderQueue = 3000;
                Part("facePanel", headRig, FaceCurve(.076f, .02f, .2f, .113f), fm, Vector3.zero);
            }

'''
s = s[:i0] + face_panel + s[i1:]
io.open(p, 'w', encoding='utf-8').write(s)
print('face panel wired')
