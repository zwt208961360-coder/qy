"""Character mesh accumulator + exporters.

A character is ONE skinned mesh (one material, one texture atlas) so 12 on screen stay cheap.
 - geometry is accumulated in python lists (Blender coords, Z up, faces -Y)
 - each face has a ROLE (robe/outer/inner/trim/belt/hair/skin/metal/jade/...) -> base colour + material type
 - each vertex has a SHADE multiplier (folds, AO) and bone weights
 - export_qyc() writes the runtime format read by Game/CharModels.cs (Unity coords, already converted)
 - to_blender() builds a real Blender object (for previews and the FBX deliverable)
"""
import math, struct, os
from . import geom as G

WHITE_UV = (0.80, 0.80)          # a pure-white texel in the atlas (top-right quadrant)
MTYPE = {'cloth': 255, 'silk': 230, 'metal': 191, 'jade': 158, 'skin': 128, 'hair': 64, 'glow': 20}


class Builder:
    def __init__(self, name):
        self.name = name
        self.V, self.W, self.S = [], [], []
        self.F, self.FUV, self.FR = [], [], []
        self.roles, self.role_idx = [], {}
        self.bones, self.bone_idx = [], {}
        self.tex_name = name

    # ------------------------------------------------------------------ setup
    def role(self, name, rgb, mtype='cloth', key=None):
        """key: which Look colour may recolour this role at runtime (robe/outer/inner/trim/belt/hair) or None."""
        if name in self.role_idx:
            self.roles[self.role_idx[name]] = (name, tuple(rgb), mtype, key); return
        self.role_idx[name] = len(self.roles); self.roles.append((name, tuple(rgb), mtype, key))

    def bone(self, name, parent, head):
        self.bone_idx[name] = len(self.bones); self.bones.append((name, parent, tuple(head)))

    # ------------------------------------------------------------------ add geometry
    def _w(self, wf, co):
        if wf is None: return {'chest': 1.0}
        if isinstance(wf, str): return {wf: 1.0}
        if isinstance(wf, dict): return dict(wf)
        return wf(co)

    def _s(self, sf, co):
        if sf is None: return 1.0
        if isinstance(sf, (int, float)): return float(sf)
        return sf(co)

    def add_mesh(self, verts, faces, role, uvs=None, weights=None, shade=None):
        """faces: tuples of local indices; role: name or fn(face_index, center)->name;
        uvs: None | list per face of uv tuples | fn(face_index, corner, vertex_index_local)->uv"""
        base = len(self.V)
        for co in verts:
            self.V.append(tuple(co)); self.W.append(self._w(weights, co)); self.S.append(self._s(shade, co))
        for fi, f in enumerate(faces):
            gf = tuple(base + k for k in f); self.F.append(gf)
            if uvs is None: self.FUV.append(tuple(WHITE_UV for _ in f))
            elif callable(uvs): self.FUV.append(tuple(uvs(fi, c, f[c]) for c in range(len(f))))
            else: self.FUV.append(tuple(uvs[fi]))
            r = role
            if callable(role):
                cen = G.mul(sum_pts([verts[k] for k in f]), 1.0 / len(f)); r = role(fi, cen)
            self.FR.append(self.role_idx[r])
        return base

    def add_grid(self, rows, closed=True, role='robe', uv=None, weights=None, shade=None, cap0=False, cap1=False, flip=False):
        """rows: list of rings (lists of points, equal length). uv: fn(i_row, u_frac, v_frac)->uv or None.
        Faces are ordered so the normal points out of a ring sequence going bottom->top with
        rings ordered counter-clockwise seen from above (geom.superellipse order is clockwise => we flip)."""
        R = len(rows); N = len(rows[0])
        verts = [p for row in rows for p in row]
        faces, fuv = [], []
        cols = N if closed else N - 1
        for i in range(R - 1):
            for j in range(cols):
                j2 = (j + 1) % N
                a, b, c, d = i * N + j, i * N + j2, (i + 1) * N + j2, (i + 1) * N + j
                u0, u1 = j / cols, (j + 1) / cols
                v0, v1 = i / (R - 1), (i + 1) / (R - 1)
                if flip: f = (a, b, c, d); fu = ((u0, v0), (u1, v0), (u1, v1), (u0, v1))
                else: f = (a, d, c, b); fu = ((u0, v0), (u0, v1), (u1, v1), (u1, v0))
                faces.append(f)
                fuv.append(tuple(uv(i, uu, vv) if uv else WHITE_UV for (uu, vv) in fu))
        for capi, on in ((0, cap0), (R - 1, cap1)):
            if not on: continue
            ring = rows[capi]; cen = G.mul(sum_pts(ring), 1.0 / N); ci = len(verts); verts.append(cen)
            for j in range(N if closed else N - 1):
                j2 = (j + 1) % N; a, b = capi * N + j, capi * N + j2
                f = (a, b, ci) if (capi == 0) != flip else (b, a, ci)
                faces.append(f); fuv.append((WHITE_UV, WHITE_UV, WHITE_UV) if uv is None else (uv(capi, j / N, capi / (R - 1)),) * 3)
        return self.add_mesh(verts, faces, role, fuv, weights, shade)

    def add_tube(self, path, radius, sides=8, role='robe', weights=None, shade=None, uv=None, cap0=True, cap1=True, squash=(1.0, 1.0), twist_up=None):
        """radius: float or fn(t)->r (or (rx, ry)). squash scales the two frame axes."""
        fr = G.frames(path); rows = []
        if twist_up is not None:
            fr2 = []
            for (t, n, b) in fr:
                n2 = G.norm(G.sub(twist_up, G.mul(t, G.dot(twist_up, t)))); fr2.append((t, n2, G.cross(t, n2)))
            fr = fr2
        n = len(path)
        for i, p in enumerate(path):
            t = i / (n - 1); r = radius(t) if callable(radius) else radius
            rx, ry = (r, r) if not isinstance(r, tuple) else r
            T, Nn, Bn = fr[i]; ring = []
            for j in range(sides):
                a = 2 * math.pi * j / sides
                off = G.add(G.mul(Nn, math.cos(a) * rx * squash[0]), G.mul(Bn, math.sin(a) * ry * squash[1]))
                ring.append(G.add(p, off))
            rows.append(ring)
        return self.add_grid(rows, True, role, uv, weights, shade, cap0, cap1, flip=True)

    def add_ribbon(self, path, side_dirs, widths, role='robe', weights=None, shade=None, uv=None, thick=0.0, curl=0.0):
        """flat strip: path points, side direction per point, width per point (float or fn(t)). Double sided via shader.
        curl bends the strip edges toward the 'normal' to give a rounded cross-section."""
        n = len(path); rows = []
        for i, p in enumerate(path):
            t = i / (n - 1); w = widths(t) if callable(widths) else widths
            sd = side_dirs[i] if isinstance(side_dirs, list) else side_dirs
            T = G.norm(G.sub(path[min(i + 1, n - 1)], path[max(i - 1, 0)]))
            nn = G.norm(G.cross(T, sd))
            row = []
            for k in (-1, -.5, 0, .5, 1):
                q = G.add(p, G.mul(sd, k * w * .5)); q = G.add(q, G.mul(nn, curl * w * (k * k - .3)))
                row.append(q)
            rows.append(row)
        return self.add_grid(rows, False, role, uv, weights, shade, flip=False)

    # ------------------------------------------------------------------ post
    def normals(self):
        acc = [[0.0, 0.0, 0.0] for _ in self.V]
        for f in self.F:
            p0 = self.V[f[0]]
            for k in range(1, len(f) - 1):
                n = G.cross(G.sub(self.V[f[k]], p0), G.sub(self.V[f[k + 1]], p0))
                for idx in (f[0], f[k], f[k + 1]):
                    a = acc[idx]; a[0] += n[0]; a[1] += n[1]; a[2] += n[2]
        return [G.norm(a) for a in acc]

    def tris(self):
        for fi, f in enumerate(self.F):
            uv = self.FUV[fi]
            for k in range(1, len(f) - 1):
                yield fi, (f[0], f[k], f[k + 1]), (uv[0], uv[k], uv[k + 1])

    def tri_count(self): return sum(len(f) - 2 for f in self.F)

    def bake_ao(self, rays=20, dist=0.35, strength=0.75):
        """cheap vertex AO with Blender's BVH (only inside Blender)."""
        try:
            from mathutils.bvhtree import BVHTree
            from mathutils import Vector
        except ImportError:
            return
        tris = [t for _, t, _ in self.tris()]
        bvh = BVHTree.FromPolygons([Vector(p) for p in self.V], tris, all_triangles=True, epsilon=0.0)
        N = self.normals()
        # fixed hemisphere directions (fibonacci)
        dirs = []
        for i in range(rays):
            z = 1 - (i + .5) / rays; r = math.sqrt(max(0, 1 - z * z)); a = i * 2.399963
            dirs.append((math.cos(a) * r, math.sin(a) * r, z))
        for vi, p in enumerate(self.V):
            n = N[vi]
            t = G.norm(G.cross(n, (0, 0, 1) if abs(n[2]) < .9 else (1, 0, 0))); b = G.cross(n, t)
            o = Vector(G.add(p, G.mul(n, 0.004))); hit = 0.0
            for d in dirs:
                w = G.add(G.add(G.mul(t, d[0]), G.mul(b, d[1])), G.mul(n, d[2]))
                loc, nn, idx, dd = bvh.ray_cast(o, Vector(w), dist)
                if loc is not None: hit += (1 - dd / dist) * .7 + .3
            occ = hit / rays
            self.S[vi] *= 1 - strength * occ

    def _vertex_color(self, vi, role_i):
        name, rgb, mtype, key = self.roles[role_i]; s = self.S[vi]
        return (min(1, rgb[0] * s), min(1, rgb[1] * s), min(1, rgb[2] * s), MTYPE.get(mtype, 255) / 255.0)

    # ------------------------------------------------------------------ runtime format
    def export_qyc(self, path):
        """QYC2 little endian:
        magic 'QYC2', str texName, int nBones { str name, int parent, f3 headUnity },
        int nRoles { str name, str key, f3 rgb(sRGB) },
        int nVerts { f3 pos, f3 nrm, f2 uv, f1 shade, u8 role, u8 mtype, u8[4] bone, u8[4] w }, int nIdx { i32 }"""
        N = self.normals()
        verts, idx, key2i = [], [], {}
        for fi, tri, uvs in self.tris():
            role = self.FR[fi]
            out = []
            for c in range(3):
                vi = tri[c]; uv = uvs[c]
                k = (vi, round(uv[0], 5), round(uv[1], 5), role)
                if k not in key2i: key2i[k] = len(verts); verts.append((vi, uv, role))
                out.append(key2i[k])
            idx.extend((out[0], out[2], out[1]))           # handedness flip => reverse winding
        def U(p): return (-p[0], p[2], -p[1])
        b = bytearray(); b += b'QYC2'
        def s(x):
            e = x.encode('utf8'); return struct.pack('<i', len(e)) + e
        b += s(self.tex_name)
        b += struct.pack('<i', len(self.bones))
        for (name, parent, head) in self.bones:
            b += s(name) + struct.pack('<i', self.bone_idx[parent] if parent else -1) + struct.pack('<3f', *U(head))
        b += struct.pack('<i', len(self.roles))
        for (name, rgb, mtype, key) in self.roles:
            b += s(name) + s(key or '') + struct.pack('<3f', *rgb)
        b += struct.pack('<i', len(verts))
        for (vi, uv, role) in verts:
            p = U(self.V[vi]); n = U(N[vi]); w = sorted(self.W[vi].items(), key=lambda kv: -kv[1])[:4]
            tot = sum(x for _, x in w) or 1.0
            bi = [self.bone_idx[k] for k, _ in w] + [0] * (4 - len(w))
            bw = [x / tot for _, x in w] + [0.0] * (4 - len(w))
            q = [int(round(x * 255)) for x in bw]; q[0] += 255 - sum(q)
            mt = MTYPE.get(self.roles[role][2], 255)
            b += struct.pack('<3f3f2ff', p[0], p[1], p[2], n[0], n[1], n[2], uv[0], uv[1], self.S[vi])
            b += struct.pack('<BB4B4B', role, mt, *bi, *q)
        b += struct.pack('<i', len(idx)); b += struct.pack('<%di' % len(idx), *idx)
        os.makedirs(os.path.dirname(path), exist_ok=True)
        with open(path, 'wb') as fh: fh.write(bytes(b))
        return len(verts), len(idx) // 3

    # ------------------------------------------------------------------ OBJ (DCC interchange, Y-up, vertex colours as 'v x y z r g b')
    def export_obj(self, path, tex_png=None):
        N = self.normals(); os.makedirs(os.path.dirname(path), exist_ok=True)
        cols = [[0, 0, 0, 0] for _ in self.V]
        for fi, f in enumerate(self.F):
            for vi in f:
                c = self._vertex_color(vi, self.FR[fi]); a = cols[vi]; a[0] += c[0]; a[1] += c[1]; a[2] += c[2]; a[3] += 1
        name = os.path.splitext(os.path.basename(path))[0]
        with open(path, 'w') as fh:
            fh.write('# Qingyun character %s (Y up, faces +Z after import; Blender: import with forward -Z up Y)\n' % self.name)
            if tex_png:
                fh.write('mtllib %s.mtl\n' % name)
                with open(os.path.splitext(path)[0] + '.mtl', 'w') as m: m.write('newmtl char\nKd 1 1 1\nmap_Kd %s\n' % tex_png)
            for p, c in zip(self.V, cols):
                k = max(1, c[3]); fh.write('v %.5f %.5f %.5f %.4f %.4f %.4f\n' % (p[0], p[2], -p[1], c[0] / k, c[1] / k, c[2] / k))
            for n in N: fh.write('vn %.4f %.4f %.4f\n' % (n[0], n[2], -n[1]))
            uvi = 1
            fh.write('usemtl char\n')
            for fi, f in enumerate(self.F):
                for uv in self.FUV[fi]: fh.write('vt %.5f %.5f\n' % uv)
                fh.write('f ' + ' '.join('%d/%d/%d' % (vi + 1, uvi + k, vi + 1) for k, vi in enumerate(f)) + '\n'); uvi += len(f)

    # ------------------------------------------------------------------ Blender object
    def to_blender(self, image=None, with_armature=False):
        import bpy
        me = bpy.data.meshes.new(self.name)
        me.from_pydata([tuple(p) for p in self.V], [], [tuple(f) for f in self.F]); me.update()
        uvl = me.uv_layers.new(name='UVMap')
        col = me.color_attributes.new(name='Col', type='FLOAT_COLOR', domain='CORNER')
        li = 0
        for fi, poly in enumerate(me.polygons):
            for c, l in enumerate(poly.loop_indices):
                uvl.data[l].uv = self.FUV[fi][c]
                col.data[l].color = self._vertex_color(me.loops[l].vertex_index, self.FR[fi])
        try: me.shade_smooth()
        except Exception:
            me.polygons.foreach_set('use_smooth', [True] * len(me.polygons))
        ob = bpy.data.objects.new(self.name, me); bpy.context.scene.collection.objects.link(ob)
        mat = bpy.data.materials.new(self.name + '_mat'); mat.use_nodes = True
        nt = mat.node_tree; bsdf = nt.nodes.get('Principled BSDF')
        ca = nt.nodes.new('ShaderNodeVertexColor'); ca.layer_name = 'Col'
        mix = nt.nodes.new('ShaderNodeMix'); mix.data_type = 'RGBA'; mix.blend_type = 'MULTIPLY'; mix.inputs['Factor'].default_value = 1.0
        nt.links.new(ca.outputs['Color'], mix.inputs[6])
        if image is not None:
            it = nt.nodes.new('ShaderNodeTexImage'); it.image = image
            nt.links.new(it.outputs['Color'], mix.inputs[7])
        else: mix.inputs[7].default_value = (1, 1, 1, 1)
        nt.links.new(mix.outputs[2], bsdf.inputs['Base Color'])
        bsdf.inputs['Roughness'].default_value = .62
        try: mat.use_backface_culling = False
        except Exception: pass
        ob.data.materials.append(mat)
        if with_armature:
            for vi in range(len(self.V)): pass
            groups = {}
            for (name, parent, head) in self.bones: groups[name] = ob.vertex_groups.new(name=name)
            for vi, w in enumerate(self.W):
                for k, x in w.items():
                    if x > 0: groups[k].add([vi], x, 'REPLACE')
            arm = bpy.data.armatures.new(self.name + '_rig'); ao = bpy.data.objects.new(self.name + '_rig', arm)
            bpy.context.scene.collection.objects.link(ao)
            bpy.context.view_layer.objects.active = ao
            bpy.ops.object.mode_set(mode='EDIT')
            eb = {}
            kids = {}
            for (name, parent, head) in self.bones: kids.setdefault(parent, []).append(head)
            for (name, parent, head) in self.bones:
                bb = arm.edit_bones.new(name); bb.head = head
                ch = kids.get(name)
                tail = ch[0] if ch else G.add(head, (0, 0, .08))
                if G.length(G.sub(tail, head)) < .01: tail = G.add(head, (0, 0, .08))
                bb.tail = tail; eb[name] = bb
                if parent: bb.parent = eb[parent]
            bpy.ops.object.mode_set(mode='OBJECT')
            ob.parent = ao; m = ob.modifiers.new('rig', 'ARMATURE'); m.object = ao
            return ob, ao
        return ob, None


def sum_pts(pts):
    x = y = z = 0.0
    for p in pts: x += p[0]; y += p[1]; z += p[2]
    return (x, y, z)
