using System;

namespace Qingyun.Core
{
    public struct GongfaMods { public float Sw, Hp, Mist, MDur, Spd, Water; }

    public partial class Sim
    {
        // 耐久系数: 耐久越低 伤害↓ 速度↓ 耗法力↑
        public static float DmgK(float q) => .4f + .6f * q;
        public static float SpdK(float q) => .6f + .4f * q;
        public static float CostK(float q) => 2 - q;

        /// <summary>高级心法门槛: 主修心法层数 ≥ 此值即解锁该门派的"高级"效果(见 Docs/SETTINGS_门派心法与神通.md)。普通弟子 1~3 层, 首座/长老 4~5 层。</summary>
        public const int GongfaAdvLv = 4;
        public bool GongfaAdv(Actor A, string id) => GongfaLv(A, id) >= GongfaAdvLv;

        public int GongfaLv(Actor A, string id)
        {
            if (A.Gongfa == null) return 0;
            foreach (var g in A.Gongfa) if (g.Id == id) return g.Lv;
            return 0;
        }

        public bool CanMistCast(Actor A) => GongfaLv(A, "juyun") > 0 || GongfaLv(A, "wudu") > 0 || (!A.IsPlayer && GongfaLv(A, "jiuyou") > 0);

        public GongfaMods ModsOf(Actor A)
        {
            var m = new GongfaMods();
            if (A.Gongfa != null)
                foreach (var g in A.Gongfa)
                {
                    if (g.Lv <= 0 || !T.GONGFA.TryGetValue(g.Id, out var d)) continue;
                    m.Sw += d.Sword.At(g.Lv); m.Hp += d.Hp.At(g.Lv); m.Mist += d.Mist.At(g.Lv); m.MDur += d.MDur.At(g.Lv); m.Spd += d.Spd.At(g.Lv); m.Water += d.Water.At(g.Lv);
                }
            return m;
        }

        /// <summary>境界/小境界/功法 → 派生属性(含气血/法力/护体真气上限)。</summary>
        public void CalcStats(Actor A)
        {
            var r = T.REALMS[A.Realm]; float s = T.STAGES[A.Stage].K; var gm = ModsOf(A);
            A.St = new Stats
            {
                Pow = r.Pow * s, Spd = r.Spd * (1 + (s - 1) * .6f) * (1 + gm.Spd), Wspd = MathF.Pow(r.Spd * s, .8f),
                SwordK = 1 + gm.Sw, WaterK = 1 + gm.Water, MistK = 1 + gm.Mist, MistDur = gm.MDur, CanFly = r.Fly,
            };
            A.MaxHp = MathUtil.JsRound(r.Hp * (1 + gm.Hp)); A.MaxLing = r.Ling * s;
            float om = A.MaxQi; A.MaxQi = MathUtil.JsRound(r.Qi * s * 10) / 10;
            A.Qi = om > 0 ? MathF.Min(A.MaxQi, A.Qi / om * A.MaxQi) : A.MaxQi;      // 改境界时保持比例, 初次为满
            XindengStats(A, r, gm);      // 心灯录: 护体真气加成 / 心灯被毁(Sim.Xindeng.cs)
            if (GongfaLv(A, "tingyu") > 0) A.MaxHp = MathF.Max(1, MathUtil.JsRound(A.MaxHp * TingyuHpK));      // 听雨诀: 蛰伏换爆发, 最大气血减半
        }

        public string RealmLabel(Actor A) => A.Realm == 0 ? "凡人" : T.REALMS[A.Realm].Name + T.STAGES[A.Stage].Name;

        /// <summary>改境界/功法后重算(applyRealm): 满血保持满血, 法力夹紧, 凡人落地, 刷新聚云装备。</summary>
        public void ApplyRealm(Actor A)
        {
            bool full = A.Hp >= A.MaxHp - .01f; CalcStats(A);
            A.Hp = full ? A.MaxHp : MathF.Min(A.Hp, A.MaxHp); A.Ling = MathF.Min(A.Ling, A.MaxLing);
            if (!A.St.CanFly) A.Fly = false;
            if (A.IsPlayer || XSkill(A) == 0) A.Loadout.Mist = CanMistCast(A);      // 调息/禅定/蛰伏的 NPC 不看聚云功法, 保留配置; 玩家仍需习得聚云诀才解锁 X
        }

        /// <summary>功法精进(剧情/修炼): 重算属性, 气血上限增加时同步补上。</summary>
        public void LevelGongfa(Actor A, string id, int n = 1)
        {
            int idx = A.Gongfa.FindIndex(x => x.Id == id);
            if (idx < 0) { A.Gongfa.Add(new GongfaLv(id, 0)); idx = A.Gongfa.Count - 1; }
            float old = A.MaxHp;
            A.Gongfa[idx] = new GongfaLv(id, Math.Max(0, Math.Min(9, A.Gongfa[idx].Lv + n)));
            CalcStats(A); A.Hp += MathF.Max(0, A.MaxHp - old);
            if (A.IsPlayer)
            {
                A.Loadout.Mist = CanMistCast(A);
                Text(A.Chest, (T.GONGFA.TryGetValue(id, out var d) ? d.Name : id) + " 第" + A.Gongfa[idx].Lv + "层", "stun");
            }
        }

        /// <summary>开发面板"应用": 全员重算, 气血按比例保留。</summary>
        public void ApplyTuning()
        {
            foreach (var A in Actors)
            {
                float f = A.MaxHp > 0 ? A.Hp / A.MaxHp : 1; CalcStats(A);
                A.Hp = MathF.Min(A.MaxHp, MathF.Max(A.Dead ? 0 : 1, f * A.MaxHp)); A.Ling = MathF.Min(A.Ling, A.MaxLing);
            }
        }

        /// <summary>神识辅助瞄准锥(观微诀): 无层数按 1 层算。</summary>
        public float AimCone(Actor A) { var d = T.GONGFA["guanwei"]; int lv = GongfaLv(A, "guanwei"); return d.Aim.At(lv > 0 ? lv : 1); }
    }
}
