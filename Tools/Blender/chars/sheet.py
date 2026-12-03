"""Contact sheet of several characters (3/4 view on top row, back view below): python sheet.py luchen linshuang ... [--yaw 35]"""
import sys, os, importlib
HERE = os.path.dirname(os.path.abspath(__file__)); sys.path.insert(0, HERE)
import numpy as np
from qy import body, atlas, preview
import build

args = [a for a in sys.argv[1:] if not a.startswith('--')] or build.ALL
cols = []
for cid in args:
    mod = importlib.import_module('defs.' + cid); P = dict(mod.P); P['name'] = cid
    B = body.Char(P).build(); cv = atlas.Canvas()
    if P.get('kind') != 'puppet':
        f = P.get('face', {})
        cv.paint_face(P['colors'].get('skin', (.94, .8, .7)), P.get('sex', 'm'), f.get('brow', 'sword' if P.get('sex', 'm') == 'm' else 'willow'), f.get('lips'), f.get('age', 0.0), f.get('eye', (.2, .13, .09)), f.get('makeup', 0.0), P.get('hair') == 'bald')
    cv.paint_hair(); cv.paint_trim(); cv.paint_weave()
    a = preview.render(B, cv.img, None, 35, (300, 440))
    b = preview.render(B, cv.img, None, 200, (300, 440))
    cols.append(np.vstack([a, b]))
preview.write_png(os.path.join(HERE, 'out', 'sheet.png'), np.hstack(cols))
print('sheet ok', len(cols))
