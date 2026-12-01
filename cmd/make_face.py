# -*- coding: utf-8 -*-
"""生成青云角色脸部贴图(画在贴图上, 贴到头部曲面上)。
贴图 v=0 在下, v=1 在上; 与 LP.FacePatch 的 UV 对应。"""
from PIL import Image, ImageDraw, ImageFilter
import os, math

W, H = 1024, 1235           # 与贴片长宽比 .16 : .193 对应
SS = 2                      # 超采样
w, h = W * SS, H * SS

img = Image.new("RGBA", (w, h), (0, 0, 0, 0))
d = ImageDraw.Draw(img, "RGBA")

SKIN = (238, 203, 175)
SKIN_D = (214, 172, 146)
SKIN_L = (247, 218, 194)

def V(v):  # uv 的 v -> 像素 y
    return int((1.0 - v) * h)

# ---------------- 皮肤底色: 纵向渐变 + 边缘微暗
for y in range(h):
    t = y / h
    k = 0.94 + 0.06 * math.sin(math.pi * min(1.0, max(0.0, (t - 0.05) / 0.9)))
    col = (int(SKIN[0] * k), int(SKIN[1] * k), int(SKIN[2] * k), 255)
    d.line([(0, y), (w, y)], fill=col)

# 颧骨/下颌的柔和明暗
shade = Image.new("L", (w, h), 0)
sd = ImageDraw.Draw(shade)
for sgn in (-1, 1):
    sd.ellipse([w / 2 + sgn * 300 * SS - 190 * SS, V(0.42) - 150 * SS,
                w / 2 + sgn * 300 * SS + 190 * SS, V(0.42) + 210 * SS], fill=40)
sd.rectangle([0, V(0.16), w, h], fill=70)
shade = shade.filter(ImageFilter.GaussianBlur(60 * SS))
img = Image.composite(Image.new("RGBA", (w, h), SKIN_D + (255,)), img, shade.point(lambda v: min(255, int(v * 0.55))))
d = ImageDraw.Draw(img, "RGBA")

# ---------------- 眼睛
EYE_U = (0.188, 0.812)
EYE_V = 0.745
EW, EH = 172 * SS, 88 * SS

def eye(cx, cy, flip):
    # 眼白 (杏仁形: 两个圆弧拼出)
    box = [cx - EW / 2, cy - EH / 2, cx + EW / 2, cy + EH / 2]
    d.ellipse(box, fill=(247, 243, 238, 255))
    # 上眼睑阴影
    d.ellipse([box[0] + 2, box[1] - 6 * SS, box[2] - 2, box[3] + EH * 0.30], fill=(226, 214, 205, 255))
    # 虹膜 + 瞳孔
    ir = EH * 0.52
    icx = cx + flip * EW * 0.02
    icy = cy + EH * 0.02
    d.ellipse([icx - ir, icy - ir, icx + ir, icy + ir], fill=(96, 72, 55, 255))
    d.ellipse([icx - ir * .96, icy - ir * .96, icx + ir * .96, icy + ir * .96], outline=(58, 42, 32, 255), width=int(5 * SS))
    pr = ir * 0.44
    d.ellipse([icx - pr, icy - pr, icx + pr, icy + pr], fill=(28, 22, 20, 255))
    # 高光
    hr = ir * 0.26
    d.ellipse([icx - ir * .42 - hr, icy - ir * .46 - hr, icx - ir * .42 + hr, icy - ir * .46 + hr], fill=(255, 255, 255, 235))
    d.ellipse([icx + ir * .34, icy + ir * .34, icx + ir * .34 + hr * .7, icy + ir * .34 + hr * .7], fill=(255, 255, 255, 150))
    # 上睫毛线
    d.arc([box[0] - 3 * SS, box[1] - 10 * SS, box[2] + 3 * SS, box[3] + EH * 0.42],
          start=186, end=354, fill=(38, 28, 24, 255), width=int(11 * SS))
    # 下眼睑
    d.arc([box[0] + 6 * SS, box[1] + EH * 0.22, box[2] - 6 * SS, box[3] + 6 * SS],
          start=8, end=172, fill=(206, 168, 146, 255), width=int(4 * SS))

for i, u in enumerate(EYE_U):
    eye(u * w, V(EYE_V), -1 if i == 0 else 1)

# ---------------- 眉毛
for i, u in enumerate(EYE_U):
    cx = u * w
    by = V(0.836)
    flip = -1 if i == 0 else 1
    pts = []
    for t in (i / 16 for i in range(17)):
        x = cx + (t - 0.5) * 250 * SS * flip * -1
        # 中间略高
        y = by - math.sin(math.pi * t) * 16 * SS + (t - 0.5) * 10 * SS * flip
        pts.append((x, y))
    d.line(pts, fill=(62, 46, 38, 255), width=int(15 * SS), joint="curve")
    for p in pts:
        d.ellipse([p[0] - 7 * SS, p[1] - 7 * SS, p[0] + 7 * SS, p[1] + 7 * SS], fill=(62, 46, 38, 255))

# ---------------- 鼻子 (只画柔和阴影, 立体感靠贴图明暗)
nz = Image.new("L", (w, h), 0)
nd = ImageDraw.Draw(nz)
nd.ellipse([w / 2 - 52 * SS, V(0.735), w / 2 - 22 * SS, V(0.585)], fill=95)
nd.ellipse([w / 2 + 22 * SS, V(0.735), w / 2 + 52 * SS, V(0.585)], fill=95)
nd.ellipse([w / 2 - 44 * SS, V(0.60), w / 2 + 44 * SS, V(0.572)], fill=70)
nz = nz.filter(ImageFilter.GaussianBlur(22 * SS))
img = Image.composite(Image.new("RGBA", (w, h), SKIN_D + (255,)), img, nz)
d = ImageDraw.Draw(img, "RGBA")
# 鼻孔
for sgn in (-1, 1):
    d.ellipse([w / 2 + sgn * 34 * SS - 15 * SS, V(0.588) - 8 * SS,
               w / 2 + sgn * 34 * SS + 15 * SS, V(0.588) + 8 * SS], fill=(150, 106, 92, 255))
# 鼻梁高光
d.ellipse([w / 2 - 13 * SS, V(0.735), w / 2 + 13 * SS, V(0.635)], fill=(250, 225, 205, 90))

# ---------------- 嘴
my = V(0.505)
d.ellipse([w / 2 - 118 * SS, my - 30 * SS, w / 2 + 118 * SS, my + 34 * SS], fill=(206, 128, 120, 255))   # 唇形底
# 上唇
up = [(w / 2 - 112 * SS, my - 4 * SS), (w / 2 - 60 * SS, my - 26 * SS), (w / 2 - 18 * SS, my - 12 * SS),
      (w / 2, my - 18 * SS), (w / 2 + 18 * SS, my - 12 * SS), (w / 2 + 60 * SS, my - 26 * SS),
      (w / 2 + 112 * SS, my - 4 * SS), (w / 2, my + 2 * SS)]
d.polygon(up, fill=(178, 92, 88, 255))
# 下唇
d.ellipse([w / 2 - 96 * SS, my + 2 * SS, w / 2 + 96 * SS, my + 44 * SS], fill=(214, 128, 122, 255))
# 唇缝
d.line([(w / 2 - 104 * SS, my - 2 * SS), (w / 2, my + 4 * SS), (w / 2 + 104 * SS, my - 2 * SS)],
       fill=(112, 58, 56, 255), width=int(7 * SS))
# 嘴角
for sgn in (-1, 1):
    d.ellipse([w / 2 + sgn * 108 * SS - 8 * SS, my - 8 * SS, w / 2 + sgn * 108 * SS + 8 * SS, my + 8 * SS], fill=(132, 74, 70, 255))

# 下唇高光
d.ellipse([w / 2 - 46 * SS, my + 16 * SS, w / 2 + 22 * SS, my + 30 * SS], fill=(236, 168, 158, 110))

img = img.filter(ImageFilter.GaussianBlur(1.2 * SS))

# ---------------- alpha: 圆角羽化, 融进头部的皮肤
mask = Image.new("L", (w, h), 0)
md = ImageDraw.Draw(mask)
pad = 18 * SS
md.rounded_rectangle([pad, pad, w - pad, h - pad], radius=170 * SS, fill=255)
mask = mask.filter(ImageFilter.GaussianBlur(64 * SS))
img.putalpha(mask)

img = img.resize((W, H), Image.LANCZOS)
out = r'E:\wentao\青云\qy-main\UnityProject\Assets\_Qingyun\Resources\Faces\face.png'
os.makedirs(os.path.dirname(out), exist_ok=True)
img.save(out)
print('saved', out, img.size)
