import io
A = 'C:/QingyunUnity/UnityProject/Assets/_Qingyun/'
def rd(p): return io.open(A + p, encoding='utf8').read()
def wr(p, s): io.open(A + p, 'w', encoding='utf8', newline='').write(s)
def rep(s, old, new, cnt=1):
    assert old in s, old[:100]
    return s.replace(old, new, cnt)

s = rd('Core/Ai/AiBrain.cs')
# 结阵: 变量与起雾
s = rep(s, '            if (linHunt && A.Loadout.Blink && T2 != null)', '''            // —— 邪道弟子: 正面战场人多时起雾, 聚在雾里结阵抵抗 ——
            Mist fm = null; bool bigFight = false;
            if (A.Evil)
            {
                int living = 0; for (int i = 0; i < w.Actors.Count; i++) { var o = w.Actors[i]; if (!o.Dead && !o.Gone) living++; }
                bigFight = living >= 6;
                var ms = w.Mists; for (int i = 0; i < ms.Length; i++) { var m0 = ms[i]; if (m0.On && m0.Live && m0.Team == A.Team && A.Chest.DistanceSq(m0.C) < 45f * 45f) { fm = m0; break; } }
                if (bigFight && fm == null && A.Loadout.Mist && w.CanMistCast(A) && A.MistCd <= 0 && A.Ling > A.MaxLing * .3f && !bloodReserve)
                {
                    Vec3 sum = A.Chest; int cnt = 1;
                    for (int i = 0; i < w.Actors.Count; i++) { var o = w.Actors[i]; if (o != A && !o.Dead && !o.Gone && o.Team == A.Team && o.Chest.DistanceSq(A.Chest) < 24f * 24f) { sum = sum + o.Chest; cnt++; } }
                    if (act.CastMist(A, sum / cnt)) fr.Mist = true;
                }
            }
            if (linHunt && A.Loadout.Blink && T2 != null)''')
# 结阵走位: 向雾内站位聚拢
s = rep(s, '            if (mv.LengthSq > 1) mv = mv.Normalized();\n            A.Mv = mv; fr.Move = mv;', '''            if (A.Evil && bigFight && fm != null && !brawl && ai.Tactic != 2 && ai.Tactic != 3)
            {
                float ang = (A.Id * 2.39996323f) % (MathF.PI * 2), rr = MathF.Max(3f, fm.R * .5f);
                Vec3 slot = new Vec3(fm.C.X + MathF.Cos(ang) * rr - A.Pos.X, 0, fm.C.Z + MathF.Sin(ang) * rr - A.Pos.Z);
                float sl = slot.Length; if (sl > 2.2f) mv = slot.Normalized() * (sl > 9f ? 1f : .6f); else mv = new Vec3(-ad0.Z * ai.Strafe, 0, ad0.X * ai.Strafe) * .25f;
                if (A.Fly) mv.Y = MathUtil.Clamp((fm.C.Y - A.Pos.Y) * .4f, -.6f, .6f);
            }
            if (mv.LengthSq > 1) mv = mv.Normalized();
            A.Mv = mv; fr.Move = mv;''')
# ad0: 朝目标的单位水平向量(给结阵时的微小游走用)
s = rep(s, '            Vec3 mv = Vec3.Zero;\n            if (T2 != null)\n            {', '            Vec3 mv = Vec3.Zero; Vec3 ad0 = new Vec3(0, 0, 1);\n            if (T2 != null)\n            {\n                ad0 = new Vec3(T2.Pos.X - A.Pos.X, 0, T2.Pos.Z - A.Pos.Z); if (ad0.LengthSq > 1e-6f) ad0 = ad0.Normalized(); else ad0 = new Vec3(0, 0, 1);')
wr('Core/Ai/AiBrain.cs', s)

# ================= 邪道主打破雾
s = rd('Core/Sim/Sim.Flow.cs')
s = s.replace('WaveP = 0, BeamP = .55f, DefP = 1, Prefer = "lin", MistUse = true }', 'WaveP = 0, BeamP = .9f, DefP = 1, Prefer = "lin", MistUse = true }')
s = s.replace('WaveP = 0, BeamP = .7f, DefP = .7f, Prefer = "player" }', 'WaveP = 0, BeamP = .9f, DefP = .7f, Prefer = "player" }')
# 破雾掌 正邪通用: 林霜也会
s = rep(s, 'var full = new Loadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true, Mist = true };', 'var full = new Loadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true, Mist = true, Palm = true, Pofog = 2 };      // 破雾掌: 青云为对抗雾都所创, 多年交战正邪都已习得')
wr('Core/Sim/Sim.Flow.cs', s)
s = rd('Core/Room/RoomConfig.cs')
s = s.replace('BeamP = s.Loadout.Pofog > 0 ? .55f : 0, PalmP = s.Loadout.Palm ? .5f : 0', 'BeamP = s.Loadout.Pofog > 0 ? (spec.Evil ? .9f : .55f) : 0, PalmP = s.Loadout.Palm ? .5f : 0')
wr('Core/Room/RoomConfig.cs', s)
s = rd('Game/NetBridge.cs')
s = s.replace('BeamP = cl.Pofog > 0 ? .4f : 0', 'BeamP = cl.Pofog > 0 ? (p.Team == 1 ? .9f : .4f) : 0')
wr('Game/NetBridge.cs', s)
# 破雾掌不再限制每队人数
s = rd('Net/Pure/RoomRules.cs')
s = rep(s, 'public static int MaxPalmPerTeam = 1;       // 0 = unlimited', 'public static int MaxPalmPerTeam = 0;       // 0 = 不限: 破雾掌是正邪通用功法(青云为对抗雾都所创, 多年交战双方皆已习得)')
wr('Net/Pure/RoomRules.cs', s)
print('ok')
