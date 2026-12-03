"""Build Qingyun characters.

  python  Tools/Blender/chars/build.py luchen linshuang      (plain python + numpy: .bytes + atlas + preview)
  blender -b --factory-startup --python Tools/Blender/chars/build.py -- luchen --fbx   (adds AO bake + FBX)
  ... build.py all

Outputs
  UnityProject/Assets/_Qingyun/Models/Characters/Resources/CharModels/<id>.bytes     runtime mesh (QYC2)
  UnityProject/Assets/_Qingyun/Models/Characters/Resources/CharModels/<id>_tex.png   atlas (face/hair/trim)
  UnityProject/Assets/_Qingyun/Models/Characters/<id>.fbx                            (Blender only, for DCC reuse)
  Tools/Blender/chars/out/<id>_*.png                                                 previews
"""
import sys, os, importlib, time
HERE = os.path.dirname(os.path.abspath(__file__))
sys.path.insert(0, HERE)
ROOT = os.path.abspath(os.path.join(HERE, '..', '..', '..'))
UNITY = os.path.join(ROOT, 'UnityProject', 'Assets', '_Qingyun', 'Models', 'Characters')
RES = os.path.join(UNITY, 'Resources', 'CharModels')
OUT = os.path.join(HERE, 'out')

from qy import body, atlas, preview

ALL = ['luchen', 'linshuang', 'disciple_m', 'disciple_f', 'monk', 'wudu', 'fengyu', 'evil_m', 'yanwu', 'puppet', 'elder']


def in_blender():
    try:
        import bpy  # noqa
        return True
    except ImportError:
        return False


def build_one(cid, fbx=False, views=True, ao=True):
    t0 = time.time()
    mod = importlib.import_module('defs.' + cid)
    P = dict(mod.P); P['name'] = cid
    ch = body.Char(P); B = ch.build()
    cv = atlas.Canvas()
    if P.get('kind') != 'puppet':
        f = P.get('face', {})
        cv.paint_face(P['colors'].get('skin', (.94, .8, .7)), P.get('sex', 'm'), f.get('brow', 'sword' if P.get('sex', 'm') == 'm' else 'willow'),
                      f.get('lips'), f.get('age', 0.0), f.get('eye', (.2, .13, .09)), f.get('makeup', 0.0), P.get('hair') == 'bald')
    hc = P['colors'].get('hair', (.13, .13, .15))
    cv.paint_hair(dark=(hc[0] + hc[1] + hc[2]) / 3 < .4); cv.paint_trim(); cv.paint_weave(); cv.paint_tint()
    if P.get('kind') != 'puppet' and P.get('hair') not in ('bald', 'hood'):
        cv.paint_hairline(ch.hairline, hc, P['colors'].get('skin', (.94, .8, .7)))
    os.makedirs(RES, exist_ok=True); os.makedirs(OUT, exist_ok=True)
    if ao and in_blender(): B.bake_ao()
    elif ao: analytic_ao(B)
    cv.save(os.path.join(RES, cid + '_tex.png'))
    nv, nt = B.export_qyc(os.path.join(RES, cid + '.bytes'))
    if P.get('kind') != 'puppet':
        fp = ch.build_fp_arm(); fp.tex_name = cid
        fp.export_qyc(os.path.join(RES, cid + '_fp.bytes'))
        if views: preview.render(fp, cv.img, os.path.join(OUT, cid + '_fp.png'), 70, (400, 400), (0, .15, 0), .5)
    print('[%s] verts=%d tris=%d bones=%d roles=%d  (%.1fs)' % (cid, nv, nt, len(B.bones), len(B.roles), time.time() - t0))
    if views:
        preview.render(B, cv.img, os.path.join(OUT, cid + '_front.png'), 0)
        preview.render(B, cv.img, os.path.join(OUT, cid + '_34.png'), 35)
        preview.render(B, cv.img, os.path.join(OUT, cid + '_back.png'), 180)
        preview.render(B, cv.img, os.path.join(OUT, cid + '_face.png'), 18, (520, 520), (0, 0, ch.head_c[2] - .01), .36)
    if fbx and in_blender(): export_fbx(B, cid)
    if '--obj' in sys.argv: B.export_obj(os.path.join(OUT, 'obj', cid + '.obj'), os.path.join(RES, cid + '_tex.png').replace('\\', '/'))
    return B


def analytic_ao(B):
    """no-Blender fallback: darken by local cavity estimate (inside of sleeves, under the sash, neck)."""
    import math
    for i, p in enumerate(B.V):
        x, y, z = p
        s = 1.0
        s *= 1 - .12 * max(0.0, 1 - abs(z - 1.0) / .04) if z < 1.0 else 1.0   # under the sash
        B.S[i] *= s


def export_fbx(B, cid):
    import bpy
    bpy.ops.wm.read_factory_settings(use_empty=True)
    img = None
    p = os.path.join(RES, cid + '_tex.png')
    if os.path.exists(p): img = bpy.data.images.load(p)
    ob, arm = B.to_blender(img, with_armature=True)
    for o in bpy.context.scene.objects: o.select_set(o in (ob, arm))
    bpy.ops.export_scene.fbx(filepath=os.path.join(UNITY, cid + '.fbx'), use_selection=True, add_leaf_bones=False,
                             apply_unit_scale=True, bake_space_transform=True, axis_forward='-Z', axis_up='Y',
                             mesh_smooth_type='FACE', path_mode='STRIP', bake_anim=False)


if __name__ == '__main__':
    argv = sys.argv[sys.argv.index('--') + 1:] if '--' in sys.argv else sys.argv[1:]
    fbx = '--fbx' in argv; noview = '--noview' in argv
    names = [a for a in argv if not a.startswith('--')]
    if not names or names == ['all']: names = ALL
    for n in names: build_one(n, fbx, not noview)
