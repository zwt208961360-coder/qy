import io
p = 'C:/QingyunUnity/UnityProject/Assets/_Qingyun/Game/Views.cs'
s = io.open(p, encoding='utf8').read()

# 字段
old = 'GameObject _vrm; Transform _vArmL, _vArmR, _vLegL, _vLegR;'
assert old in s
s = s.replace(old, 'GameObject _vrm; VrmPose _pose; Transform _vHead; Vector3 _headScale = Vector3.one; float _poseW; Transform _vArmL, _vArmR, _vLegL, _vLegR;', 1)

# 加载完成后: 建立 IK
old = '            _vrm = go;\n'
assert old in s
s = s.replace(old, '''            _vrm = go; _vHead = an.GetBoneTransform(HumanBodyBones.Head); if (_vHead != null) _headScale = _vHead.localScale;
            _pose = go.AddComponent<VrmPose>();
            if (VrmPose.Setup(_pose.R, an, HumanBodyBones.RightUpperArm, HumanBodyBones.RightLowerArm, HumanBodyBones.RightHand) == null) _pose.R = null; else { VrmPose.SetupFingers(_pose.R, an, true); _pose.R.CurlK = 1f; }
            if (VrmPose.Setup(_pose.L, an, HumanBodyBones.LeftUpperArm, HumanBodyBones.LeftLowerArm, HumanBodyBones.LeftHand) == null) _pose.L = null;
''', 1)

# 随身剑: VRM 平时拄在身前(剑尖着地, 左手握柄)
old = '''                else
                {
                    _sword.transform.position = Root.transform.TransformPoint(new Vector3(.34f, .83f, .04f));
                    _sword.transform.rotation = Root.transform.rotation * Quaternion.Euler(66f, 0f, -28f);
                    _sword.transform.localScale = Vector3.one * .48f;
                }'''
assert old in s
s = s.replace(old, '''                else if (_pose != null)
                {
                    // 拄剑: 剑尖朝下立在身体左前方, 柄端约及腰腹, 左手握柄
                    _sword.transform.position = Root.transform.TransformPoint(new Vector3(-.27f, .90f, .34f));
                    _sword.transform.rotation = Root.transform.rotation * Quaternion.Euler(93f, 0f, 0f);
                    _sword.transform.localScale = Vector3.one * .62f;
                }
                else
                {
                    _sword.transform.position = Root.transform.TransformPoint(new Vector3(.34f, .83f, .04f));
                    _sword.transform.rotation = Root.transform.rotation * Quaternion.Euler(66f, 0f, -28f);
                    _sword.transform.localScale = Vector3.one * .48f;
                }''', 1)

# 第一人称 / 平时姿势: 驱动 IK; 隐藏身体逻辑对 VRM 改为只隐头
old = '            foreach (var r in _bodyRenders) if (r != null) r.enabled = !hideBody;\n            MirrorVrm();\n'
assert old in s
s = s.replace(old, '''            bool riding0 = a.MergeT > 0;
            if (_vrm != null) { bool fullHide = riding0 || a.Dead && false; foreach (var r in _bodyRenders) if (r != null) r.enabled = !fullHide; if (_vHead != null) _vHead.localScale = (hideBody && !riding0) ? Vector3.zero : _headScale; }
            else foreach (var r in _bodyRenders) if (r != null) r.enabled = !hideBody;
            MirrorVrm();
            UpdatePose(cam, hideBody, a);
''', 1)

helper = '''        /// <summary>平时: 右手剑指掐胸前、左手拄剑; 出招/举盾/御剑/合体时放开由原动画接管。第一人称: 头部隐藏, 手臂用模型自己的手。</summary>
        void UpdatePose(Camera cam, bool firstPerson, Actor a)
        {
            if (_pose == null) return;
            bool idle = !a.Dead && a.CastT <= 0 && !a.ShieldUp && a.SlashT <= 0 && a.CtlW == null && a.MergeT <= 0 && a.Bind <= 0 && a.Loadout.Guard;
            _poseW = Mathf.MoveTowards(_poseW, idle ? 1f : 0f, Time.deltaTime * 6f);
            var rt = Root.transform;
            if (_pose.R != null)
            {
                _pose.R.Weight = _poseW;
                if (firstPerson && cam != null) { _pose.R.Target = cam.transform.TransformPoint(new Vector3(.09f, -.2f, .46f)); _pose.R.Pole = cam.transform.TransformPoint(new Vector3(.4f, -.6f, .1f)); }
                else { _pose.R.Target = rt.TransformPoint(new Vector3(.06f, 1.19f, .2f)); _pose.R.Pole = rt.TransformPoint(new Vector3(.42f, .95f, .05f)); }
                _pose.R.Roll = 0f;
            }
            if (_pose.L != null)
            {
                _pose.L.Weight = _poseW;
                _pose.L.Target = _sword != null ? _sword.transform.TransformPoint(new Vector3(0, 0, -.10f)) : rt.TransformPoint(new Vector3(-.27f, .92f, .34f));
                _pose.L.Pole = rt.TransformPoint(new Vector3(-.5f, .85f, -.1f));
            }
        }

'''
s = s.replace('        /// <summary>加载 VRM 并替换程序低模身体; 失败则保留低模。</summary>', helper + '        /// <summary>加载 VRM 并替换程序低模身体; 失败则保留低模。</summary>', 1)

# 第一人称: 有 VRM 时不再显示 LP 手
old = '_fpHands.SetActive(visible || riding); _fpPose.SetActive(visible && !riding); _rideSword.SetActive(riding);'
assert old in s
s = s.replace(old, '_fpHands.SetActive((visible && _vrm == null) || riding); _fpPose.SetActive(visible && !riding && _vrm == null); _rideSword.SetActive(riding);')
io.open(p, 'w', encoding='utf8', newline='').write(s)
print('ok')
