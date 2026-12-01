import io
p = 'C:/QingyunUnity/UnityProject/Assets/_Qingyun/Game/Views.cs'
s = io.open(p, encoding='utf8').read()

old = 'GameObject _vrm; VrmPose _pose;'
assert old in s
s = s.replace(old, 'GameObject _vrm; readonly List<Renderer> _fpHandSmrs = new List<Renderer>(); VrmPose _pose;', 1)

# 第一人称: 只显示右手(剑指), 其余身体隐藏
old = s[s.index('            bool riding0 = a.MergeT > 0;'):s.index('            MirrorVrm();\n            UpdatePose(cam, hideBody, a);')]
new = '''            bool riding0 = a.MergeT > 0;
            if (_vrm != null)
            {
                bool fp = hideBody && !riding0;      // 第一人称: 隐藏整个身体, 只露出右手(剑指)
                foreach (var r in _bodyRenders) if (r != null) r.enabled = !hideBody && !riding0;
                foreach (var r in _fpHandSmrs) if (r != null) r.enabled = fp;
                if (_vHead != null) _vHead.localScale = _headScale;
            }
            else foreach (var r in _bodyRenders) if (r != null) r.enabled = !hideBody;
'''
s = s.replace(old, new, 1)

# 加载完成: 由蒙皮网格拆出只含右手骨骼权重的「手部网格」
old = '            _vrm = go; _vHead = an.GetBoneTransform(HumanBodyBones.Head);'
assert old in s
s = s.replace(old, '            BuildFpHand(go, an.GetBoneTransform(HumanBodyBones.RightHand));\n' + old, 1)

helper = '''        /// <summary>从 VRM 蒙皮网格里拆出只受右手(含手指)骨骼影响的三角面, 做成独立网格, 第一人称只显示它。</summary>
        void BuildFpHand(GameObject go, Transform hand)
        {
            if (hand == null) return;
            foreach (var smr in go.GetComponentsInChildren<SkinnedMeshRenderer>())
            {
                var src = smr.sharedMesh; if (src == null || src.boneCount == 0) continue;
                var bones = smr.bones; var bw = src.boneWeights; bool[] isHand = new bool[bones.Length];
                for (int i = 0; i < bones.Length; i++) isHand[i] = bones[i] != null && (bones[i] == hand || bones[i].IsChildOf(hand));
                bool[] vh = new bool[bw.Length];
                for (int v = 0; v < bw.Length; v++)
                {
                    float w = 0; var b = bw[v];
                    if (b.boneIndex0 < isHand.Length && isHand[b.boneIndex0]) w += b.weight0; if (b.boneIndex1 < isHand.Length && isHand[b.boneIndex1]) w += b.weight1;
                    if (b.boneIndex2 < isHand.Length && isHand[b.boneIndex2]) w += b.weight2; if (b.boneIndex3 < isHand.Length && isHand[b.boneIndex3]) w += b.weight3;
                    vh[v] = w > .6f;
                }
                var m = new Mesh { name = "fpHand" }; m.indexFormat = src.indexFormat;
                m.vertices = src.vertices; m.normals = src.normals; m.uv = src.uv; m.boneWeights = bw; m.bindposes = src.bindposes; m.subMeshCount = src.subMeshCount;
                int kept = 0;
                for (int sm = 0; sm < src.subMeshCount; sm++)
                {
                    var tris = src.GetTriangles(sm); var keep = new List<int>();
                    for (int t = 0; t + 2 < tris.Length; t += 3) if (vh[tris[t]] && vh[tris[t + 1]] && vh[tris[t + 2]]) { keep.Add(tris[t]); keep.Add(tris[t + 1]); keep.Add(tris[t + 2]); }
                    m.SetTriangles(keep, sm); kept += keep.Count;
                }
                if (kept == 0) { UnityEngine.Object.Destroy(m); continue; }
                m.RecalculateBounds();
                var g2 = new GameObject("fpHand_" + smr.name); g2.transform.SetParent(smr.transform.parent, false);
                g2.transform.localPosition = smr.transform.localPosition; g2.transform.localRotation = smr.transform.localRotation; g2.transform.localScale = smr.transform.localScale;
                var n = g2.AddComponent<SkinnedMeshRenderer>(); n.sharedMesh = m; n.bones = bones; n.rootBone = smr.rootBone; n.sharedMaterials = smr.sharedMaterials; n.updateWhenOffscreen = true; n.enabled = false;
                _fpHandSmrs.Add(n);
            }
        }

'''
s = s.replace('        /// <summary>平时: 右手剑指掐胸前', helper + '        /// <summary>平时: 右手剑指掐胸前', 1)
io.open(p, 'w', encoding='utf8', newline='').write(s)
print('ok')
