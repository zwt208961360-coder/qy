import io
A = 'C:/QingyunUnity/UnityProject/Assets/_Qingyun/'
def rd(p): return io.open(A + p, encoding='utf8').read()
def wr(p, s): io.open(A + p, 'w', encoding='utf8', newline='').write(s)
def rep(s, old, new, cnt=1):
    assert old in s, old[:100]
    return s.replace(old, new, cnt)

# 1) 邪道在己方雾内法力恢复翻倍
s = rd('Core/Sim/Sim.Movement.cs')
old = 'A.Ling = MathF.Min(A.MaxLing, A.Ling + A.MaxLing * .04f * (A.Fly && !air ? .5f : 1) * (A.ShieldUp ? .5f : 1) * dt);'
assert old in s
s = s.replace(old, 'A.Ling = MathF.Min(A.MaxLing, A.Ling + A.MaxLing * .04f * (A.Fly && !air ? .5f : 1) * (A.ShieldUp ? .5f : 1) * (A.Evil && A.InMist != null && A.InMist.Team == A.Team ? 2.2f : 1f) * dt);', 1)
s = s.replace('   // 回复:', '   // 邪道在己方雾内回蓝 ×2.2 | 回复:', 1) if '   // 回复:' in s else s
wr('Core/Sim/Sim.Movement.cs', s)

# 2) AI: 汲血 <=60% 才考虑; 邪道倾向结阵、保守(知道青云功法灌伤快)
s = rd('Core/Ai/AiBrain.cs')
s = rep(s, 'A.BloodCd <= 3f && A.Hp <= A.MaxHp * .8f && A.Ling < Sim.BloodCost + 14f;', 'A.BloodCd <= 3f && A.Hp <= A.MaxHp * .65f && A.Ling < Sim.BloodCost + 14f;')
s = rep(s, 'A.Ling >= Sim.BloodCost + 2f && A.Hp <= A.MaxHp * .75f)', 'A.Ling >= Sim.BloodCost + 2f && A.Hp <= A.MaxHp * .6f)')
s = rep(s, '平时主打破雾, 掉血到 75% 后才汲血回血', '平时主打破雾, 掉血到 60% 以下才考虑汲血回血')
# 结阵: 人数 >= 3 即起雾; 常驻雾内
s = rep(s, 'bigFight = living >= 6;', 'bigFight = living >= 3;      // 邪道知道青云功法灌伤快, 倾向起雾结阵、呆在雾内应战')
# 保守: 邪道(非缠斗、非林霜类)拉大距离、降低冒进
s = rep(s, '            if (linHunt && A.Loadout.Blink && T2 != null)', '''            if (A.Evil && !brawl && ai.Tactic == 0) { want = MathF.Max(want, 13f); aggression *= .7f; }      // 保守: 不贸然近身
            if (linHunt && A.Loadout.Blink && T2 != null)''')
# 结阵走位: 只要己方有雾就留在雾内(不再要求 bigFight)
s = rep(s, 'if (A.Evil && bigFight && fm != null && !brawl && ai.Tactic != 2 && ai.Tactic != 3)', 'if (A.Evil && fm != null && !brawl && ai.Tactic != 2 && ai.Tactic != 3)')
wr('Core/Ai/AiBrain.cs', s)
print('ok')
