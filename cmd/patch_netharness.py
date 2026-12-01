import io
p = 'C:/QingyunUnity/UnityProject/Assets/_Qingyun/Game/AutoShot.cs'
s = io.open(p, encoding='utf8').read()
marker = '                    else if (c == "sense")'
assert marker in s
add = '''                    else if (c == "nethost") { G.OpenNet(); var rt0 = Qingyun.Net.NetBootstrap.Runtime; rt0.Session.StartHost(7777, "测试", Qingyun.Net.NetGameMode.Arena3v3); log += "nethost " + (rt0.Session.Room != null) + " | "; }
                    else if (c == "netai") { var rt1 = Qingyun.Net.NetBootstrap.Runtime; int tm = int.Parse(a[1]), nn = int.Parse(a[2]); for (int i = 0; i < nn; i++) { var cmd = new Qingyun.Net.Wire.RoomCmd(); cmd.Kind = Qingyun.Net.Wire.RoomCmdKind.AddAi; cmd.Seat = (byte)Qingyun.Net.Wire.RoomState.SeatId(tm, i + (tm == 0 ? 1 : 0)); string er; rt1.Session.Room.Apply(rt1.Session.LocalClientId, cmd, out er); if (er != null) log += "ai err " + er + " | "; } }
                    else if (c == "netstart") { var rt2 = Qingyun.Net.NetBootstrap.Runtime; string er2; var ok = rt2.Session.Room.StartCountdown(out er2); log += "countdown " + ok + " " + er2 + " | "; if (ok) { while (rt2.Session.Room.State.Countdown > 0) rt2.Session.Room.TickCountdown(); rt2.Director.HostStartTeamMatch(); } }
                    else if (c == "netcount") { int z = 0, x = 0; foreach (var A in G.Sim.Actors) { if (A.Team == Team.Player) z++; else x++; } log += "actors zheng=" + z + " xie=" + x + " | "; }
'''
s = s.replace(marker, add + marker, 1)
io.open(p, 'w', encoding='utf8', newline='').write(s)
print('ok')
