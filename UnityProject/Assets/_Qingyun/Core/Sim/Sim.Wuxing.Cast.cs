using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 五行诀的「放」与「附」、命中效果、身上状态、雨幕/灯火区域、土墙, 以及 AI 的用法(第一步)。
    /// 每一行一种「放」一种「附」; 修了本行心法的人化成本门的样子(剑芒/风/雨/雾/灯火), 换成本门的放/附。
    /// 复用现有机制: 金针/藤蔓/火走飞行法宝的飞行、相撞、挡格; 定身 = 金刚杵的 RootActor; 缠 = 控水珠的束缚; 雾 = 聚云的云团; 土墙 = 部件(盒子碰撞 + 耐久)。
    /// </summary>
    public partial class Sim
    {
        readonly Dictionary<Weapon, WxTag> _wxW = new Dictionary<Weapon, WxTag>();
        readonly List<Weapon> _wxTmp = new List<Weapon>();
        public readonly List<WxZone> WxZones = new List<WxZone>();
        /// <summary>五行诀 AI 的随机数(独立一条流, 不消耗 Sim.Rng: 不开五行时原有 AI 的随机序列不变)。</summary>
        public readonly IRng WxRng = new Rng(20261205);

        sealed class WxWall { public Structure S; public WorldEnv Env; public float Life; public Actor Owner; }
        readonly List<WxWall> _wxWalls = new List<WxWall>();
        int _wxWallN;
        public const int WxWallIdBase = 900000;

        /// <summary>这件法宝身上附着/属于哪一行(画面层: 给飞行中的法宝加元素光; 五行诀放出的金针/藤蔓/火 Shot=true)。没有返回 null。</summary>
        public WxTag WxTagOf(Weapon w) => w != null && _wxW.TryGetValue(w, out var t) ? t : null;

        /// <summary>放给自己人的(水团、风)。</summary>
        public static bool WxSupport(Wx el, WxForm f) => f == WxForm.Wind || (el == Wx.Water && f == WxForm.Plain);

        void WxUse(Actor A) { A.WxN--; if (A.WxN <= 0) { A.WxEmptyT = Time; A.WxEl = Wx.None; A.WxForm = WxForm.Plain; A.WxN = 0; A.WxHoldT = 0; A.WxAmt = 0; } }

        // ================= 放 =================
        /// <summary>
        /// 放出悬着的一团(用掉一次)。tgt: 攻击类的目标敌人(可空, 空则打向 aim); 水团/风的受益人(空或敌人 = 自己)。
        /// </summary>
        public bool WxCast(Actor A, Actor tgt, Vec3 aim)
        {
            if (!WxCanUse(A) || Mode != GameMode.Fight || Ready > 0 || A.WxEl == Wx.None || A.WxN <= 0 || A.WxDrawT > 0 || A.Stagger > 0) return false;
            var el = A.WxEl; var f = A.WxForm; float cost = WX.CastCost.TryGetValue(el, out var c) ? c : 5;
            if (A.Ling < cost) { NoMana(A); return false; }
            if (tgt != null && (tgt.Dead || tgt.Gone)) tgt = null;
            Actor foe = tgt != null && tgt.Team != A.Team ? tgt : null;
            Vec3 at = aim; bool ok = true;
            switch (f)
            {
                case WxForm.Jianmang:
                    WxShot(A, el, f, foe, foe != null ? foe.Chest : aim, WX.MangSpeed, WX.MangDmg, WX.MangR, WX.NeedleRange * WX.MangRangeK, foe != null ? WX.MangHome : 0, WX.NeedlePierce); break;
                case WxForm.Wind:
                    { var B = tgt != null && tgt.Team == A.Team ? tgt : A; B.WxWindT = WX.WindT; at = B.Chest; Text(B.Chest, "风", "stun"); break; }
                case WxForm.Rain:
                    {
                        Vec3 d = aim - A.Chest; if (d.Length > WX.RainRange) aim = A.Chest + d.Normalized() * WX.RainRange;
                        WxAddZone(A, WxForm.Rain, aim, WX.RainR, WX.RainLife); at = aim; break;
                    }
                case WxForm.Fog: ok = WxSpawnMist(A, A.Chest, WX.FogR, WX.FogLife); at = A.Chest; break;
                case WxForm.Lamp: WxAddZone(A, WxForm.Lamp, A.Chest + new Vec3(0, 1.2f, 0), WX.LampR, WX.LampLife); at = A.Chest; break;
                default:
                    switch (el)
                    {
                        case Wx.Metal: WxShot(A, el, f, null, foe != null ? foe.Chest : aim, WX.NeedleSpeed, WX.NeedleDmg, WX.NeedleR, WX.NeedleRange, 0, WX.NeedlePierce); break;      // 金针: 直线, 不追踪
                        case Wx.Wood: WxShot(A, el, f, foe, foe != null ? foe.Chest : aim, WX.VineSpeed, WX.VineDmg, WX.VineR, WX.VineRange, foe != null ? WX.VineHome : 0, 1); break;
                        case Wx.Fire: WxShot(A, el, f, foe, foe != null ? foe.Chest : aim, WX.FireSpeed, WX.FireDmg, WX.FireR, WX.FireRange, foe != null ? .4f : 0, 1); break;
                        case Wx.Water:
                            {
                                var B = tgt != null && tgt.Team == A.Team && tgt.Chest.DistanceTo(A.Chest) <= WX.HealRange ? tgt : A;
                                B.WxHealT = WX.HealT; B.WxHealRate = B.MaxHp * WX.HealFrac / WX.HealT; at = B.Chest; Text(B.Chest, "水润", "qi"); break;
                            }
                        case Wx.Earth: WxRaiseWall(A, foe != null ? foe.Chest : aim); break;
                        default: ok = false; break;
                    }
                    break;
            }
            if (!ok) return false;
            A.Ling -= cost; WxUse(A); A.WxCasts++; A.CastT = MathF.Max(A.CastT, .3f);
            Events.WxCast(A, el, f, at);
            if (A.IsPlayer) Events.Banner(Wuxing.Label(el, f), 1);
            return true;
        }

        /// <summary>五行诀放出的飞行物(金针/剑芒/藤蔓/火): 走飞剑的飞行、相撞、挡格规则; 一次性, 离开飞行即消散(火在消散处溅开点燃)。</summary>
        Weapon WxShot(Actor A, Wx el, WxForm f, Actor tgt, Vec3 aim, float speed, float dmg, float r, float range, float homeT, int pierce)
        {
            var w = NewWeapon(A, WeaponKind.Sword, 40, WStyle.None);
            w.Name = f == WxForm.Jianmang ? "剑芒" : el == Wx.Metal ? "金针" : el == Wx.Wood ? "藤蔓" : "火";
            w.MaxDur = float.PositiveInfinity; w.Dur = 1; w.R = r; w.Hl = r * 1.2f;
            Vec3 fwd = FacingOf(A), from = A.Chest + fwd * .7f, dir = aim - from; if (dir.LengthSq < 1e-4f) dir = fwd; dir = dir.Normalized();
            w.Pos = from; w.Dir = dir; w.State = WState.Fly; w.Team = A.Team; w.Speed = speed * A.St.Wspd; w.Life = range; w.Age = 0;
            w.Dmg = dmg * A.St.Pow; w.AtkPow = A.St.Pow; w.Hit.Clear(); w.Reflected = false; w.Passed = false; w.SlowR = false; w.DetourT = 0; w.Aimed = false;
            w.Target = null; w.TgtAct = tgt; w.Smart = tgt != null && A.Lock == tgt; w.Steer = 1;
            w.HomeT = tgt != null ? homeT * T.MISC.HOME_T_K : 0; w.HasTgtPos = tgt == null; w.TgtPos = aim;
            _wxW[w] = new WxTag { El = el, Form = f, Shot = true, Pierce = Math.Max(1, pierce) };
            Sfx("xiu"); return w;
        }

        void WxAddZone(Actor A, WxForm kind, Vec3 c, float r, float life)
        {
            var z = new WxZone { Kind = kind, C = c, R = r, Life = life, Max = life, Team = A.Team, Owner = A };
            WxZones.Add(z); Events.WxZoneStart(z);
        }

        /// <summary>一小团雾(聚云同一套云团: 遮视线; 雾都心法者在己方雾里化雾)。只用空着的云团位, 不顶掉别人的云。</summary>
        bool WxSpawnMist(Actor A, Vec3 at, float r, float life)
        {
            Mist m = null; foreach (var x in Mists) if (!x.On) { m = x; break; }
            if (m == null) return false;
            m.On = true; m.Live = false; m.Age = 0; m.C = at; m.R = r; m.R2 = r * r; m.Life = m.Max = life;
            m.Owner = A; m.Tier = A.Realm; m.Team = A.Team; m.Wd = GongfaLv(A, "wudu") > 0;
            MistN = 0; foreach (var x in Mists) if (x.On) MistN++;
            Burst(at, 0xd8d0f0, 14, 4, .7f, 1f); return true;
        }

        /// <summary>土墙: 身前 WallDist 米立一道墙(部件: 挡人挡法宝, 有耐久, 能被打穿), WallLife 秒后自己塌。</summary>
        void WxRaiseWall(Actor A, Vec3 toward)
        {
            Vec3 d = toward - A.Pos; d.Y = 0; if (d.LengthSq < .01f) d = FacingOf(A); d = d.Normalized();
            Vec3 c = A.Pos + d * WX.WallDist; float yaw = MathF.Atan2(d.X, d.Z);
            float y0 = A.Fly || !A.OnGround ? A.Pos.Y - .4f : GroundAt(c.X, A.Pos.Y + .5f, c.Z);
            float hp = WX.WallHp * StructRealmK(A);
            var s = new Structure { Id = WxWallIdBase + _wxWallN++, Kind = StructureKind.Wall, Name = Wuxing.WallName, X = c.X, Z = c.Z, Yaw = yaw, W = WX.WallW, D = WX.WallT, H = WX.WallH, Hp = hp, MaxHp = hp, State = StructState.Intact, RoofH = 0, RubbleY = y0 };
            s.Boxes.Add(new BoxCol(c.X, c.Z, WX.WallW * .5f, WX.WallT * .5f, yaw, y0, y0 + WX.WallH));
            Env.Structures.Add(s); GridUpdate(s);
            _wxWalls.Add(new WxWall { S = s, Env = Env, Life = WX.WallLife, Owner = A });
            Burst(c + new Vec3(0, 1, 0), 0xa07a48, 24, 6, .6f, 1.1f); Sfx("blink");
            Events.WxWallRaised(s, A);
        }

        void WxWallFall(WxWall wl, bool broken)
        {
            _wxWalls.Remove(wl); var s = wl.S; s.State = StructState.Destroyed; s.Hp = 0;
            if (wl.Env == Env && Env.Structures.Remove(s)) GridUpdate(s);
            Burst(new Vec3(s.X, s.RubbleY + 1, s.Z), 0xa07a48, 18, 5, .5f, .9f);
            Events.WxWallGone(s, broken);
        }

        /// <summary>挂在 DamageStructure 开头: 五行诀的土墙自己结算耐久(联机房间场景不可破坏时也能打穿)。</summary>
        bool WxWallDamage(Structure s, float dmg, Actor by)
        {
            if (_wxWalls.Count == 0 || s == null || s.Name != Wuxing.WallName) return false;
            foreach (var wl in _wxWalls)
            {
                if (wl.S != s) continue;
                if (dmg > 0) { s.Hp -= dmg; if (s.Hp <= 0) WxWallFall(wl, true); }
                return true;
            }
            return false;
        }

        /// <summary>挂在飞行法宝撞部件处: 火(放出的火、灼)打木构和器械(金)部件, 耐久伤害 ×ScorchStructK。</summary>
        float WxStructK(Weapon w, Structure s)
        {
            if (_wxW.Count == 0 || !_wxW.TryGetValue(w, out var t) || t.El != Wx.Fire || t.Form != WxForm.Plain) return 1;
            var e = Wuxing.OfPart(s); return e == Wx.Wood || e == Wx.Metal ? WX.ScorchStructK : 1;
        }

        /// <summary>挂在移动速度上: 风裹身。</summary>
        float WxMoveK(Actor A) => A.WxWindT > 0 ? WX.WindMoveK : 1;

        // ================= 附 =================
        /// <summary>把悬着的一团附到下一次出手的法宝/神通上(用掉一次, 不耗法力)。已经附着一团还没出手时不能再附。</summary>
        public bool WxImbue(Actor A)
        {
            if (!WxCanUse(A) || Mode != GameMode.Fight || A.WxEl == Wx.None || A.WxN <= 0 || A.WxDrawT > 0) return false;
            if (A.WxPend != Wx.None) { if (A.IsPlayer) Events.Hint("已附着" + Wuxing.Label(A.WxPend, A.WxPendForm) + ", 先出手", 1.2f); return false; }
            A.WxPend = A.WxEl; A.WxPendForm = A.WxForm; A.WxPendT = WX.ImbueT;
            var el = A.WxEl; var f = A.WxForm; WxUse(A); A.WxImbues++;
            Events.WxImbue(A, el, f);
            if (A.IsPlayer) Events.Hint("附" + Wuxing.Label(el, f) + ": 下一次出手", 1.2f);
            return true;
        }

        /// <summary>挂在 FireSword / FireWave 出手成功处: 有附着就附到这一件上(出手时的改动在这里做, 命中效果在 WxBodyHit)。</summary>
        void WxOnFire(Actor A, Weapon w)
        {
            if (A == null || A.WxPend == Wx.None || w == null || _wxW.ContainsKey(w)) return;      // 五行妙诀/掌诀自带一团: 附着留给下一次出手
            var el = A.WxPend; var f = A.WxPendForm; A.WxPend = Wx.None;
            var tag = new WxTag { El = el, Form = f, Pierce = f == WxForm.Jianmang ? WX.MangPierce : 0 };
            WxImbueMods(w, el, f);
            _wxW[w] = tag;
            Events.WxImbueFired(A, w, el, f);
        }

        /// <summary>附着在出手那一刻改的东西(风: 快/准; 锋锐: 伤害/磨损; 缠: 追得久; 沉: 磨损大、慢)。</summary>
        void WxImbueMods(Weapon w, Wx el, WxForm f)
        {
            switch (f)
            {
                case WxForm.Wind: w.Speed *= WX.WindSpeedK; w.Steer *= WX.WindSteerK; w.HomeT *= WX.WindSteerK; break;
                case WxForm.Jianmang: w.Dmg *= WX.SharpDmgK; w.AtkPow *= WX.SharpWearK; break;
                case WxForm.Plain:
                    if (el == Wx.Metal) { w.Dmg *= WX.SharpDmgK; w.AtkPow *= WX.SharpWearK; }
                    else if (el == Wx.Wood) w.HomeT *= WX.TangleHomeK;
                    else if (el == Wx.Earth) { w.AtkPow *= WX.HeavyWearK; w.Speed *= WX.HeavySpeedK; }
                    break;
            }
        }

        // ================= 五行妙诀(原破雾) / 五行掌诀(原破雾掌): 随心法修成, 五行养在体内 =================
        /// <summary>出手时身前悬着的一团能不能给体内五行加成: 同一行(化后同名也算, 同一人同一行化成的样子相同)才算。</summary>
        public bool WxSkillBoostable(Actor A, WxAffinity af) => A.WxEl != Wx.None && A.WxN > 0 && A.WxDrawT <= 0 && A.WxEl == af.El;

        /// <summary>
        /// 挂在 FireSword(妙诀, 拈花指除外) / FireWave(掌诀) 出手成功处: 出当前体内五行这一行(Actor.WxInnerIdx), 不吃身前那团、不抽空气(法力已在出手处照原来付过)。
        /// 阳的心法威力 ×YangPowK, 阴的带出的时长 ×YinLastK; 身前悬着同一行的元素时再提高一档(阳 ×BoostPowK 威力 / 阴 ×BoostLastK 时长), 用掉那一团一次。
        /// 妙诀带「放」的性质, 掌诀带「附」的性质。
        /// </summary>
        void WxSkillFire(Actor A, Weapon w, bool beam)
        {
            if (A == null || w == null || !WxInnerCur(A, out var af)) return;
            Wx el = af.El; WxForm f = af.Form;
            bool boost = WxSkillBoostable(A, af);
            if (boost) { WxUse(A); A.WxSkillBoosts++; }
            float k = af.Yang ? WX.YangPowK * (boost ? WX.BoostPowK : 1) : 1;
            float L = af.Yang ? 1 : WX.YinLastK * (boost ? WX.BoostLastK : 1);
            w.Dmg *= k;
            var tag = new WxTag { El = el, Form = f, Skill = true, Beam = beam, Amt = 1, Boost = boost, LastK = L };
            if (beam) tag.Pierce = f == WxForm.Jianmang ? WX.MangPierce + 1 : (f == WxForm.Plain && el == Wx.Metal ? 1 : 0);      // 放金 = 穿人
            else { WxImbueMods(w, el, f); if (f == WxForm.Jianmang) tag.Pierce = WX.MangPierce; }
            _wxW[w] = tag; A.WxSkillFires++;
            Events.WxImbueFired(A, w, el, f);
        }

        /// <summary>五行妙诀命中: 带这一行「放」的性质(放金穿人、放木定身、放水回自己的血、放火点着、放土撞飞; 风裹自己、雨幕/雾/灯火落在命中处或身边), 时长 ×LastK, 区域随量变小。</summary>
        void WxSkillBeamHit(Actor B, Weapon w, WxTag tg)
        {
            var A = w.Owner; float L = tg.LastK;
            switch (tg.Form)
            {
                case WxForm.Wind: if (A != null) A.WxWindT = MathF.Max(A.WxWindT, WX.WindT * L); break;
                case WxForm.Rain: if (A != null) WxAddZone(A, WxForm.Rain, B.Chest, WX.RainR, WX.RainLife * L); B.WxRainT = MathF.Max(B.WxRainT, WX.RainLockT * L); break;
                case WxForm.Fog: if (A != null) WxSpawnMist(A, B.Chest, WX.FogHitR, WX.FogHitLife * L); break;
                case WxForm.Lamp: if (A != null) WxAddZone(A, WxForm.Lamp, A.Chest + new Vec3(0, 1.2f, 0), WX.LampR, WX.LampLife * L); break;
                case WxForm.Plain:
                    switch (tg.El)
                    {
                        case Wx.Wood: if (!B.Fly) RootActor(B, WX.VineRoot * L); break;      // 定身只定得住脚踏实地的(腾云的定不住)
                        case Wx.Water: if (A != null) { float t = WX.HealT * L; A.WxHealT = t; A.WxHealRate = A.MaxHp * WX.HealFrac / t; } break;
                        case Wx.Fire: WxIgnite(B, WX.BurnT * L, WX.BurnDps, A); break;
                        case Wx.Earth:
                            {
                                Vec3 d = B.Pos - w.Pos; d.Y = 0; if (d.LengthSq < 1e-4f) { d = w.Dir; d.Y = 0; }
                                if (d.LengthSq > 1e-4f) B.Kb += d.Normalized() * WX.HeavyKb * 1.5f;
                                break;
                            }
                    }
                    break;
            }
            Events.WxHit(B, tg.El, tg.Form, w.Pos);
        }

        void WxTagHit(Actor B, Weapon w, WxTag tg) { if (tg.Skill && tg.Beam) WxSkillBeamHit(B, w, tg); else WxOnHit(B, w, tg); }

        // ================= 命中 =================
        /// <summary>
        /// 挂在 HookBodyHit 最前: 五行诀的飞行物自己结算; 附着的法宝先挂上本行的命中效果, 需要改伤害(湿挨金)或穿透(剑芒)时按原命中逻辑自己结算,
        /// 否则交回原逻辑(金刚杵/拈花指/幽冥刺/血蝠这些各有结算的, 只挂效果)。
        /// </summary>
        bool WxBodyHit(Actor B, Weapon w)
        {
            if (_wxW.Count == 0 || !_wxW.TryGetValue(w, out var tg)) return false;
            if (tg.Shot) { WxShotHit(B, w, tg); return true; }
            var A = w.Owner; if (A != null) A.WxImbueHits++;
            bool metal = tg.El == Wx.Metal, wetBonus = metal && B.WxWetT > 0;
            bool special = w.Bat || w.IsPestle || w.IsFinger || IsYouming(w);
            if (special || (!wetBonus && tg.Pierce <= 0)) { WxTagHit(B, w, tg); return false; }
            w.Hit.Add(B); bool wave = w.Kind == WeaponKind.Wave;
            float pool0 = B.Hp + B.Qi, full = w.Dmg * (wetBonus ? WX.WetMetalK : 1) * RealmDmgK(w.Owner, B) / B.St.Pow;
            HurtActor(B, full, w.Pos);
            if (w.IsOrb) BindActor(B, w);
            if (w.IsBeam) BindActor(B, w, T.Pofog.Bind);
            if (B.IsPlayer || PlayerOwns(w)) { DoShake(wave ? .6f : .3f); Hitstop(wave ? .12f : .07f); }
            Burst(B.Chest, Wuxing.Color(tg.El, tg.Form), 18, 10, .5f, .7f);
            WxTagHit(B, w, tg);
            if (!wave)
            {
                if (tg.Pierce > 0) { tg.Pierce--; return true; }      // 剑芒: 多穿一人
                HitDur(w, T.MISC.DUR_BODY, B.St.Pow); EndFly(w);
            }
            else WaveSpend(w, B, pool0, full);      // 掌风穿人要花力道(Sim.Weapons.cs)
            return true;
        }

        void WxShotHit(Actor B, Weapon w, WxTag tg)
        {
            w.Hit.Add(B); var A = w.Owner;
            float k = tg.El == Wx.Metal && B.WxWetT > 0 ? WX.WetMetalK : 1;
            HurtActor(B, w.Dmg * k * RealmDmgK(A, B) / MathF.Max(.1f, B.St.Pow), w.Pos);
            if (tg.El == Wx.Wood) { if (!B.Fly) RootActor(B, WX.VineRoot); }      // 藤蔓定身只定得住脚踏实地的(腾云的定不住)
            else if (tg.El == Wx.Fire) WxIgnite(B, WX.BurnT, WX.BurnDps, A);
            Burst(B.Chest, Wuxing.Color(tg.El, tg.Form), 14, 7, .45f, .6f);
            if (B.IsPlayer || PlayerOwns(w)) { DoShake(.25f); Hitstop(.05f); }
            Events.WxHit(B, tg.El, tg.Form, w.Pos);
            if (--tg.Pierce <= 0) EndFly(w);
        }

        /// <summary>附着的命中效果(每行一种)。</summary>
        void WxOnHit(Actor B, Weapon w, WxTag tg)
        {
            var A = w.Owner; float L = tg.LastK;      // 五行掌诀: 阴的心法时长 ×YinLastK; 普通附着 L = 1
            switch (tg.Form)
            {
                case WxForm.Rain: WxWet(B); B.WxRainT = WX.RainLockT * L; break;
                case WxForm.Fog: if (A != null) WxSpawnMist(A, B.Chest, WX.FogHitR, WX.FogHitLife * L); break;
                case WxForm.Lamp: B.WxLitT = MathF.Max(B.WxLitT, WX.LitT * L); Text(B.Chest + new Vec3(0, .3f, 0), "照见", "stun"); break;
                case WxForm.Plain:
                    switch (tg.El)
                    {
                        case Wx.Wood: BindActor(B, w, WX.TangleBind * L); break;
                        case Wx.Water: WxWet(B); break;
                        case Wx.Fire: WxIgnite(B, WX.ScorchT * L, WX.ScorchDps, A); break;
                        case Wx.Earth:
                            {
                                Vec3 d = B.Pos - w.Pos; d.Y = 0; if (d.LengthSq < 1e-4f) { d = w.Dir; d.Y = 0; }
                                if (d.LengthSq > 1e-4f) B.Kb += d.Normalized() * WX.HeavyKb;
                                break;
                            }
                    }
                    break;
            }
            Events.WxHit(B, tg.El, tg.Form, w.Pos);
        }

        void WxWet(Actor B)
        {
            if (B.WxBurnT > 0) { B.WxBurnT = 0; Text(B.Chest, "火灭", "qi"); }
            if (B.WxWetT <= 0) Text(B.Chest + new Vec3(0, .3f, 0), "湿", "qi");
            B.WxWetT = MathF.Max(B.WxWetT, WX.WetT);
        }

        /// <summary>点燃: 湿的人点不着。每秒伤害按点火者与目标的境界伤害系数算好存下(同飞剑命中)。</summary>
        public void WxIgnite(Actor B, float t, float dps, Actor by)
        {
            if (B == null || B.Dead || B.Gone || B.WxWetT > 0 || (by != null && B.Team == by.Team)) return;
            float v = dps * RealmDmgK(by, B) / MathF.Max(.1f, B.St.Pow);
            bool was = B.WxBurnT > 0;
            if (!was) { Text(B.Chest + new Vec3(0, .3f, 0), "着火", "hurt"); Events.WxIgnite(B); }
            B.WxBurnT = MathF.Max(B.WxBurnT, t); B.WxBurnDps = was ? MathF.Max(B.WxBurnDps, v) : v; B.WxBurnBy = by;
        }

        // ================= 状态 / 区域 / 清理 =================
        void WxStatusTick(Actor A, float dt)
        {
            if (A.WxWetT > 0) A.WxWetT -= dt;
            if (A.WxRainT > 0) { A.WxRainT -= dt; if (A.Lock != null && A.Lock.Chest.DistanceTo(A.Chest) > WX.RainLockR) A.Lock = null; }
            if (A.WxWindT > 0) A.WxWindT -= dt;
            if (A.WxLitT > 0) A.WxLitT -= dt;
            if (A.WxHealT > 0)
            {
                A.WxHealT -= dt; float h = MathF.Min(A.MaxHp - A.Hp, A.WxHealRate * dt);
                if (h > 0) { A.Hp += h; A.WxHealed += h; }
            }
            if (A.WxBurnT > 0)
            {
                if (A.WxWetT > 0) A.WxBurnT = 0;
                else if (!(A.IsPlayer && T.God))
                {
                    A.WxBurnT -= dt; float x = A.WxBurnDps * dt; if (A.WxBurnBy != null) A.WxBurnBy.WxBurnDealt += x;
                    if (A.Qi > 0) { float ab = MathF.Min(A.Qi, x); A.Qi -= ab; x -= ab; }      // 先烧护体真气; 不给受击无敌
                    A.Hp -= x;
                    if (A.Hp <= 0) { A.Hp = 0; if (A.IsPlayer) { A.Dead = true; Mode = GameMode.Dead; Events.PlayerDefeated(); } else KillActor(A); return; }
                }
            }
            for (int i = 0; i < WxZones.Count; i++)
            {
                var z = WxZones[i]; if (A.Chest.DistanceSq(z.C) > z.R * z.R) continue;
                if (z.Kind == WxForm.Rain && A.Team != z.Team)
                {
                    A.Dis = true;      // 雨幕: 神识被扰, 看不清幕外
                    if (A.Lock != null && A.Lock.Chest.DistanceSq(z.C) > z.R * z.R) A.Lock = null;
                }
                else if (z.Kind == WxForm.Lamp)
                {
                    if (A.Team == z.Team) { float h = MathF.Min(A.MaxHp - A.Hp, A.MaxHp * WX.LampHeal * dt); if (h > 0) { A.Hp += h; A.WxHealed += h; } }
                    else A.WxLitT = MathF.Max(A.WxLitT, .25f);
                }
            }
            if (A.WxLitT > 0) { A.InMist = null; A.Hid = false; if (A.ZhefuT > 0) A.ZhefuT = 0; }      // 照见: 雾里也看得见, 不能匿踪
        }

        void WxGlobal(float dt)
        {
            if (_wxW.Count > 0)
            {
                _wxTmp.Clear();
                foreach (var kv in _wxW) if (kv.Key.State != WState.Fly || Mode != GameMode.Fight || !Weapons.Contains(kv.Key)) _wxTmp.Add(kv.Key);
                foreach (var w in _wxTmp)
                {
                    var tg = _wxW[w]; _wxW.Remove(w);
                    if (tg.Skill && tg.Beam && tg.El == Wx.Fire && tg.Form == WxForm.Plain && Mode == GameMode.Fight) { WxFireSplash(w); continue; }      // 妙诀·火: 落处溅开
                    if (!tg.Shot) continue;
                    if (tg.El == Wx.Fire && tg.Form == WxForm.Plain && Mode == GameMode.Fight) WxFireSplash(w);
                    else Burst(w.Pos, Wuxing.Color(tg.El, tg.Form), 6, 3, .3f, .4f);
                    Weapons.Remove(w);
                }
            }
            for (int i = WxZones.Count - 1; i >= 0; i--) { var z = WxZones[i]; z.Life -= dt; if (z.Life <= 0 || Mode != GameMode.Fight) WxZones.RemoveAt(i); }
            for (int i = _wxWalls.Count - 1; i >= 0; i--)
            {
                var wl = _wxWalls[i];
                if (wl.Env != Env) { _wxWalls.RemoveAt(i); continue; }
                wl.Life -= dt; if (wl.Life <= 0 || Mode != GameMode.Fight) WxWallFall(wl, false);
            }
        }

        /// <summary>火溅开: 点着落处周围的敌方修士。凡人兵不受波及(五行的范围效果对凡人的杀伤不高于同威力的普通法宝; 被直接打中的照常点着)。2026-12-06</summary>
        void WxFireSplash(Weapon w)
        {
            Burst(w.Pos, 0xff6a20, 20, 6, .5f, .9f);
            foreach (var B in Actors)
                if (!B.Dead && !B.Gone && B.Team != w.Team && !IsMortalSoldier(B) && B.Chest.DistanceSq(w.Pos) <= WX.FireSplash * WX.FireSplash) WxIgnite(B, WX.BurnT, WX.BurnDps, w.Owner);
        }

        // ================= AI =================
        bool WxThreatened(Actor A) => WxIncoming(A) || WxPressed(A);

        /// <summary>有来剑: 14 米内有敌方飞行法宝正朝自己来。</summary>
        bool WxIncoming(Actor A)
        {
            foreach (var w in Weapons)
            {
                if (w.State != WState.Fly || w.Team == A.Team) continue;
                Vec3 d = A.Chest - w.Pos; float l = d.Length; if (l > 14 || l < 1e-3f) continue;
                if (d.Dot(w.Dir) / l > .5f) return true;
            }
            return false;
        }

        /// <summary>被逼近 / 被围: AiSafeR 米内有敌方修士, 或两倍距离内有两个。</summary>
        bool WxPressed(Actor A)
        {
            int near = 0;      // 被逼近 / 被围: 站着摄那一下就是送
            foreach (var B in Actors)
            {
                if (B.Dead || B.Gone || B.Team == A.Team || B.Realm <= 0 || B.Phantom || B.DecoyOf != null) continue;
                float l = B.Chest.DistanceTo(A.Chest);
                if (l < WX.AiSafeR) return true;
                if (l < WX.AiSafeR * 2 && ++near >= 2) return true;
            }
            return false;
        }

        static bool WxMelee(Actor A) => A.Loadout.Swords > 0 || A.Loadout.Pestle;

        /// <summary>
        /// AI 一步(AiWuxing 每 AiThink 秒调一次): 手里有就用; 没有时**平时不摄**, 局面里有明确的对策(WxAiCounter)且身边真有对应的来源才摄那一行(与体内五行是否同一行无关)。
        /// 摄取效率低、效果差, 停下来摄那一下的法力和时间不如出本门的招; 有对策时才值得(2026-12-06 策划定)。
        /// </summary>
        public void WxAiStep(Actor A, Actor T2)
        {
            var ai = A.Ai; if (ai == null || Mode != GameMode.Fight || Ready > 0) return;
            {
                bool ok = T2 != null && !T2.Dead && !T2.Gone && T2.Team != A.Team;
                WxAiInner(A, T2, ok, ok ? A.Chest.DistanceTo(T2.Chest) : 999);      // 体内五行有几套的(风雨楼 风/雨): 按局面切; 切换不耗法力、不占出手, 摄取中也能切
            }
            if (A.WxDrawT > 0 || A.Stagger > 0 || A.CtlW != null || A.TiaoxiT > 0 || A.MergeT > 0 || A.BloodT > 0) return;
            bool tOk = T2 != null && !T2.Dead && !T2.Gone && T2.Team != A.Team; float dT = tOk ? A.Chest.DistanceTo(T2.Chest) : 999;
            float sk = ai.Skill;
            bool hasSkill = WxInnerCur(A, out var inner) && ((A.Loadout.Pofog > 0 && !A.Loadout.Nianhua) || A.Loadout.Palm);
            bool holding = A.WxEl != Wx.None && A.WxN > 0;
            if (holding)
            {
                // 和体内五行同一行的一团留着给妙诀/掌诀吃加成(快散了才照常放/附; 火悬着耗法力, 不留); 不同行照常放/附
                // 手里这团眼下正对得上一条对策(残血要治、要立墙…)就照常用, 不留
                bool keep = hasSkill && WxSkillBoostable(A, inner) && A.WxEl != Wx.Fire && A.WxHoldT > 3 && WxAiCounter(A.WxEl, A.WxForm, WxAiSituation(A, T2, tOk, dT)) <= 0;
                if (!keep && A.ZhefuT <= 0) WxAiUse(A, T2, tOk, dT);      // 蛰伏中可以摄, 不出手
                return;
            }
            if (tOk && T2.Realm <= 0) return;      // 正对着凡人: 一剑就倒, 不值得停下来摄
            if (A.WxPend != Wx.None || Time - A.WxEmptyT < WX.AiGap || A.Ling < WX.DrawCost + WxAiKeep(A) || WxPressed(A)) return;
            var sit = WxAiSituation(A, T2, tOk, dT);
            if (!sit.Any) return;      // 平时不摄: 局面里没有对策
            bool incoming = WxIncoming(A);      // 有来剑: 只为立土墙摄, 别的都不摄
            if (incoming && !sit.Wall) return;
            if (WxRng.Next() > .35f + .5f * sk) return;
            var L = WxSources(A); if (L.Count == 0) return;
            WxSrc best = null; float bs = -99;
            foreach (var s in L)
            {
                if (s.Kind == WxSrcKind.Part && !s.Slow) continue;      // AI 不摄会掉耐久的部件(门、梯、柱、灯塔、阵眼…分不清是谁家的, 摄了会拆自家的阵、惊动守军); 只摄打不坏的部件、地面、雾、残骸
                if (s.Kind == WxSrcKind.Mist && s.Mist.Team == A.Team) continue;      // 自家的雾(邪修在里面回蓝、藏身)不去抽
                if (s.Kind == WxSrcKind.Air) continue;      // 空气那一点不值得停下来摄
                var f = WxFormOf(A, s.El);      // 摄到手会化成什么样(雾都的水化雾、心灯庙的火化灯火…), 对策按化后的效果算
                if (incoming && !(s.El == Wx.Earth && f == WxForm.Plain)) continue;
                float sc = WxAiCounter(s.El, f, sit); if (sc <= 0) continue;      // 对不上眼下对策的行不摄(同一行也不例外)
                if (WxAffinityOf(A, s.El, out _)) sc += 1.5f;      // 本行心法: 摄得快、一团次数多
                if (s.Slow) sc -= .4f;
                sc -= s.Dist / 30 + WxRng.Next() * .3f;
                if (sc > bs) { bs = sc; best = s; }
            }
            if (best != null) WxStartDraw(A, best);
        }

        /// <summary>AI 看局面: 现在有哪几条对策(WxAiCounter 用)。都复用原有的判断与门槛。</summary>
        struct WxAiSit
        {
            /// <summary>对面躲着(雾里/蛰伏), 或自己人在敌方雾里 → 灯火照见。</summary>
            public bool Hidden;
            /// <summary>自己 55% 血以下 / 治疗距离内有队友 50% 血以下 → 水团; SelfHurt = 只算自己(雾都化雾回血只回雾里的自己)。</summary>
            public bool Hurt, SelfHurt;
            /// <summary>要掩体: 被远程压着打——自己 60% 血以下, 对面 6~45 米(土墙「放」的条件里的这一半; 单是有来剑不去摄, 见 WxAiSituation), 且敌人都在墙挡得住的一面(WxOneSide)。</summary>
            public bool Wall;
            /// <summary>对面举盾, 或靠着两件以上木构部件 → 火(点着绕过盾, 火打木构 ×3)。</summary>
            public bool Covered;
            public bool Any => Hidden || Hurt || Wall || Covered;
        }

        WxAiSit WxAiSituation(Actor A, Actor T2, bool tOk, float dT) => new WxAiSit
        {
            Hidden = WxFoeHidden(A, T2),
            SelfHurt = A.Hp < A.MaxHp * .55f,
            Hurt = A.Hp < A.MaxHp * .55f || WxHurtAlly(A, .5f) != null,
            Wall = tOk && dT > 6 && dT < 45 && A.Hp < A.MaxHp * .6f && WxOneSide(A, T2),      // 被远程压着打(60% 血以下)才去摄土; 单是有来剑不算——地面/石柱摄一次 1.6 秒, 来剑不到一秒就到, 满血时见剑就停下来摄只是白白停手(驰援守阵邪修因此一局摄十几次, 同门自己破了阵)。有来剑不挡这次摄取, 摄到手后有来剑照样立墙(WxAiUse)
            Covered = tOk && (T2.ShieldUp || WxNearWood(T2.Chest, 8) >= 2),
        };

        /// <summary>
        /// 这一行(化后的样子)对不对得上眼下的对策: 返回打分, 0 = 对不上(不摄)。只用已经做了的效果:
        /// 灯火 —— 照见(对面躲雾里/蛰伏、自己人在敌雾里), 灯下回血(残血); 水 —— 水团回血(残血); 雾(雾都) —— 自家雾里回血(自己残血);
        /// 土 —— 土墙(要掩体); 火 —— 点着(对面举盾或靠着木构)。金、木、风、雨、剑芒没有对应的对策, 平时不摄。
        /// </summary>
        static float WxAiCounter(Wx el, WxForm f, WxAiSit s)
        {
            switch (f)
            {
                case WxForm.Lamp: return s.Hidden ? 3 : s.Hurt ? 2 : 0;
                case WxForm.Fog: return s.SelfHurt ? 2 : 0;
                case WxForm.Plain:
                    if (el == Wx.Water && s.Hurt) return 3;
                    if (el == Wx.Earth && s.Wall) return 2;
                    if (el == Wx.Fire && s.Covered) return 2;
                    return 0;
            }
            return 0;
        }

        /// <summary>
        /// 土墙只挡一面: 45 米内的敌方修士都在墙挡得住的那一面(和对手的方向夹角不超过墙宽在立墙距离上张开的半角, 约 40°)才值得立。
        /// 四面受敌(驰援守阵邪修被二十几名同门围着、大阵战)立一道墙挡不住, 停下来摄那 1.6 秒只是白白停手。
        /// </summary>
        bool WxOneSide(Actor A, Actor T2)
        {
            Vec3 f = T2.Pos - A.Pos; f.Y = 0; if (f.LengthSq < 1e-4f) return true; f = f.Normalized();
            float cosMax = MathF.Cos(MathF.Atan2(WX.WallW * .5f, WX.WallDist));
            foreach (var B in Actors)
            {
                if (B == T2 || B.Dead || B.Gone || B.Team == A.Team || B.Realm <= 0 || B.Phantom || B.DecoyOf != null) continue;
                Vec3 d = B.Pos - A.Pos; d.Y = 0; float l = d.Length; if (l > 45 || l < 1e-3f) continue;
                if (d.Dot(f) / l < cosMax) return false;
            }
            return true;
        }

        /// <summary>对面躲着: 锁定的对手或 30 米内的敌方修士躲在雾里(不是自家这边的雾)或蛰伏; 或自己/治疗距离内的队友身在敌方的雾里。</summary>
        bool WxFoeHidden(Actor A, Actor T2)
        {
            foreach (var B in Actors)
            {
                if (B.Dead || B.Gone || B.Realm <= 0 || B.Phantom || B.DecoyOf != null) continue;
                float d = B.Chest.DistanceTo(A.Chest);
                if (B.Team == A.Team) { if (d <= WX.HealRange && B.InMist != null && B.InMist.Team != A.Team) return true; continue; }
                if (d > 30 && B != T2) continue;
                if ((B.InMist != null && B.InMist.Team != A.Team) || B.ZhefuT > 0) return true;
            }
            return false;
        }

        /// <summary>AI 摄之前要留着的法力: 最大法力的 AiReserve; 带幽冥刺的(风雨楼)留够蓄满幽冥刺再多一成, 带判书的再加判书的法力——本门的杀招优先。</summary>
        float WxAiKeep(Actor A) => MathF.Max(WX.AiReserve * A.MaxLing, WxAiBigKeep(A));
        /// <summary>带幽冥刺的: 摄/放之后法力要够蓄一发幽冥刺(带判书再加判书一张), 跟风雨楼 AI 起蓄的门槛一致。</summary>
        float WxAiBigKeep(Actor A) => A.Loadout.Youming ? A.MaxLing * (YoumingCostK + .12f) + (A.Loadout.Panshu && T.FABAO.TryGetValue("panshu", out var F) ? F.Cost : 0) : 0;

        /// <summary>
        /// AI 切换体内五行(只有一套的不切): 每套按局面打分, 挑最高的。
        /// 风: 要追(对面在雨幕够不着的地方)、要跑(残血 / 有来剑)。雨: 对面在雨幕距离内——遮蔽、压对方锁定。
        /// 其他形(日后进阶心法)暂按 0 分, 不主动切走。
        /// </summary>
        void WxAiInner(Actor A, Actor T2, bool tOk, float dT)
        {
            int n = WxInnerCount(A); if (n < 2) return;
            bool run = A.Hp < A.MaxHp * .45f || WxThreatened(A), chase = tOk && dT > WX.RainRange;
            Wx best = Wx.None; float bs = -99;
            for (int i = 0; i < n; i++)
            {
                if (!WxInnerAt(A, i, out var a)) continue;
                float sc = a.Form == WxForm.Wind ? (run || chase ? 2 : 0) : a.Form == WxForm.Rain ? (tOk && !chase ? 1 : 0) : 0;
                if (a.El == A.WxInnerEl) sc += .25f;      // 差不多时不来回切
                if (sc > bs) { bs = sc; best = a.El; }
            }
            if (best != Wx.None && best != A.WxInnerEl) WxSetInner(A, best);
        }

        Actor WxHurtAlly(Actor A, float frac)
        {
            Actor best = null; float bq = frac;
            foreach (var B in Actors)
            {
                if (B.Dead || B.Gone || B.Team != A.Team || B.Phantom || B.DecoyOf != null || B.Realm <= 0 || B.Chest.DistanceTo(A.Chest) > WX.HealRange) continue;
                float q = B.Hp / MathF.Max(1, B.MaxHp); if (q < bq) { bq = q; best = B; }
            }
            return best;
        }

        /// <summary>p 周围 r 米内的木构部件件数(火点得着、对木构耐久 ×3; 砖石、石柱不算)。</summary>
        int WxNearWood(Vec3 p, float r)
        {
            if (Env.Structures == null || Env.Structures.Count == 0) return 0;
            int n = 0; var ids = Nearby(p.X, p.Z, r); var seen = new HashSet<Structure>();
            foreach (int id in ids) { var s = Grid.Owner[id]; if (s != null && s.State != StructState.Destroyed && Wuxing.OfPart(s) == Wx.Wood && seen.Add(s) && BoxNearest(Grid.Box[id], p).DistanceTo(p) <= r) n++; }
            return n;
        }

        void WxAiUse(Actor A, Actor T2, bool tOk, float dT)
        {
            var el = A.WxEl; var f = A.WxForm; float cost = WX.CastCost.TryGetValue(el, out var c) ? c : 5;
            bool melee = WxMelee(A), canCast = A.Ling >= cost + MathF.Max(WX.AiCastReserve * A.MaxLing, WxAiBigKeep(A)), canImbue = A.WxPend == Wx.None, late = A.WxHoldT < 3 || el == Wx.Fire;      // 火悬着就耗法力: 放不了就尽快附出去
            Vec3 lead = tOk ? T2.Chest : A.Chest;
            if (f == WxForm.Plain && el == Wx.Water)
            {
                var B = WxHurtAlly(A, .7f);
                if (B != null && B.WxHealT <= 0 && canCast) { WxCast(A, B, B.Chest); return; }
                if (late && canImbue && tOk) WxImbue(A);
                return;
            }
            if (f == WxForm.Wind)
            {
                if (canCast && (WxThreatened(A) || dT > 25 || A.Hp < A.MaxHp * .5f)) WxCast(A, A, A.Chest);
                else if (canImbue && tOk) WxImbue(A);
                return;
            }
            if (f == WxForm.Lamp)
            {
                bool hidden = WxFoeHidden(A, T2) || (tOk && T2.Hid);      // 同摄灯火的对策: 对面躲雾里/蛰伏, 或自己人在敌雾里
                if (canCast && (WxHurtAlly(A, .75f) != null || hidden)) WxCast(A, A, A.Chest);
                else if (canImbue && tOk && (late || melee)) WxImbue(A);
                return;
            }
            if (!tOk) { if (late && canImbue && el != Wx.Earth) WxImbue(A); return; }
            switch (f)
            {
                case WxForm.Rain: if (canCast && dT < WX.RainRange) WxCast(A, T2, T2.Chest); else if (canImbue && late) WxImbue(A); return;
                case WxForm.Fog: if (canCast && (WxThreatened(A) || dT < 18 || A.Hp < A.MaxHp * .5f)) WxCast(A, A, A.Chest); else if (canImbue) WxImbue(A); return;
            }
            if (el == Wx.Earth)
            {
                if (canCast && (WxThreatened(A) || A.Hp < A.MaxHp * .6f) && dT > 6 && dT < 45 && WxOneSide(A, T2)) WxCast(A, T2, T2.Chest);
                else if (canImbue && (melee || late)) WxImbue(A);
                return;
            }
            // 金 / 剑芒 / 木 / 火: 近战派偏附, 其余在射程内就放
            float range = f == WxForm.Jianmang ? WX.NeedleRange * WX.MangRangeK : el == Wx.Metal ? WX.NeedleRange : el == Wx.Wood ? WX.VineRange : WX.FireRange;
            float spd = f == WxForm.Jianmang ? WX.MangSpeed : el == Wx.Metal ? WX.NeedleSpeed : el == Wx.Wood ? WX.VineSpeed : WX.FireSpeed;
            lead = T2.Chest + T2.Vel * (dT / MathF.Max(1, spd));
            bool preferImbue = melee && canImbue && !(el == Wx.Wood && T2.RootT <= 0 && dT < 14);
            if (preferImbue) { WxImbue(A); return; }
            if (canCast && dT < range * .85f) WxCast(A, T2, lead);
            else if (canImbue && late) WxImbue(A);
        }
    }
}
