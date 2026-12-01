import io, re
p = 'C:/QingyunUnity/NetTests/RoomTests.cs'
s = io.open(p, encoding='utf8').read()

def newid(n):
    n = int(n)
    return (n // 3) * 16 + n % 3     # 旧编号(0-2 正道, 3-5 邪道) -> SeatsPerTeam = 16 之后的座位号

s = re.sub(r'Cmd\(RoomCmdKind\.(\w+), (\d+),', lambda m: 'Cmd(RoomCmdKind.%s, %d,' % (m.group(1), newid(m.group(2))), s)
s = re.sub(r'Seats\[(\d+)\]', lambda m: 'Seats[%d]' % newid(m.group(1)), s)

# 语义变更
old = '            Assert.False(m.OnJoin(7, "己"));                                  // 7th human'
assert old in s
s = s.replace(old, '            Assert.True(m.OnJoin(7, "己"));                                   // 不限人数: 第 7 人也能加入')
old = 'for (int i = 0; i < 6; i++)\n            {\n                Assert.Equal(m.State.Seats[i].Kind'
assert old in s
s = s.replace(old, 'for (int i = 0; i < RoomState.SeatCount; i++)\n            {\n                Assert.Equal(m.State.Seats[i].Kind')
s = s.replace('Assert.True(bytes.Length < 1100, "state bytes " + bytes.Length);', 'Assert.True(bytes.Length < 3000, "state bytes " + bytes.Length);')
io.open(p, 'w', encoding='utf8', newline='').write(s)
print('patched')
