import io
A = 'C:/QingyunUnity/UnityProject/Assets/_Qingyun/'
def rd(p): return io.open(A + p, encoding='utf8').read()
def wr(p, s): io.open(A + p, 'w', encoding='utf8', newline='').write(s)
def rep(s, old, new, cnt=1):
    assert old in s, old[:100]
    return s.replace(old, new, cnt)

# ================= 1) 雾气不再屏蔽神识
s = rd('Core/Sim/Sim.Defense.cs')
s = rep(s, '                    if (m.Tier > A.Realm) A.Dis = true;\n', '')
s = rep(s, 'if (obs.Dis || (tgt.InMist != null && tgt.InMist.Tier > obs.Realm)) return false;', 'if (obs.Dis) return false;      // 雾气不再屏蔽神识(只看距离/神识是否开启)')
s = rep(s, 'public bool BlindTo(Actor obs, Weapon w) => obs.Dis || HigherMistAt(w.Pos, obs.Realm) || HigherMistAt(w.Owner.Chest, obs.Realm);', 'public bool BlindTo(Actor obs, Weapon w) => obs.Dis;')
# 2) 化雾: 雾都心法者在己方云里: 减伤 + 回血
s = rep(s, 'var A = Actors[i]; A.InMist = null; A.Dis = false; A.Mslow = false; A.Mheal = false; if (n == 0) continue;', 'var A = Actors[i]; A.InMist = null; A.Dis = false; A.Mslow = false; A.Mheal = false; A.MFog = false; if (n == 0) continue;')
s = rep(s, 'if (m.Wd) { if (m.Team != A.Team) A.Mslow = true; else if (m.Owner == A) A.Mheal = true; }', 'if (m.Wd && m.Team != A.Team) A.Mslow = true;\n                    if (m.Team == A.Team && GongfaLv(A, "wudu") > 0) { A.MFog = true; A.Mheal = true; }      // 化雾: 雾都心法者身处己方云里 → 伤害减免 + 回血')
wr('Core/Sim/Sim.Defense.cs', s)
s = rd('Core/Sim/Model.cs')
s = rep(s, 'public bool CloudBroken, WantLand, Mslow, Mheal, Evil, LowBark, Phase2;', 'public bool CloudBroken, WantLand, Mslow, Mheal, MFog, Evil, LowBark, Phase2;      // MFog: 化雾(雾都心法者在己方云里)')
wr('Core/Sim/Model.cs', s)
s = rd('Core/Sim/Sim.Movement.cs')
s = rep(s, 'A.Hp = MathF.Min(A.MaxHp, A.Hp + A.MaxHp * .01f * dt);      // 雾都心法·控水: 自己的云里每秒回 1% 气血', 'A.Hp = MathF.Min(A.MaxHp, A.Hp + A.MaxHp * .02f * dt);      // 化雾: 己方云里每秒回 2% 气血')
wr('Core/Sim/Sim.Movement.cs', s)
s = rd('Core/Sim/Sim.Combat.cs')
s = rep(s, '            if (B.Invuln > 0 || B.Dead || (B.IsPlayer && T.God)) return false;\n            B.QiHitT = Time;', '            if (B.Invuln > 0 || B.Dead || (B.IsPlayer && T.God)) return false;\n            if (B.MFog) { dmg *= .65f; if (Time - B.NoManaT > 1.5f) { Text(B.Chest, "化雾", "qi"); B.NoManaT = Time - .5f; } }      // 化雾: 伤害减免 35%\n            B.QiHitT = Time;')
wr('Core/Sim/Sim.Combat.cs', s)
s = rd('Core/Sim/Sim.Blood.cs')
s = rep(s, 'float amt = B.MaxHp * BloodRate * A.St.Pow * dt;', 'float amt = B.MaxHp * BloodRate * A.St.Pow * dt * (B.MFog ? .65f : 1f);')
wr('Core/Sim/Sim.Blood.cs', s)

# ================= 接口: 世界视图可读云团
s = rd('Core/Sim/Interfaces.cs')
s = rep(s, '        Actor NearestOpp(Team team, Vec3 from);', '        Actor NearestOpp(Team team, Vec3 from);\n        /// <summary>场上的云团(邪道结阵、化雾用)</summary>\n        Mist[] Mists { get; }')
wr('Core/Sim/Interfaces.cs', s)
s = rd('Core/Sim/Sim.cs')
s = rep(s, '        public readonly Mist[] Mists = new Mist[6];', '        public readonly Mist[] Mists = new Mist[6];\n        Mist[] IWorldView.Mists => Mists;')
wr('Core/Sim/Sim.cs', s)

# ================= AI
s = rd('Core/Ai/AiBrain.cs')
# 汲血: 掉一定血(<=75%)后才用
s = rep(s, 'bool bloodReserve = A.Evil && A.Loadout.Blood && A.BloodT <= 0 && A.BloodCd <= 3f && A.Ling < Sim.BloodCost + 14f;', 'bool bloodReserve = A.Evil && A.Loadout.Blood && A.BloodT <= 0 && A.BloodCd <= 3f && A.Hp <= A.MaxHp * .8f && A.Ling < Sim.BloodCost + 14f;')
s = rep(s, 'A.Stagger <= 0 && !T2.Hid && !T2.Dead && A.Ling >= Sim.BloodCost + 2f)', 'A.Stagger <= 0 && !T2.Hid && !T2.Dead && A.Ling >= Sim.BloodCost + 2f && A.Hp <= A.MaxHp * .75f)      // 邪道弟子平时主打破雾, 掉血到 75% 后才汲血回血')
# 林霜: 追击血遁者 + 第二章缠斗金丹
s = rep(s, '''            bool brawl = T2 != null && A.Loadout.Guard &&''', '''            bool linHunt = A.Kind == "lin" && T2 != null && !T2.Dead;
            bool brawl0 = linHunt && (T2.Kind == "yanwu" || T2.BloodDashT > 0 || T2.BloodDashDir.LengthSq > .01f && T2.BloodDashT > 0);      // 林霜: 第二章一直近身缠斗邪道金丹; 邪修血遁逃走则以身合剑追上
            bool brawl = T2 != null && A.Loadout.Guard &&''')
s = rep(s, '''(T2.Dry || T2.Ling <= T2.MaxLing * .04f) && A.Hp > A.MaxHp * .25f && ai.Tactic != 2 && ai.Tactic != 3;''', '''((T2.Dry || T2.Ling <= T2.MaxLing * .04f) || brawl0) && A.Hp > A.MaxHp * .2f && ai.Tactic != 2 && ai.Tactic != 3;''')
s = rep(s, '''            if (brawl) { want = 2.8f; aggression *= 1.5f; }
''', '''            if (brawl) { want = 2.8f; aggression *= 1.5f; }
            if (linHunt && A.Loadout.Blink && T2 != null)
            {
                float hd = A.Chest.DistanceTo(T2.Chest);
                if (A.MergeT <= 0 && A.BlinkCd <= 0 && A.Ling > Sim.MergeCost + 4 && hd > 7f && (T2.BloodDashT > 0 || T2.Kind == "yanwu" && hd > 14f)) { if (act.Blink(A, (T2.Chest - A.Chest).Normalized())) fr.Blink = true; }
                if (A.MergeT > 0) { A.MergeDir = (T2.Chest - A.Chest).Normalized(); if (hd < 3.2f) { A.MergeT = 0; A.BlinkCd = Sim.MergeCd; } }      // 合体追击: 一路咬住目标, 贴身即现身缠斗
            }
''')
wr('Core/Ai/AiBrain.cs', s)
print('part1 ok')
