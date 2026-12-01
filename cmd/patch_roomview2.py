import io
p = 'C:/QingyunUnity/UnityProject/Assets/_Qingyun/Net/RoomView.cs'
s = io.open(p, encoding='utf8').read()

# 地图/开关/选项: 一改就生效(原先要滚到最底点「应用房间设置」, 很容易漏, 表现为「选了废城进去还是云海」)
old = '''            if (map != o.Map) { o.Map = (byte)map; changed = true; }'''
assert old in s
s = s.replace(old, '''            if (map != o.Map) { o.Map = (byte)map; changed = true; applyNow = true; }''')
for a, b in [
    ('if (aif != o.AiFill) { o.AiFill = aif; changed = true; }', 'if (aif != o.AiFill) { o.AiFill = aif; changed = true; applyNow = true; }'),
    ('if (rp != o.RespawnOn) { o.RespawnOn = rp; changed = true; }', 'if (rp != o.RespawnOn) { o.RespawnOn = rp; changed = true; applyNow = true; }'),
    ('if (ff != o.FriendlyFire) { o.FriendlyFire = ff; changed = true; }', 'if (ff != o.FriendlyFire) { o.FriendlyFire = ff; changed = true; applyNow = true; }'),
    ('if (sl != (o.SenseLimit == 1)) { o.SenseLimit = (byte)(sl ? 1 : 0); changed = true; }', 'if (sl != (o.SenseLimit == 1)) { o.SenseLimit = (byte)(sl ? 1 : 0); changed = true; applyNow = true; }'),
    ('if (fs != o.FriendlySpawn) { o.FriendlySpawn = fs; changed = true; }', 'if (fs != o.FriendlySpawn) { o.FriendlySpawn = fs; changed = true; applyNow = true; }'),
]:
    assert a in s, a
    s = s.replace(a, b)
# 滑条/文本: 松开鼠标时生效
old = '''            if (changed) _optDirty = true;
            GUI.enabled = true;
            if (applyNow && host && lobby)'''
assert old in s
s = s.replace(old, '''            if (changed) _optDirty = true;
            GUI.enabled = true;
            if (_optDirty && host && lobby && Event.current.type == EventType.MouseUp) applyNow = true;      // 滑条/房间名: 松开鼠标即生效
            if (applyNow && host && lobby)''')
io.open(p, 'w', encoding='utf8', newline='').write(s)
print('ok')
