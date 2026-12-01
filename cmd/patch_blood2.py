import io
A = 'C:/QingyunUnity/UnityProject/Assets/_Qingyun/'
def rd(p): return io.open(A + p, encoding='utf8').read()
def wr(p, s): io.open(A + p, 'w', encoding='utf8', newline='').write(s)
def rep(s, old, new, cnt=1):
    assert old in s, old[:90]
    return s.replace(old, new, cnt)

s = rd('Core/Sim/Interfaces.cs')
s = rep(s, 'public bool Sword, Wave, Palm, Beam, Blink, Mist, Melee, CtlStart, QiChannel, CloudCast, LockOn, LockOff;', 'public bool Sword, Wave, Palm, Beam, Blink, Mist, Melee, CtlStart, QiChannel, CloudCast, LockOn, LockOff, Blood;')
s = rep(s, 'public bool AnyAction => Sword ||', 'public bool AnyAction => Blood || Sword ||')
wr('Core/Sim/Interfaces.cs', s)

# 邪道 AI 阵容全带汲血(雾都成名绝技)
s = rd('Core/Sim/Sim.Flow.cs')
s = rep(s, 'var evilFull = new Loadout { Swords = 3, Guard = true, Jade = false, Qi = true, Blink = true, Wave = true, Mist = true };', 'var evilFull = new Loadout { Swords = 3, Guard = true, Jade = false, Qi = true, Blink = true, Wave = true, Mist = true, Blood = true };')
s = rep(s, 'Loadout = new Loadout { Swords = 0, Orb = 2, Pofog = 2, Guard = true, Jade = false, Qi = true, Blink = true, Wave = false, Mist = false },', 'Loadout = new Loadout { Swords = 0, Orb = 2, Pofog = 2, Guard = true, Jade = false, Qi = true, Blink = true, Wave = false, Mist = false, Blood = true },')
s = rep(s, 'Loadout = new Loadout { Swords = 0, Orb = 2, Palm = true, Guard = false, Jade = false, Qi = true, Blink = false, Wave = false, Mist = false },', 'Loadout = new Loadout { Swords = 0, Orb = 2, Palm = true, Guard = false, Jade = false, Qi = true, Blink = false, Wave = false, Mist = false, Blood = true },')
wr('Core/Sim/Sim.Flow.cs', s)

# 玩家按键 4
s = rd('Core/Sim/Sim.Player.cs')
wr('Core/Sim/Sim.Player.cs', s)

# ---- Net: Loadout / 编解码 / 规则
s = rd('Net/Pure/RoomTypes.cs')
s = rep(s, 'public bool Wave, Mist, Pofog, Palm;   // 剑气 / 聚云 / 破雾 / 破雾掌', 'public bool Wave, Mist, Pofog, Palm;   // 剑气 / 聚云 / 破雾 / 破雾掌\n        public bool Blood;              // 汲血(邪修专属)')
s = rep(s, 'Wave = o.Wave; Mist = o.Mist; Pofog = o.Pofog; Palm = o.Palm;', 'Wave = o.Wave; Mist = o.Mist; Pofog = o.Pofog; Palm = o.Palm; Blood = o.Blood;')
s = rep(s, 'if (Wave != o.Wave || Mist != o.Mist || Pofog != o.Pofog || Palm != o.Palm) return false;', 'if (Wave != o.Wave || Mist != o.Mist || Pofog != o.Pofog || Palm != o.Palm || Blood != o.Blood) return false;')
s = rep(s, 'public int SpellCount { get { return (Wave ? 1 : 0) + (Mist ? 1 : 0) + (Pofog ? 1 : 0) + (Palm ? 1 : 0); } }', 'public int SpellCount { get { return (Wave ? 1 : 0) + (Mist ? 1 : 0) + (Pofog ? 1 : 0) + (Palm ? 1 : 0) + (Blood ? 1 : 0); } }')
wr('Net/Pure/RoomTypes.cs', s)

s = rd('Net/Pure/RoomCodec.cs')
s = rep(s, 'public const byte Version = 2;', 'public const byte Version = 3;')
s = rep(s, '            w.WriteByte((byte)f);\n            int n = l.Gongfa.Count;', '            w.WriteByte((byte)f);\n            w.WriteByte((byte)(l.Blood ? 1 : 0));\n            int n = l.Gongfa.Count;')
s = rep(s, '            int n = r.ReadByte();\n            if (n > 8) throw new FormatException("gongfa count");', '            l.Blood = (r.ReadByte() & 1) != 0;\n            int n = r.ReadByte();\n            if (n > 8) throw new FormatException("gongfa count");')
wr('Net/Pure/RoomCodec.cs', s)

s = rd('Net/Pure/LoadoutDto.cs')
s = rep(s, 'd.wave = l.Wave; d.mist = l.Mist; d.pofog = l.Pofog; d.palm = l.Palm;', 'd.wave = l.Wave; d.mist = l.Mist; d.pofog = l.Pofog; d.palm = l.Palm; d.blood = l.Blood;')
s = rep(s, 'l.Wave = wave; l.Mist = mist; l.Pofog = pofog; l.Palm = palm;', 'l.Wave = wave; l.Mist = mist; l.Pofog = pofog; l.Palm = palm; l.Blood = blood;')
s = rep(s, 'public int realm = 1, stage = 2, swords = 3, orbs;', 'public bool blood;\n        public int realm = 1, stage = 2, swords = 3, orbs;')
wr('Net/Pure/LoadoutDto.cs', s)

s = rd('Net/Pure/RoomRules.cs')
s = rep(s, 'new ItemDef("palm", "破雾掌", SlotKind.Spell, 2)', 'new ItemDef("palm", "破雾掌", SlotKind.Spell, 2),\n            new ItemDef("blood", "汲血", SlotKind.Spell, 1)')
s = rep(s, '            CheckItem(l, "palm", l.Palm, errors);', '            CheckItem(l, "palm", l.Palm, errors);\n            CheckItem(l, "blood", l.Blood, errors);')
s = rep(s, '            if (l.Palm && Catalog.Item("palm").MinRealm > l.Realm) l.Palm = false;', '            if (l.Palm && Catalog.Item("palm").MinRealm > l.Realm) l.Palm = false;\n            if (l.Blood && Catalog.Item("blood").MinRealm > l.Realm) l.Blood = false;')
s = rep(s, '            if (l.Palm) c.Add("破雾掌");', '            if (l.Palm) c.Add("破雾掌");\n            if (l.Blood) c.Add("汲血");')
wr('Net/Pure/RoomRules.cs', s)

s = rd('Net/Pure/RoomModel.cs')
s = rep(s, '            int team = RoomState.TeamOf(seatId);\n            if (l.Palm && RoomRules.MaxPalmPerTeam', '            int team = RoomState.TeamOf(seatId);\n            if (l.Blood && team != TeamId.Xie) { err = "汲血是邪修(邪道)专属神通"; return false; }\n            if (l.Palm && RoomRules.MaxPalmPerTeam')
wr('Net/Pure/RoomModel.cs', s)

# 预设: 邪道默认带汲血
s = rd('Net/Pure/RoomRules.cs')
i = s.index('if (team == TeamId.Xie)')
j = s.index('l.Blink = true; l.Pofog = true; l.Mist = true;', i)
s = s[:j] + 'l.Blink = true; l.Pofog = true; l.Mist = true; l.Blood = true;' + s[j + len('l.Blink = true; l.Pofog = true; l.Mist = true;'):]
wr('Net/Pure/RoomRules.cs', s)

# 动作类型 + 网络桥
s = rd('Net/Pure/WireTypes.cs')
s = rep(s, '        CloudCast = 10\n', '        CloudCast = 10,\n        Blood = 11\n')
wr('Net/Pure/WireTypes.cs', s)
s = rd('Game/NetBridge.cs')
s = rep(s, 'Wave = L.Wave, Mist = L.Mist, Pofog = L.Pofog ? 2 : 0, Palm = L.Palm };', 'Wave = L.Wave, Mist = L.Mist, Pofog = L.Pofog ? 2 : 0, Palm = L.Palm, Blood = L.Blood };')
s = rep(s, '                case ActionKind.Wave: if (!ctl) sim.KeyWave(A); break;', '                case ActionKind.Wave: if (!ctl) sim.KeyWave(A); break;\n                case ActionKind.Blood: if (!ctl) sim.KeyBlood(A); break;')
s = rep(s, 'case "sword": ev.Kind = (byte)ActionKind.Sword; break; case "wave":', 'case "blood": ev.Kind = (byte)ActionKind.Blood; break; case "sword": ev.Kind = (byte)ActionKind.Sword; break; case "wave":')
wr('Game/NetBridge.cs', s)

# 玩家按键 + HUD 栏
s = rd('Game/Control.cs')
s = rep(s, '            if (Pressed(Key.Digit1) && !ctl) Do("spell1", () => Sim.KeyCastSpell(P, false));', '            if (Pressed(Key.Digit1) && !ctl) Do("spell1", () => Sim.KeyCastSpell(P, false));\n            if (Pressed(Key.Digit4) && !ctl) Do("blood", () => Sim.KeyBlood(P));')
wr('Game/Control.cs', s)
s = rd('Game/Hud.cs')
s = rep(s, '            slots.Add(new Slot { Key = "3", Name = "转真气"', '            if (L.Blood) slots.Add(new Slot { Key = "4", Name = "汲血", Has = true, Active = P.BloodT > 0, Cd = P.BloodT > 0 ? 0 : P.BloodCd, CdMax = Sim.BloodCooldown, Dur = P.BloodT > 0 ? P.BloodT / Sim.BloodDuration : 1, Sub = "26" });\n            slots.Add(new Slot { Key = "3", Name = "转真气"')
wr('Game/Hud.cs', s)

# 房间 UI: 邪道座位显示汲血开关
s = rd('Net/RoomView.cs')
s = rep(s, '            changed |= ToggleItem("palm", ref l.Palm, effRealm);', '            changed |= ToggleItem("palm", ref l.Palm, effRealm);\n            if (team == TeamId.Xie) changed |= ToggleItem("blood", ref l.Blood, effRealm);      // 汲血: 邪修专属')
wr('Net/RoomView.cs', s)
print('ok')
