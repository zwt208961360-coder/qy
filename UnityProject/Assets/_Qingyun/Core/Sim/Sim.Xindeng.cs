using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 心灯庙数值(开发面板路径如 "XINDENG.SEAL_CD")。设定见 Docs/SETTINGS_邪道线·风雨楼·心灯庙.md 2.3 节。
    /// </summary>
    public class XindengDef
    {
        /// <summary>心灯录: 每层护体真气上限 +25%; 云雾中每秒回复真气上限的 1%; 灯焰反照伤害倍率 50% / 反弹速度。</summary>
        public float QI_PER = .25f, MIST_QI = .01f, REFLECT_K = .5f, REFLECT_SPEED = 34;
        /// <summary>传灯手: 灼心扣法力 / 法力枯竭秒数 / 灯焰掌伤害倍率(相对破雾掌)。</summary>
        public float BURN_LING = 20, BURN_LOCK = 2, PALM_K = 1.3f;
        /// <summary>明镜台: 每层神识范围 +20%。</summary>
        public float MIRROR_SENSE = .2f;
        /// <summary>镇心印: 选目标半径 / 结印秒数 / 禁身法秒数 / 冷却 / 法力 / 印飞行速度 / 最长飞行秒数 / 转向率 / 判定半径 / 命中伤害(×施术者 pow ÷ 目标 pow)。</summary>
        public float SEAL_R = 25, SEAL_CAST = 1, SEAL_LOCK = 5, SEAL_CD = 11, SEAL_COST = 25, SEAL_SPEED = 26, SEAL_LIFE = 2.4f, SEAL_TURN = 2.4f, SEAL_HIT_R = .5f, SEAL_DMG = 12;
        /// <summary>狮子吼: 半径 / 击退米数 / 硬直秒数 / 驱散云团半径 / 冷却 / 法力 / 伤害(×施术者 pow ÷ 目标 pow, 先扣护体真气)。</summary>
        public float ROAR_R = 12, ROAR_KB = 6, ROAR_STAGGER = .6f, ROAR_MIST_R = 20, ROAR_CD = 14, ROAR_COST = 30, ROAR_DMG = 16;
        /// <summary>狮子吼: 定身秒数 / 高级心灯录(GongfaAdv)时的半径。</summary>
        public float ROAR_ROOT = 1, ROAR_ADV_R = 36;
        /// <summary>金刚杵(数值在 FABAO.pestle): 命中定身秒数。</summary>
        public float PESTLE_ROOT = 1.2f;
        /// <summary>拈花指(数值在 FABAO.nianhua): 贴身判定距离(米, 施术者到目标) / 夺法力(占目标法力上限) / 法力枯竭秒数。</summary>
        public float FINGER_NEAR = 3.5f, FINGER_DRAIN = .22f, FINGER_LOCK = 1.5f;
        /// <summary>金刚定: 持续 / 伤害倍率 / 冷却 / 法力。</summary>
        public float VAJRA_T = 2.5f, VAJRA_K = .3f, VAJRA_CD = 14, VAJRA_COST = 20;
        /// <summary>心灯灵光: 未毁的心灯周围(水平半径米)正道回法力倍率 / 每秒回气血上限比例 / 每秒回护体真气上限比例。</summary>
        public float LAMP_R = 32, LAMP_LING_K = 2, LAMP_HP = .015f, LAMP_QI = .01f;
        /// <summary>邪道第二章明灯禅师的法力上限倍率(心灯未毁时; 镇心印/狮子吼/传灯手连招吃法力)。</summary>
        public float BOSS_LING_K = 1.4f;
    }

    /// <summary>飞行中的镇心印(金色"卍"印): 追踪目标, 可被防御法宝挡下, 也能被躲开(转向有限 / 身法中甩开追踪)。</summary>
    public class SealShot
    {
        public Actor Owner, Tgt; public Vec3 Pos, Dir; public float Age, Life; public bool Done;
        /// <summary>只用作碰撞几何(GuardHit), 不进 Sim.Weapons。</summary>
        public readonly Weapon Geo = new Weapon { R = .5f, Hl = .35f };
    }

    public partial class Tuning
    {
        /// <summary>心灯庙数值(镇心印/狮子吼/金刚定/心灯录/传灯手/明镜台)。</summary>
        public XindengDef XINDENG = new XindengDef();

        /// <summary>心灯庙六门功法(构造函数里调用)。神通三门只作说明, 实际由 Loadout.Seal/Roar/Vajra 开启。</summary>
        void AddExtraGongfa()
        {
            GONGFA["xindeng"] = new GongfaDef
            {
                Id = "xindeng", Name = "心灯录", Kind = "主修·佛门心法", Desc = "护体真气大增、气血；云雾中回真气", Hp = new Coef(.06f, .06f),
                Note = "每层气血 +6%、护体真气上限 +25%；在云雾中每秒回复 1% 真气（心灯自明）。心灯被毁则失去全部加成",
                Perf = "精防·灯焰反照：精准防御时，来袭飞剑或控水珠被反弹，飞回其主人，造成 50% 伤害",
            };
            GONGFA["chuandeng"] = new GongfaDef
            {
                Id = "chuandeng", Name = "传灯手", Kind = "术法", Desc = "五行掌诀化为灯焰，伤害 +30%，照散云雾；命中灼心",
                Note = "灯焰掌伤害为五行掌诀的 1.3 倍；命中后灼心：扣目标 20 法力，并有 2 秒法力枯竭",
            };
            GONGFA["mingjing"] = new GongfaDef
            {
                Id = "mingjing", Name = "明镜台", Kind = "心法·神识", Desc = "雾中敌人现形、可瞄准锁定；神识范围",
                Note = "心如明镜：雾中的人对他不再隐身；不受云内移速 -15% 影响；每层神识范围 +20%",
            };
            GONGFA["zhenxin"] = new GongfaDef
            {
                Id = "zhenxin", Name = "镇心印", Kind = "神通·指定", Desc = "1 秒结印，卍印命中造成伤害并禁身法 5 秒（6）",
                Note = "锁定目标，未锁定选准星 25 米内最近的敌人；印会飞行，可被格挡或躲开；冷却 11 秒，耗法力 25",
            };
            GONGFA["shizi"] = new GongfaDef
            {
                Id = "shizi", Name = "狮子吼", Kind = "神通·范围", Desc = "12 米内震伤、击退 6 米、定身 1 秒；御剑掉头；驱散 20 米云团（7）",
                Note = "震伤先破护体真气；定身期间不能走动、不能用身法；高级心灯录时吼声覆盖 36 米；冷却 14 秒，耗法力 30",
            };
            GONGFA["jingangchu"] = new GongfaDef
            {
                Id = "jingangchu", Name = "金刚杵", Kind = "法宝·飞剑位", Desc = "只有一件，全速掷出，命中重创并定身 1.2 秒（左键）",
                Note = "伤害为飞剑的 2 倍；掷出后飞回再掷；被法宝挡住时可破防伤人",
            };
            GONGFA["nianhua"] = new GongfaDef
            {
                Id = "nianhua", Name = "拈花指", Kind = "神通·妙诀位", Desc = "远处一点金光，伤害低；贴身（3.5 米内）命中夺敌 22% 法力（1）",
                Note = "贴身命中另附 1.5 秒法力枯竭；冷却 1.1 秒，耗法力 8",
            };
            GONGFA["jingang"] = new GongfaDef
            {
                Id = "jingang", Name = "金刚定", Kind = "护法神通", Desc = "2.5 秒内受伤 ×0.3、不能移动、可格挡（8）",
                Note = "冷却 14 秒，耗法力 20",
            };
        }
    }

    public partial class Loadout
    {
        /// <summary>心灯庙: 金刚杵(攻击法宝位只有一件金刚杵, 命中定身) / 拈花指(替代破雾; 贴身命中夺法力)。</summary>
        public bool Pestle, Nianhua;
    }

    public partial class Actor
    {
        /// <summary>金刚定的定身位置。</summary>
        public Vec3 VajraPos;
        /// <summary>上一帧的心灯状态(检测"心灯被毁"后重算属性)。</summary>
        public bool XdLampWas;
        /// <summary>本帧在未毁心灯的灵光范围内(正道, 回复加快; XindengTick 置位)。</summary>
        public bool InLampAura;
        /// <summary>法力上限倍率(XindengStats 里乘, 心灯被毁则失效; 明灯禅师用)。</summary>
        public float XdLingK = 1;
    }

    public partial class AiState
    {
        /// <summary>灯师 AI: 决策节流计时 / 下次允许加打传灯手的时刻。</summary>
        public float XdChk, XdPalmAt;
    }

    /// <summary>心灯庙神通(镇心印 / 狮子吼 / 金刚定)与功法效果(心灯录 / 灯焰反照 / 传灯手 / 明镜台 / 心灯被毁)。</summary>
    public partial class Sim
    {
        XindengDef XD => T.XINDENG;
        /// <summary>飞行法宝的数值表(破雾 / 控水珠 / 金刚杵 / 拈花指 / 飞剑)。</summary>
        FabaoDef WeaponF(Weapon w) => w.IsBeam ? T.Pofog : w.IsOrb ? T.Orb : w.IsPestle ? T.Pestle : w.IsFinger ? T.Finger : T.Sword;

        /// <summary>EnsurePools 末尾: 心灯庙把飞剑池改成一件金刚杵、破雾池改成拈花指(换门派时反向还原)。</summary>
        void XindengPools(Actor A)
        {
            var L = A.Loadout;
            if (L.Pestle)
                for (int i = A.Swords.Count - 1; i >= Math.Max(1, L.Swords); i--) { Weapons.Remove(A.Swords[i]); A.Swords.RemoveAt(i); }
            for (int i = 0; i < A.Swords.Count; i++)
            {
                var w = A.Swords[i]; bool want = L.Pestle;
                if (want && !w.IsPestle) { w.Style = WStyle.Pestle; w.Hl = T.Pestle.Hl; w.R = T.Pestle.R; w.Name = T.Pestle.Name; }
                else if (!want && w.IsPestle) { w.Style = WStyle.None; w.Hl = .4f; w.R = .5f; w.Name = "飞剑"; }
            }
            for (int i = 0; i < A.Beams.Count; i++)
            {
                var w = A.Beams[i];
                if (L.Nianhua && !w.IsFinger) { w.Style = WStyle.Finger; w.Hl = T.Finger.Hl; w.R = T.Finger.R; w.Name = T.Finger.Name; }
                else if (!L.Nianhua && w.IsFinger) { w.Style = WStyle.Beam; w.Hl = T.Pofog.Hl; w.R = T.Pofog.R; w.Name = T.Pofog.Name; }
            }
        }

        /// <summary>定身 t 秒: 走不动(击退照常)、身法被禁; 人剑合一/血遁当场中断。金刚定中不受影响。</summary>
        public void RootActor(Actor B, float t)
        {
            if (B == null || B.Dead || t <= 0 || B.VajraT > 0) return;
            bool fresh = B.RootT <= 0;
            B.RootT = MathF.Max(B.RootT, t); B.MoveLockT = MathF.Max(B.MoveLockT, t);
            if (B.MergeT > 0) EndSwordMerge(B);
            B.BloodDashT = 0; B.Dashing = false; B.Vel = new Vec3(0, B.Vel.Y, 0);
            if (fresh) { Text(B.Chest + new Vec3(0, .3f, 0), "定身", "stun"); Burst(B.Chest, 0xffd76a, 18, 4, .5f, .7f); }
        }

        /// <summary>狮子吼半径: 高级心灯录 ROAR_ADV_R, 否则 ROAR_R。</summary>
        public float RoarRadius(Actor P) => P != null && GongfaAdv(P, "xindeng") ? XD.ROAR_ADV_R : XD.ROAR_R;
        /// <summary>飞行中的镇心印(表现层读取)。</summary>
        public readonly List<SealShot> Seals = new List<SealShot>();

        /// <summary>心灯录层数(心灯被毁 → 0)。</summary>
        public int LampLv(Actor A) => A.LampBroken ? 0 : GongfaLv(A, "xindeng");

        List<Structure> _xdLampList; int _xdLampN = -1; Structure _xdLamp;
        /// <summary>场景里的心灯(灵光寺 TemplePlan 的"心灯"; 洞府的金灯不算)。按 Env.Structures 引用/数量缓存, 不逐帧查找。</summary>
        public Structure HeartLamp
        {
            get
            {
                var list = Env?.Structures;
                if (list != _xdLampList || (list?.Count ?? 0) != _xdLampN)
                {
                    _xdLampList = list; _xdLampN = list?.Count ?? 0; _xdLamp = null;
                    if (list != null) for (int i = 0; i < list.Count; i++) if (list[i].Kind == StructureKind.Lamp && list[i].Name == "心灯") { _xdLamp = list[i]; break; }
                }
                return _xdLamp;
            }
        }
        /// <summary>心灯灵光: 正道、未死、在未毁心灯水平 LAMP_R 内。</summary>
        public bool LampAura(Actor A)
        {
            if (A.Evil || A.Dead) return false;
            var L = HeartLamp; if (L == null || L.State == StructState.Destroyed) return false;
            if (WardOn && !Ward.Inside(A.Chest, .5f)) return false;      // 灵光寺护寺阵在时, 灯力都聚在金光里(Sim.EvilTemple.cs)
            float dx = A.Pos.X - L.X, dz = A.Pos.Z - L.Z, r = XD.LAMP_R;
            return dx * dx + dz * dz <= r * r;
        }
        /// <summary>明镜台: 雾中的人对他不隐身(CanSee 调用)。</summary>
        public bool MirrorSees(Actor obs) => obs != null && GongfaLv(obs, "mingjing") > 0;
        /// <summary>有神识类功法(观微诀 / 明镜台): 可开神识、可锁定。</summary>
        public bool HasSenseArt(Actor A) => GongfaLv(A, "guanwei") > 0 || GongfaLv(A, "mingjing") > 0;
        /// <summary>神识范围加成中明镜台的部分(每层 +20%)。</summary>
        public float MirrorSenseK(Actor A) => XD.MIRROR_SENSE * GongfaLv(A, "mingjing");

        bool XdCanAct(Actor P) => P != null && !P.Dead && !P.Gone && Mode == GameMode.Fight && Ready <= 0;

        /// <summary>CalcStats 末尾调用: 心灯录护体真气加成; 心灯被毁时扣掉心灯录的气血加成。</summary>
        void XindengStats(Actor A, RealmDef r, GongfaMods gm)
        {
            int lv = GongfaLv(A, "xindeng"); if (lv <= 0) return;
            if (A.LampBroken)
            {
                float hpX = T.GONGFA.TryGetValue("xindeng", out var d) ? d.Hp.At(lv) : 0;
                A.MaxHp = MathUtil.JsRound(r.Hp * (1 + gm.Hp - hpX)); return;
            }
            if (A.XdLingK != 1) A.MaxLing *= A.XdLingK;
            float k = 1 + XD.QI_PER * lv;
            A.MaxQi = MathUtil.JsRound(A.MaxQi * k * 10) / 10; A.Qi = MathF.Min(A.MaxQi, A.Qi * k);
        }

        // ======================= 神通(玩家按键与 AI 共用) =======================
        /// <summary>镇心印目标: 锁定目标; 否则准星方向 25 米内最近的敌人(AI: 当前目标)。</summary>
        public Actor SealPick(Actor P)
        {
            float R = XD.SEAL_R;
            if (P.Lock != null && !P.Lock.Dead && !P.Lock.Gone && P.Lock.Team != P.Team && P.Lock.Chest.DistanceTo(P.Chest) <= R * 1.6f) return P.Lock;
            if (!P.IsPlayer) { var t = P.Target; return t != null && !t.Dead && !t.Gone && t.Chest.DistanceTo(P.Chest) <= R ? t : null; }
            Vec3 f = P.AimDir; Actor best = null, any = null; float bs = 1e9f, ba = 1e9f;
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B.Dead || B.Gone || B.Team == P.Team || (B.Hid && !SenseSees(P, B))) continue;
                float d = B.Chest.DistanceTo(P.Chest); if (d > R) continue;
                if (d < ba) { ba = d; any = B; }
                if ((B.Chest - P.Chest).Normalized().AngleTo(f) < .6f && d < bs) { bs = d; best = B; }
            }
            return best ?? any;
        }

        /// <summary>6: 镇心印。指定目标, 1 秒结印后打出卍印。</summary>
        public void KeySeal(Actor P)
        {
            if (!XdCanAct(P) || P.CtlW != null) return;
            if (!P.Loadout.Seal) { if (P.IsPlayer) Text(P.Chest, "未修镇心印", "hurt"); return; }
            if (P.SealCastT > 0 || P.Stagger > 0) return;
            if (P.SealCd > 0) { if (P.IsPlayer && Time - P.NoManaT > 1) { Text(P.Chest, "镇心印冷却 " + MathF.Ceiling(P.SealCd) + "秒", "hurt"); P.NoManaT = Time; } return; }
            if (P.Ling < XD.SEAL_COST) { NoMana(P); return; }
            var tg = SealPick(P);
            if (tg == null) { if (P.IsPlayer) Events.Hint("25 米内没有可镇之敌", 1.6f); return; }
            P.Ling -= XD.SEAL_COST; P.SealCd = XD.SEAL_CD; P.SealCastT = XD.SEAL_CAST; P.SealTarget = tg; P.CastT = MathF.Max(P.CastT, XD.SEAL_CAST);
            if (P.IsPlayer) Events.Banner("镇心印", 1);
            Text(P.Chest, "结印", "stun"); Sfx("cue"); Burst(P.Chest, 0xffd76a, 16, 3, .6f, .7f);
            Events.XdSealCast(P, tg);
        }

        void FireSeal(Actor P)
        {
            var tg = P.SealTarget; P.SealTarget = null;
            if (tg == null || tg.Dead || tg.Gone) { Text(P.Chest, "印散", "stun"); Events.XdSealCast(P, null); return; }
            Vec3 d = tg.Chest - P.Chest; if (d.LengthSq < 1e-4f) d = new Vec3(MathF.Sin(P.Yaw), 0, MathF.Cos(P.Yaw)); d = d.Normalized();
            var s = new SealShot { Owner = P, Tgt = tg, Pos = P.Chest + d * 1.2f, Dir = d, Life = XD.SEAL_LIFE };
            s.Geo.Owner = P; s.Geo.Team = P.Team; s.Geo.R = XD.SEAL_HIT_R;
            Seals.Add(s); Sfx("wave"); Burst(s.Pos, 0xffd76a, 22, 7, .5f, .8f);
            Events.XdSealFire(P, s);
        }

        /// <summary>推进 owner 的镇心印(在 owner 的每帧挂钩里调用); 顺带清理主人已倒下的印。</summary>
        void StepSeals(Actor owner, float dt)
        {
            for (int i = Seals.Count - 1; i >= 0; i--)
            {
                if (i >= Seals.Count) continue;
                var s = Seals[i];
                if (s.Done || s.Owner.Dead || s.Owner.Gone || Mode != GameMode.Fight) { s.Done = true; Seals.RemoveAt(i); continue; }
                if (s.Owner != owner) continue;
                s.Age += dt; if (s.Age >= s.Life) { Burst(s.Pos, 0xffd76a, 10, 3, .4f, .5f); s.Done = true; Events.XdSealEnd(s, null, false); Seals.RemoveAt(i); continue; }
                var tg = s.Tgt;
                if (tg != null && !tg.Dead && !tg.Gone && tg.MergeT <= 0 && tg.BloodDashT <= 0 && tg.PiaoT <= 0)      // 身法中的目标甩开追踪
                    s.Dir = Vec3.Lerp(s.Dir, (tg.Chest - s.Pos).Normalized(), MathF.Min(1, dt * XD.SEAL_TURN)).Normalized();
                int n = Math.Max(1, (int)MathF.Ceiling(XD.SEAL_SPEED * dt / .3f)); float h = dt / n;
                for (int k = 0; k < n && !s.Done; k++) { s.Pos += s.Dir * (XD.SEAL_SPEED * h); SealCollide(s); }
                if (s.Done && i < Seals.Count && Seals[i] == s) Seals.RemoveAt(i);
            }
        }

        void SealCollide(SealShot s)
        {
            var g = s.Geo; g.Pos = s.Pos; g.Dir = s.Dir; g.A = s.Pos - s.Dir * g.Hl; g.B = s.Pos + s.Dir * g.Hl;
            // 地形 / 障碍 / 建筑
            bool wall = s.Pos.Y < Env.TerrainH(s.Pos.X, s.Pos.Z) + .1f;
            if (!wall) foreach (var c in Env.Colliders)
                { if (s.Pos.Y < c.Y0 - .2f || s.Pos.Y > c.Y1) continue; float dx = s.Pos.X - c.X, dz = s.Pos.Z - c.Z, m = c.R + g.R * .5f; if (dx * dx + dz * dz < m * m) { wall = true; break; } }
            if (!wall && Env.Structures != null && Env.Structures.Count > 0) { var ids = Nearby(s.Pos.X, s.Pos.Z, .15f); for (int i = 0; i < ids.Count; i++) if (Grid.Inside(ids[i], s.Pos, .1f)) { wall = true; break; } }      // 空间网格
            if (wall) { Burst(s.Pos, 0xffd76a, 12, 5, .4f, .6f); Text(s.Pos, "印碎", "stun"); s.Done = true; Events.XdSealEnd(s, null, false); return; }
            var O = s.Owner;
            // 防御法宝: 印被格挡
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B.Dead || B.Gone || B.Team == O.Team || !B.ShieldUp) continue;
                if (!GuardHit(B, g)) continue;
                var F = FabOf(B); var d = DefObjOf(B); bool perfect = F.Perfect && (B.ShieldT <= WinOf(B) || B.Grace > 0);
                B.NBlock++;
                if (perfect) ParryOK(B, s.Pos, "精防·破印");
                else { Text(s.Pos, "挡印", "clash"); BlockSfx(B); B.Ling = MathF.Max(0, B.Ling - 6 * F.BlockK); float bf = DefHit(B, d, F.WearN, O.St.Pow); if (XD.SEAL_DMG > 0) BreakThrough(B, XdSkillDmg(XD.SEAL_DMG, O, B), bf, s.Pos); }      // 破防: 印打碎法宝, 余势伤人(不镇身法)
                Burst(s.Pos, 0xffd76a, 20, 8, .5f, .7f); s.Done = true; Events.XdSealEnd(s, B, false); return;
            }
            // 命中身体(人剑合一 / 血遁中穿身而过 = 躲开)
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B.Dead || B.Gone || B.Team == O.Team || B.MergeT > 0 || B.BloodDashT > 0) continue;
                float rr = g.R + B.HbR; if (MathUtil.SegSegDist2(g.A, g.B, B.HbA, B.HbB) >= rr * rr) continue;
                SealHit(B, O); s.Done = true; Events.XdSealEnd(s, B, true); return;
            }
        }

        /// <summary>镇心印/狮子吼的伤害: 基数 × 施术者 pow ÷ 目标 pow(与法宝伤害同一口径)。</summary>
        float XdSkillDmg(float baseDmg, Actor by, Actor B) => baseDmg * (by != null ? by.St.Pow : 1) * RealmDmgK(by, B) / MathF.Max(.01f, B.St.Pow);

        /// <summary>镇心印命中: 造成 SEAL_DMG 伤害, 身法被禁 SEAL_LOCK 秒(遁/乾坤梭/人剑合一/飘摇/血遁)。</summary>
        public void SealHit(Actor B, Actor by)
        {
            B.MoveLockT = MathF.Max(B.MoveLockT, XD.SEAL_LOCK);
            if (B.MergeT > 0) EndSwordMerge(B);
            B.BloodDashT = 0; B.Dashing = false;
            Text(B.Chest, "身法被镇", "stun"); Sfx("stun"); Burst(B.Chest, 0xffd76a, 36, 9, .7f, .9f);
            if (XD.SEAL_DMG > 0) HurtActor(B, XdSkillDmg(XD.SEAL_DMG, by, B), by != null ? by.Chest : B.Chest);
            if (B.IsPlayer || (by != null && by.IsPlayer)) { DoShake(.3f); Hitstop(.06f); }
        }

        /// <summary>7: 狮子吼。12 米(高级心灯录 36 米)内敌人震伤 + 击退 6 米 + 硬直 + 定身; 被御的飞剑掉头回主人; 驱散 20 米内全部云团。</summary>
        public void KeyRoar(Actor P)
        {
            if (!XdCanAct(P) || P.CtlW != null) return;
            if (!P.Loadout.Roar) { if (P.IsPlayer) Text(P.Chest, "未修狮子吼", "hurt"); return; }
            if (P.Stagger > 0) return;
            if (P.RoarCd > 0) { if (P.IsPlayer && Time - P.NoManaT > 1) { Text(P.Chest, "狮子吼冷却 " + MathF.Ceiling(P.RoarCd) + "秒", "hurt"); P.NoManaT = Time; } return; }
            if (P.Ling < XD.ROAR_COST) { NoMana(P); return; }
            P.Ling -= XD.ROAR_COST; P.RoarCd = XD.ROAR_CD; P.CastT = MathF.Max(P.CastT, .5f);
            if (P.IsPlayer) Events.Banner("狮子吼", 1);
            Text(P.Chest + new Vec3(0, .6f, 0), "吼！", "parry"); Sfx("shatter"); DoShake(P.IsPlayer ? .7f : .35f);
            float R = RoarRadius(P), kbV = XD.ROAR_KB * 8;      // Kb 按 e^-8t 衰减: 初速 8×距离 ≈ 推出该距离; 高级心灯录: 半径 ROAR_ADV_R
            for (int i = 0; i < Actors.Count; i++)
            {
                var B = Actors[i]; if (B.Dead || B.Gone || B.Team == P.Team) continue;
                if (B.Chest.DistanceSq(P.Chest) > R * R) continue;
                if (B.VajraT > 0) { Text(B.Chest, "金刚不动", "clash"); continue; }
                Vec3 d = B.Pos - P.Pos; d.Y = 0; if (d.LengthSq < 1e-4f) d = new Vec3(MathF.Sin(P.Yaw), 0, MathF.Cos(P.Yaw)); d = d.Normalized();
                if (XD.ROAR_DMG > 0) HurtActor(B, XdSkillDmg(XD.ROAR_DMG, P, B), P.Chest);      // 震伤(先扣护体真气); 击退在后, 覆盖受击的小击退
                if (B.Dead) continue;
                B.Kb = d * kbV; if (B.Fly) B.Kb.Y = 2;
                if (B.MergeT > 0) EndSwordMerge(B);
                B.Stagger = MathF.Max(B.Stagger, XD.ROAR_STAGGER); B.SlashT = 0;
                RootActor(B, XD.ROAR_ROOT);      // 定身: 击退照常把人推开, 落定后站住不能走
                Text(B.Chest, "震退", "stun"); Burst(B.Chest, 0xfff0b0, 12, 6, .4f, .6f);
            }
            // 正在被御的飞剑: 掉头回主人身边
            float mr = XD.ROAR_MIST_R;
            for (int i = 0; i < Weapons.Count; i++)
            {
                var w = Weapons[i]; if (w.Ctl == null || w.Team == P.Team || w.State != WState.Fly) continue;
                if (w.Pos.DistanceSq(P.Chest) > mr * mr && w.Owner.Chest.DistanceSq(P.Chest) > R * R) continue;
                CtlStop(w, false); Text(w.Pos, "回", "clash");
            }
            // 驱散 20 米内全部云团
            for (int i = 0; i < Mists.Length; i++)
            {
                var m = Mists[i]; if (!m.On || m.Life <= .9f) continue;
                float rr = mr + m.R; if (P.Chest.DistanceSq(m.C) > rr * rr) continue;
                m.Life = .9f; Text(m.C, "云散", "stun"); Burst(m.C, 0xffffff, 12, 7, .6f, 1);
            }
            Events.XdRoar(P, R, mr);
        }

        /// <summary>8: 金刚定。2.5 秒内受伤 ×0.3、不能移动、可以格挡。</summary>
        public void KeyVajra(Actor P)
        {
            if (!XdCanAct(P)) return;
            if (!P.Loadout.Vajra) { if (P.IsPlayer) Text(P.Chest, "未修金刚定", "hurt"); return; }
            if (P.VajraT > 0) return;
            if (P.VajraCd > 0) { if (P.IsPlayer && Time - P.NoManaT > 1) { Text(P.Chest, "金刚定冷却 " + MathF.Ceiling(P.VajraCd) + "秒", "hurt"); P.NoManaT = Time; } return; }
            if (P.Ling < XD.VAJRA_COST) { NoMana(P); return; }
            P.Ling -= XD.VAJRA_COST; P.VajraCd = XD.VAJRA_CD; P.VajraT = XD.VAJRA_T; P.VajraPos = P.Pos;
            if (P.MergeT > 0) EndSwordMerge(P);
            P.BloodDashT = 0; P.Vel = Vec3.Zero; P.Kb = Vec3.Zero; P.Vy = 0;
            if (P.IsPlayer) Events.Banner("金刚定", 1);
            Text(P.Chest, "金刚定", "parry"); Sfx("jade"); Burst(P.Chest, 0xffc84a, 30, 6, .8f, 1.1f);
            Events.XdVajra(P, true);
        }

        // ======================= 挂钩实现(Sim.Hooks.cs 分发) =======================
        void XindengTick(Actor A, float dt)
        {
            if (A.VajraCd > 0) A.VajraCd = MathF.Max(0, A.VajraCd - dt);
            if (A.RoarCd > 0) A.RoarCd = MathF.Max(0, A.RoarCd - dt);
            if (A.SealCd > 0) A.SealCd = MathF.Max(0, A.SealCd - dt);
            if (A.RootT > 0) { A.RootT = MathF.Max(0, A.RootT - dt); A.Dashing = false; A.WantDash = false; }      // 定身(移动在 MoveActor 里置零)
            if (A.LampBroken != A.XdLampWas)      // 心灯被毁/复燃: 重算属性(气血按比例保留)
            {
                A.XdLampWas = A.LampBroken;
                if (GongfaLv(A, "xindeng") > 0)
                {
                    float f = A.MaxHp > 0 ? A.Hp / A.MaxHp : 1; CalcStats(A); A.Hp = MathF.Max(1, f * A.MaxHp);
                    if (A.LampBroken) { Text(A.Chest, "心灯熄灭", "hurt"); Burst(A.Chest, 0x806040, 20, 3, .8f, .8f); }
                    Events.XdLampOut(A, A.LampBroken);
                }
            }
            if (Seals.Count > 0) StepSeals(A, dt);
            // 心灯录: 云雾中心灯自明, 每秒回 1% 护体真气
            if (A.InMist != null && A.Qi < A.MaxQi && LampLv(A) > 0) A.Qi = MathF.Min(A.MaxQi, A.Qi + A.MaxQi * XD.MIST_QI * dt);
            // 心灯灵光: 未毁心灯周围的正道回复加快(法力倍率在 UpdateActorCommon 里乘)
            A.InLampAura = LampAura(A);
            if (A.InLampAura)
            {
                if (A.Hp < A.MaxHp) A.Hp = MathF.Min(A.MaxHp, A.Hp + A.MaxHp * XD.LAMP_HP * OtherHealK(A) * dt);
                if (A.Qi < A.MaxQi) A.Qi = MathF.Min(A.MaxQi, A.Qi + A.MaxQi * XD.LAMP_QI * dt);
            }
            // 明镜台: 不受云内减速
            if (A.Mslow && GongfaLv(A, "mingjing") > 0) A.Mslow = false;
            // 镇心印结印
            if (A.SealCastT > 0)
            {
                if (A.Stagger > 0 || Mode != GameMode.Fight) { A.SealCastT = 0; A.SealTarget = null; Text(A.Chest, "结印被打断", "hurt"); Events.XdSealCast(A, null); }
                else { A.SealCastT -= dt; if (A.SealCastT <= 0) { A.SealCastT = 0; FireSeal(A); } }
            }
            // 金刚定: 定身(仍可格挡)。AI/玩家的移动在本挂钩之后计算, 每帧把位置拉回定身点。
            if (A.VajraT > 0)
            {
                A.VajraT -= dt;
                A.Pos = A.VajraPos; A.Vel = Vec3.Zero; A.Kb = Vec3.Zero; A.Vy = 0; A.Mv = Vec3.Zero; A.WantDash = false; A.Dashing = false;
                if (A.MergeT > 0) EndSwordMerge(A);
                A.BloodDashT = 0;
                if (A.VajraT <= 0) { A.VajraT = 0; Events.XdVajra(A, false); }
            }
        }

        float XindengDamage(Actor B, float dmg, Vec3 from)
        {
            if (B.VajraT > 0 && dmg > 0)
            {
                dmg *= XD.VAJRA_K;
                if (Time - B.NoManaT > .8f) { Text(B.Chest + new Vec3(0, .4f, 0), "金身", "parry"); B.NoManaT = Time - .2f; }
                Burst(B.Chest, 0xffc84a, 8, 4, .3f, .5f);
            }
            return dmg;
        }

        /// <summary>精防·灯焰反照: 心灯录者以随身剑精准防御飞剑/控水珠 → 反弹飞回其主人, 造成 50% 伤害(取代默认精防附加效果)。</summary>
        bool XindengGuardHit(Actor B, Weapon w)
        {
            if (LampLv(B) <= 0 || B.DefKind != DefKind.Sword || w.Kind != WeaponKind.Sword || w.IsBeam || w.IsPalm || w.IsFinger) return false;
            var F = FabOf(B); bool perfect = F.Perfect && (B.ShieldT <= WinOf(B) || B.Grace > 0);
            if (!perfect) return false;
            var d = DefObjOf(B); float pk = MathUtil.Clamp(w.Dmg / T.Sword.Dmg, .4f, 6);
            B.NBlock++;
            BreakThrough(B, w, DefHit(B, d, F.WearP * pk, w.AtkPow), w.Pos);      // 破防(先于精防无敌、先于反照改写伤害)
            ParryOK(B, w.Pos, "灯焰反照");
            var O = w.Owner;
            if (w.Ctl != null) CtlClear(w);
            if (O == null || O.Dead || O.Gone) { KnockDown(w); return true; }
            w.Team = B.Team; w.Reflected = true; w.State = WState.Fly; w.Life = 60; w.Hit.Clear(); w.Age = 0;
            w.Speed = MathF.Max(w.Speed, XD.REFLECT_SPEED * B.St.Wspd); w.Dmg *= XD.REFLECT_K; w.AtkPow = B.St.Pow;
            w.Target = null; w.TgtAct = O; w.HomeT = 3f; w.Aimed = false; w.Steer = 1.6f; w.Smart = false; w.HasTgtPos = false;
            w.Dir = (O.Chest - w.Pos).Normalized(); w.Tint = true;
            Text(w.Pos + new Vec3(0, .5f, 0), "反照", "parry"); Burst(w.Pos, 0xffb040, 26, 8, .6f, .8f);
            Events.XdLampReflect(B, w);
            return true;
        }

        /// <summary>命中挂钩: 金刚杵定身 / 拈花指贴身夺法力 / 传灯手破雾掌(灯焰)灼心(扣 BURN_LING 法力 + BURN_LOCK 秒法力枯竭); 都返回 false, 原命中逻辑继续。</summary>
        bool XindengBodyHit(Actor B, Weapon w)
        {
            if (w.Hit.Contains(B) || B.Invuln > 0) return false;
            // 金刚杵: 命中定身(伤害走原命中逻辑)
            if (w.IsPestle) { RootActor(B, XD.PESTLE_ROOT); Burst(B.Chest, 0xffc84a, 20, 7, .5f, .7f); return false; }
            // 拈花指: 贴身命中夺法力 + 法力枯竭; 远处只有原伤害
            if (w.IsFinger)
            {
                var O = w.Owner;
                if (O != null && O.Chest.DistanceTo(B.Chest) <= XD.FINGER_NEAR + B.HbR)
                {
                    float take = B.MaxLing * XD.FINGER_DRAIN; B.Ling = MathF.Max(0, B.Ling - take);
                    B.ManaLock = MathF.Max(B.ManaLock, XD.FINGER_LOCK); B.Dry = true;
                    Text(B.Chest + new Vec3(0, .5f, 0), "拈花·夺气", "hurt"); Burst(B.Chest, 0xffe6a0, 26, 5, .6f, .8f);
                    Events.XdBurn(B, O);
                }
                return false;
            }
            if (!w.IsPalm || w.Owner == null || GongfaLv(w.Owner, "chuandeng") <= 0 || w.Hit.Contains(B) || B.Invuln > 0) return false;
            B.Ling = MathF.Max(0, B.Ling - XD.BURN_LING); B.ManaLock = MathF.Max(B.ManaLock, XD.BURN_LOCK); B.Dry = true;
            Text(B.Chest + new Vec3(0, .5f, 0), "灼心", "hurt"); Burst(B.Chest, 0xff9a30, 24, 6, .6f, .8f);
            Events.XdBurn(B, w.Owner);
            return false;
        }
    }

    public static partial class AiBrain
    {
        /// <summary>
        /// 灯师 AI(ai.Monk): 只接管心灯庙神通的决策, 其余(走位 / 金刚杵 / 法力团精防 / 近身)交回原 AI, 永远返回 false。
        /// 贴身拈花指夺法力(被定身的目标必点); 狮子吼: 敌人在雾中 / 吼的范围内 ≥2 敌 / 贴身 / 目标被镇;
        /// 镇心印: 敌人有身法、正在逼近或想逃; 金刚定: 气血 &lt;50% 且被围攻; 目标被镇/定身接传灯手, 远距离也加打。
        /// </summary>
        static bool AiXindeng(Actor A, float dt, IWorldView w, IActorActions act, ref InputFrame fr)
        {
            var ai = A.Ai; if (ai == null || !ai.Monk || A.Dead || A.Gone || w.Mode != GameMode.Fight) return false;
            var S = w as Sim; if (S == null || S.Ready > 0) return false;
            if (A.SealCastT > 0) return false;
            ai.XdChk -= dt; if (ai.XdChk > 0) return false;
            var X = w.T.XINDENG; var rng = w.Rng; float sk = ai.Skill, now = w.Time;
            ai.XdChk = .25f + (1 - sk) * .35f;
            var T2 = A.Target;
            // 统计: 12 米内敌人数、雾中的敌人、身边的敌方云团
            int near = 0; bool foeInMist = false; float roarR = S.RoarRadius(A);
            for (int i = 0; i < w.Actors.Count; i++)
            {
                var B = w.Actors[i]; if (B.Dead || B.Gone || B.Team == A.Team || B.Phantom) continue;
                float d = B.Chest.DistanceTo(A.Chest);
                if (d <= roarR) near++;
                if (B.InMist != null && d <= X.ROAR_MIST_R + 4) foeInMist = true;
            }
            bool foeMist = false;
            for (int i = 0; i < w.Mists.Length; i++) { var m = w.Mists[i]; if (m.On && m.Live && m.Team != A.Team && m.C.DistanceTo(A.Chest) < X.ROAR_MIST_R + m.R * .5f) { foeMist = true; break; } }
            // 金刚定: 气血 <50% 且被围攻(≥2 敌在 12 米内 / ≥2 把来剑)
            if (A.Loadout.Vajra && A.VajraT <= 0 && A.VajraCd <= 0 && A.Ling >= X.VAJRA_COST && A.Hp < A.MaxHp * .5f && (near >= 2 || A.NThr >= 2))
            {
                S.KeyVajra(A);
                if (A.VajraT > 0) { if (A.Loadout.Guard && !A.ShieldUp && act.RaiseGuard(A, DefKind.Sword)) { fr.Guard = DefKind.Sword; ai.GuardUntil = MathF.Max(ai.GuardUntil, now + .6f); } return false; }
            }
            float dT = T2 != null ? T2.Chest.DistanceTo(A.Chest) : 1e9f;
            bool sealed_ = T2 != null && T2.MoveLockT > 0 && !T2.Dead;      // 目标身法被镇/定身: 跑不掉, 接掌/吼/拈花指
            bool rooted = T2 != null && T2.RootT > 0 && !T2.Dead;
            // 拈花指(贴身夺法力): 目标在 FINGER_NEAR 内就点; 被定身的目标优先
            if (T2 != null && !T2.Hid && !T2.Phantom && A.Loadout.Nianhua && A.BeamCd <= 0 && A.Ling > w.T.Finger.Cost + 2 && dT <= X.FINGER_NEAR + 1f && (rooted || rng.Next() < .6f + .35f * sk))
            { if (act.FireSword(A, T2.Chest, T2, null, true)) { fr.Beam = true; return false; } }
            // 狮子吼: 敌人在雾中(或敌方云团压身) / 吼的范围内 ≥2 敌 / 目标贴身(≤7 米) / 被镇的目标在吼的范围内
            bool roarWant = near >= 2 || foeInMist || foeMist || (T2 != null && !T2.Phantom && (dT <= 7 || (sealed_ && !rooted && dT <= roarR * .85f && T2.Invuln < .2f)));
            if (A.Loadout.Roar && A.RoarCd <= 0 && A.Ling >= X.ROAR_COST + 4 && A.Stagger <= 0 && roarWant && rng.Next() < .55f + .4f * sk)
            { S.KeyRoar(A); if (A.RoarCd > 0) return false; }
            // 镇心印: 敌人有身法、正在逼近或想逃
            if (T2 != null && A.Loadout.Seal && A.SealCd <= 0 && A.Ling >= X.SEAL_COST + 6 && T2.MoveLockT <= 0 && A.Stagger <= 0 && !T2.Phantom)
            {
                float d = T2.Chest.DistanceTo(A.Chest);
                if (d <= X.SEAL_R)
                {
                    Vec3 to = (A.Chest - T2.Chest).Normalized(); float vr = T2.Vel.Dot(to);      // >0 逼近, <0 远离
                    bool dashing = T2.MergeT > 0 || T2.BloodDashT > 0 || T2.PiaoT > 0 || T2.Dashing;
                    bool mobile = dashing || T2.Loadout.Blink || T2.Loadout.Piaoyao;
                    bool closing = vr > 3.5f && d > 4, fleeing = vr < -3.5f || (T2.Ai != null && T2.Ai.Flee);
                    if (dashing || (mobile && d < 20) || closing || fleeing)
                        if (rng.Next() < .5f + .45f * sk) { S.KeySeal(A); if (A.SealCastT > 0) return false; }
                }
            }
            // 镇心印连招: 目标被镇(跑不掉)且受击无敌已过 → 立刻补传灯手, 不等节流
            if (sealed_ && !T2.Hid && !T2.Phantom && T2.Invuln < .2f && A.Loadout.Palm && A.PalmCd <= 0 && A.Ling > w.T.Palm.Cost + A.MaxLing * .1f && dT < 34)
            {
                Vec3 lead = T2.Chest + T2.Vel * (dT / w.T.Palm.Speed * .5f * sk);
                if (act.FireWave(A, lead, T2, true)) { fr.Palm = true; ai.XdPalmAt = now + 2 + rng.Range(0, 2); return false; }
            }
            // 远处偶尔点一指拈花指(伤害低, 主要是贴身用)
            if (T2 != null && !T2.Hid && !T2.Phantom && A.Loadout.Nianhua && A.BeamCd <= 0 && dT > X.FINGER_NEAR + 1f && dT < 30 && A.Ling > A.MaxLing * .45f && rng.Next() < .12f)
            {
                Vec3 lead = T2.Chest + T2.Vel * (dT / (w.T.Finger.Speed * A.St.Wspd) * sk * .9f);
                if (act.FireSword(A, lead, T2, null, true)) fr.Beam = true;
            }
            // 远距离: 金刚杵(攻击法宝, 原 AI 负责)之外加打传灯手
            if (T2 != null && !T2.Hid && A.Loadout.Palm && A.PalmCd <= 0 && now >= ai.XdPalmAt && A.Ling > w.T.Palm.Cost + A.MaxLing * .2f)
            {
                if (dT > 9 && dT < 34 && rng.Next() < .65f)
                {
                    Vec3 lead = T2.Chest + T2.Vel * (dT / w.T.Palm.Speed * .5f * sk);
                    if (act.FireWave(A, lead, T2, true)) { fr.Palm = true; ai.XdPalmAt = now + 2 + rng.Range(0, 2.5f); }
                }
            }
            return false;
        }
    }
}
