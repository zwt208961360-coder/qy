# -*- coding: utf-8 -*-
import io, re
p = r'E:\wentao\青云\qy-main\UnityProject\Assets\_Qingyun\Game\Lowpoly.cs'
s = io.open(p, encoding='utf-8-sig').read()

old = """                    float k = 1f - (x / rx) * (x / rx) - ((y - yc) / ry) * ((y - yc) / ry);
                    float z = zScale * Mathf.Sqrt(Mathf.Clamp(k, .16f, 1f));"""
new = """                    float ty = (y - .1775f) / .1725f;
                    float hz = zScale * Mathf.Sqrt(Mathf.Max(.06f, 1f - ty * ty));
                    float xr = Mathf.Max(.02f, hz * .92f);
                    float z = (hz + .005f) * Mathf.Sqrt(Mathf.Max(.10f, 1f - (x / xr) * (x / xr)));"""
assert old in s
s = s.replace(old, new, 1)

old2 = 'Part("facePanel", headRig, FaceCurve(.076f, .02f, .2f, .113f), fm, Vector3.zero);'
new2 = 'Part("facePanel", headRig, FaceCurve(.078f, .012f, .205f, .112f), fm, Vector3.zero);'
assert old2 in s
s = s.replace(old2, new2, 1)

old3 = """                fm.SetFloat("_RimAmt", .25f);"""
new3 = """                fm.SetFloat("_RimAmt", .25f);
                fm.SetColor("_ShadeColor", new Color(.86f, .80f, .78f, 1f));
                fm.SetFloat("_Dim", 1.08f);"""
assert old3 in s
s = s.replace(old3, new3, 1)

io.open(p, 'w', encoding='utf-8').write(s)
print('face panel fixed')
