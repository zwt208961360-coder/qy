using System;
using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>喊话 / 开战 / 阵容 / 复位(startFight, cloudRoster, resetActor 等流程规则)</summary>
    public partial class Sim
    {
        // ================= 喊话 =================
        /// <summary>喊话: 全局冷却 ≥5 秒避免刷屏(force 用于剧情脚本与关键台词)。</summary>
        public bool Bark(string who, string text, bool force)
        {
            if (!force && Time - BarkLast < 5) return false;
            BarkLast = Time; Events.Bark(who, text); return true;
        }

        /// <summary>从 story2(优先)/story1 的 barks 里随机取一句; 仅战斗中有效。</summary>
        public bool BarkKey(string key, bool force)
        {
            if (Mode != GameMode.Fight) return false;
            // 第二/三章台词只取说话人此刻在场(活着)的句子, 否则别的章节会莫名冒出林霜等人的语音; 第一章(沈长老场外指点)不过滤
            var arr = PresentLines(Story3?.Bark(key)); if (arr.Count == 0) arr = PresentLines(Story2?.Bark(key));
            if (arr.Count == 0) { var a1 = Story1?.Bark(key); if (a1 != null) arr = a1; }
            if (arr.Count == 0) return false;
            if (!force && _barkKeyT.TryGetValue(key, out var last) && Time - last < BarkKeyGap(key)) return false;      // 同一类台词设最小间隔, 避免反复蹦出
            var l = arr[Rng.Int(arr.Count)]; bool ok = Bark(l.Who, l.Text, force); if (ok) _barkKeyT[key] = Time; return ok;
        }
        readonly Dictionary<string, float> _barkKeyT = new Dictionary<string, float>();
        static readonly List<DialogueLine> _noLines = new List<DialogueLine>();
        List<DialogueLine> PresentLines(List<DialogueLine> src)
        {
            if (src == null || src.Count == 0) return _noLines;
            List<DialogueLine> r = null;
            foreach (var l in src) if (SpeakerPresent(l.Who)) (r ?? (r = new List<DialogueLine>())).Add(l);
            return r ?? _noLines;
        }
        /// <summary>说话人是否在本场战斗中(活着、未离场)。</summary>
        public bool SpeakerPresent(string who)
        {
            if (string.IsNullOrEmpty(who)) return false;
            foreach (var a in Actors) if (a.Name == who && !a.Dead && !a.Gone) return true;
            return false;
        }
        static float BarkKeyGap(string key) { switch (key) { case "ally_help": return 40f; case "hurt": return 18f; case "mist": return 25f; case "win_minion": return 15f; case "puppet_hit": return 12f; default: return 8f; } }

        void RunScript()
        {
            if (Script == null) return;
            foreach (var it in Script) if (!it.Done && FightT >= it.T) { it.Done = true; Bark(it.Who, it.Text, true); }
        }

        // ================= 场景 =================
        public void LoadScene(string kind)
        {
            Env = EnvFactory != null ? EnvFactory(kind) : DefaultEnv(kind);
            ClearMists(); ResetEdgeThought();
        }

        public static WorldEnv DefaultEnv(string kind)
        {
            if (kind == "cloud") return new WorldEnv { Kind = "cloud", SpawnX = 10, SpawnZ = 6, AirOnly = true, };
            return new WorldEnv { Kind = kind, SpawnX = 0, SpawnZ = 6, AirOnly = false };
        }

        // ================= 复位 / 玩家 =================
        public void ResetActor(Actor A)
        {
            A.SkillChargeHeld = A.SkillChargeArmed = A.SkillChargePaid = false; A.SkillChargePalm = false; A.SkillChargeT = 0;
            A.MistCd = 0; A.InMist = null; A.Dis = false; A.Hid = false; A.Gone = false; A.LowBark = false; A.Invuln = 0; A.ShieldUp = false; A.ShieldT = 9; A.ShieldCd = 0; A.Grace = 0;
            A.WaveCd = 0; A.BlinkCd = 0; A.MergeT = 0; A.MergeMax = 0; A.MergeDir = Vec3.Zero; A.MergeHit.Clear(); A.BloodDashT = 0; A.BloodDashDir = Vec3.Zero; A.SwordCd = 0; A.CastT = 0; A.Stagger = 0; A.Dashing = false; A.Dead = false; A.Vy = 0; A.OnGround = true; A.Fly = false; A.ManaLock = 0; A.Dry = false;
            A.Mslow = false; A.Mheal = false; A.Bind = 0; A.BeamCd = 0; A.PalmCd = 0; A.RecallSlow = 0; A.QiHitT = -99; A.QiConv = 0; A.TiaoxiT = 0; ResetXSkill(A); A.CtlW = null; A.Lock = null; A.LmbDown = false; A.LmbT = 0; A.LmbHandled = false;
            A.Vel = Vec3.Zero; A.Kb = Vec3.Zero; A.Hp = A.MaxHp; A.Ling = A.MaxLing; A.Qi = A.MaxQi; A.DefKind = DefKind.Sword;
            foreach (var w in Weapons)
                if (w.Owner == A)
                {
                    w.State = w.Kind == WeaponKind.Wave ? WState.Idle : WState.Orbit; w.Team = A.Team; w.Reflected = false; w.Ctl = null; w.Tint = false; w.SlowR = false;
                    w.Dur = w.MaxDur; w.Broken = false; w.RepairT = 0; w.HitT = -99; w.VisualScale = 1; w.Hit.Clear();
                }
            foreach (var o in new[] { A.Def.Shield, A.Def.Jade, A.Def.Qi }) { o.Dur = o.MaxDur; o.Broken = false; o.RepairT = 0; o.HitT = -99; o.Pulse = 0; }
            A.GuardAim = null; A.MeleeCd = 0; A.SlashT = 0; A.NPerfect = 0; A.NBlock = 0;
        }

        /// <summary>创建主角陆沉(筑基初期, 仅有青云心法1)。</summary>
        public Actor CreatePlayer(string name = "陆沉")
        {
            var s = new ActorSpec { IsPlayer = true, Team = Team.Player, Kind = "player", Name = name, Realm = Tuning.R_JIDI, Stage = 0, HbR = .38f };
            s.Gongfa.Add(new GongfaLv("qingyun", 1));
            var P = CreateActor(s); P.Pos = new Vec3(0, 0, 7); return P;
        }

        /// <summary>第二章开场的主角: 筑基后期 + 青云心法≥2, 保留玩家已学并装备的功法。</summary>
        public void Ch2Player(Actor P)
        {
            P.Realm = Tuning.R_JIDI; P.Stage = 2;
            int i = P.Gongfa.FindIndex(x => x.Id == "qingyun");
            if (i < 0) P.Gongfa.Add(new GongfaLv("qingyun", 2)); else P.Gongfa[i] = new GongfaLv("qingyun", Math.Max(P.Gongfa[i].Lv, 2));
        }

        // ================= 敌人 / 阵容 =================
        public Actor SpawnEnemy(string kind, int realm, int stage, Vec3 at)
        {
            bool boss = kind == "zhaoling";
            var s = new ActorSpec
            {
                Kind = kind, Name = boss ? "赵凌" : "试炼木傀儡", Team = Team.Enemy, Realm = realm, Stage = stage, HbR = .5f, Look = boss ? "zhaoling" : "puppet",
                Loadout = boss ? new Loadout { Swords = T.SLOTS.Sword } : new Loadout { Swords = 2, Guard = true, Jade = false, Blink = false, Wave = false },
                Ai = new AiState { Skill = boss ? StoryTune.ZhaolingSkill : StoryTune.PuppetSkill, Sense = boss, CanFly = boss && T.REALMS[realm].Fly, Want = boss ? 9 : 11, AtkMin = boss ? 1.5f : 2.4f, AtkMax = boss ? 3.0f : 3.6f, WaveP = boss ? .18f : 0, DefP = boss ? 1 : .1f, WantFly = boss },
            };
            if (boss) s.Gongfa.Add(new GongfaLv("qingyun", 2));      // 赵凌修有青云心法二层 —— 主角也能得到
            var e = CreateActor(s);
            e.Pos = new Vec3(at.X, FloorAt(at.X, at.Z), at.Z); e.Phase2 = false;
            if (AirOnly) { e.Fly = true; e.OnGround = false; e.Pos.Y += 6; e.Ai.CanFly = true; }
            UpdateBoxes(e); return e;
        }

        public Actor SpawnUnit(ActorSpec d)
        {
            var e = CreateActor(d); e.Pos = new Vec3(d.X, d.Y, d.Z); e.Yaw = MathF.PI;
            if ((d.Fly || AirOnly) && T.REALMS[e.Realm].Fly) { e.Fly = true; e.OnGround = false; e.Vel.Y = 0; }
            UpdateBoxes(e); return e;
        }

        /// <summary>第二章·云海群战阵容: 林霜(同伴) vs 魇雾真人; 陆沉 vs 血影 + 鬼手。技能: 林霜.9 魇雾.9 血影.7 鬼手.65</summary>
        public List<ActorSpec> CloudRoster()
        {
            float sx = Env.SpawnX, sz = Env.SpawnZ;
            Vec3 Spot(float x, float z, float up)
            {
                if (AirOnly) return new Vec3(x, MathF.Max(Env.TerrainH(x, z), -6) + up, z);
                for (float t = 0; t <= 1.001f; t += .08f) { float px = MathUtil.Lerp(x, sx, t), pz = MathUtil.Lerp(z, sz, t); if (Env.Walkable(px, pz)) return new Vec3(px, MathF.Max(FloorAt(px, pz), -6) + up, pz); }
                return new Vec3(sx, MathF.Max(FloorAt(sx, sz - 6), -6) + up, sz - 6);
            }
            bool ao = AirOnly;
            var Lp = Spot(sx + 3.5f, sz - .5f, ao ? 8 : 0); var Bp = Spot(sx - 3, sz - 27, ao ? 14 : 8); var Xp = Spot(sx + 7, sz - 19, ao ? 6 : 0); var Gp = Spot(sx - 8, sz - 22, ao ? 11 : 3);
            var full = new Loadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true, Mist = true, Palm = true, Pofog = 2 };      // 破雾掌: 青云为对抗雾都所创, 多年交战正邪都已习得
            var evilFull = new Loadout { Swords = 3, Guard = true, Jade = false, Qi = true, Blink = true, Wave = true, Mist = true, Blood = true };
            var list = new List<ActorSpec>();
            var lin = new ActorSpec { Kind = "lin", Name = "林霜", Team = Team.Player, Realm = 2, Stage = StoryTune.CloudLinStage, Loadout = full, Fly = true, Look = "lin", X = Lp.X, Y = Lp.Y, Z = Lp.Z, HbR = .5f,
                Ai = new AiState { Skill = StoryTune.CloudLinSkill, Sense = true, CanFly = true, Want = 12, AtkMin = 1.3f, AtkMax = 2.5f, Aggr = 1.1f, WaveP = .22f, PalmP = .4f, DefP = 1, Prefer = "yanwu", Cover = true } };
            lin.Gongfa.Add(new GongfaLv("qingyun", StoryTune.CloudLinQingyunLv)); lin.Gongfa.Add(new GongfaLv("duanti", StoryTune.CloudLinDuantiLv)); lin.Gongfa.Add(new GongfaLv("juyun", 2)); list.Add(lin);
            var ly = evilFull.Clone(); ly.Swords = 0; ly.Orb = 2; ly.Wave = false; ly.Pofog = 2; ly.Palm = true;
            var yan = new ActorSpec { Kind = "yanwu", Name = "魇雾真人", Team = Team.Enemy, Realm = 2, Stage = StoryTune.CloudYanwuStage, Loadout = ly, Fly = true, Evil = true, Look = "yanwu", X = Bp.X, Y = Bp.Y, Z = Bp.Z, HbR = .5f,
                Ai = new AiState { Skill = StoryTune.CloudYanwuSkill, Sense = true, CanFly = true, Want = 14, AtkMin = 1.4f, AtkMax = 2.8f, WaveP = 0, BeamP = .9f, PalmP = .3f, DefP = 1, Prefer = "lin", MistUse = true } };
            yan.Gongfa.Add(new GongfaLv("wudu", 2)); list.Add(yan);
            var xue = new ActorSpec { Kind = "xueying", Name = "血影", Team = Team.Enemy, Realm = 1, Stage = StoryTune.CloudXueyingStage, Evil = true, Look = "xueying", X = Xp.X, Y = Xp.Y, Z = Xp.Z, HbR = .5f,
                Loadout = new Loadout { Swords = 0, Orb = StoryTune.CloudMinionOrbs, Pofog = StoryTune.CloudXueyingPofog, Guard = true, Jade = false, Qi = true, Blink = true, Wave = false, Mist = false, Blood = true },
                Ai = new AiState { Skill = StoryTune.CloudXueyingSkill, Sense = true, CanFly = true, Want = 7, AtkMin = 1.8f, AtkMax = 3.2f, Aggr = 1.1f, WaveP = 0, BeamP = .9f, DefP = .7f, Prefer = "player" } };
            xue.Gongfa.Add(new GongfaLv("xuesha", 1)); xue.Gongfa.Add(new GongfaLv("wudu", 1)); list.Add(xue);
            var gui = new ActorSpec { Kind = "guishou", Name = "鬼手", Team = Team.Enemy, Realm = 1, Stage = StoryTune.CloudGuishouStage, Evil = true, Fly = true, Look = "guishou", X = Gp.X, Y = Gp.Y, Z = Gp.Z, HbR = .5f,
                Loadout = new Loadout { Swords = 0, Orb = StoryTune.CloudMinionOrbs, Palm = StoryTune.CloudGuishouPalm, Guard = false, Jade = false, Qi = true, Blink = false, Wave = false, Mist = false, Blood = true },
                Ai = new AiState { Skill = StoryTune.CloudGuishouSkill, Sense = false, CanFly = true, Want = 12, AtkMin = 1.2f, AtkMax = 2.4f, WaveP = 0, PalmP = .5f, DefP = .6f, Prefer = "player" } };
            gui.Gongfa.Add(new GongfaLv("wudu", 1)); if (StoryTune.CloudGuishou) list.Add(gui);
            return list;
        }

        /// <summary>第三章出场邪修人数: 五名筑基, 全部在血池大阵内(前三名带羽灯, 后两名带控水珠)。</summary>
        public const int TownRaiderN = 5, TownYudengN = 3;
        /// <summary>出生圈: 血池池沿(半径约 13)之外、阵罩(R=22)内缩 4 米之内。</summary>
        public const float TownSpawnRMin = 14f, TownSpawnRMax = FormationR - 4f;

        /// <summary>第三章: 五名筑基邪修(三名羽灯 + 两名控水珠), 全部生在血池大阵内; 三分钟内不破阵则齐齐突破结丹(Sim.Formation.cs)。</summary>
        public List<ActorSpec> TownBloodRoster()
        {
            var list = new List<ActorSpec>();
            string[] names = { "血池邪修", "炼魂邪修", "黑袍邪修", "血祭邪修", "守阵邪修" };
            int[] stages = { 3, 2, 1, 3, 2 };
            float a0 = Rng.Next() * 6.283f;
            for (int i = 0; i < TownRaiderN; i++)
            {
                // 阵内随机点: 五人大致均分一圈(各自扇区内随机), 避开池面, 找可走的地面
                float x = 0, z = 0;
                for (int k = 0; k < 12; k++)
                {
                    float a = a0 + i * (6.283f / TownRaiderN) + Rng.Range(-.45f, .45f), r = Rng.Range(TownSpawnRMin, TownSpawnRMax);
                    x = MathF.Sin(a) * r; z = MathF.Cos(a) * r;
                    if (Env == null || Env.Walkable(x, z)) break;
                }
                bool yudeng = i < TownYudengN;
                var L = yudeng
                    ? new Loadout { Swords = 0, Orb = 0, Pofog = 2, Guard = true, Jade = false, Qi = true, Blink = true, Wave = false, Mist = true, Palm = true, Blood = true, Yudeng = true }      // 羽灯: 幻出两只鸟妖缠斗, 自己放破雾/破雾掌
                    : new Loadout { Swords = 0, Orb = 2, Pofog = 2, Guard = true, Jade = false, Qi = true, Blink = true, Wave = false, Mist = true, Blood = true };      // 控水珠(雾都)
                var e = new ActorSpec { Kind = "town_raider", Name = names[i], Team = Team.Enemy, Realm = 1, Stage = Math.Min(stages[i], StoryTune.TownRaiderStageMax), Evil = true, Fly = true, Look = "xueying", HbR = .46f, X = x, Y = 3 + i * .8f, Z = z,
                    Loadout = L,
                    Ai = new AiState { Skill = StoryTune.TownRaiderSkill, Sense = true, CanFly = true, WantFly = true, Want = 8, AtkMin = 1.9f, AtkMax = 3.1f, Aggr = 1f, WaveP = 0, BeamP = StoryTune.TownRaiderBeamP, PalmP = yudeng ? .3f : 0, DefP = .7f, MistUse = true, Prefer = "player", YudengP = yudeng ? .8f : 0 } };
                e.Gongfa.Add(new GongfaLv("wudu", StoryTune.TownRaiderGongfa)); list.Add(e);
            }
            return list;
        }

        // ================= 就地切磋(自愿开战, 不换场景) =================
        public Action<bool> OnSparEnd;
        /// <summary>在当前场景里、玩家面前开一场切磋(kind: puppet / zhaoling)。只能在 Town 模式发起。</summary>
        public bool StartSpar(string kind)
        {
            var P = Player; if (P == null || Mode != GameMode.Town || P.Dead) return false;
            RemoveEnemies(); EnsurePools(P); FightKind = kind; Sandbox = true; Spar = true; Group = false;
            float yaw = P.Yaw; float dx = MathF.Sin(yaw), dz = MathF.Cos(yaw), x = P.Pos.X + dx * 16, z = P.Pos.Z + dz * 16;
            for (float t = 1; t > 0 && !Env.Walkable(x, z); t -= .1f) { x = P.Pos.X + dx * 16 * t; z = P.Pos.Z + dz * 16 * t; }
            SpawnEnemy(kind, P.Realm, kind == "zhaoling" ? Math.Min(3, P.Stage + 1) : 0, new Vec3(x, 0, z));
            P.Hp = P.MaxHp; P.Ling = P.MaxLing; P.Qi = P.MaxQi; P.Q = null; P.ShieldHeld = P.JadeHeld = P.QiHeld = false; Assist = GongfaLv(P, "guanwei") > 0;
            HasFoes = true; EAlive = Count(Team.Enemy); EndT = 1.5f; Mode = GameMode.Fight; Ready = .6f; FightT = 0; BarkLast = -99; Script = null;
            return true;
        }
        /// <summary>结束切磋回到自由模式(胜利/认输/战败后复活)。</summary>
        public void EndSpar(bool won)
        {
            var P = Player; Spar = false; Sandbox = false; RemoveEnemies(); Weapons.RemoveAll(w => w.Owner != null && !w.Owner.IsPlayer);
            if (P != null) { bool fly = P.Fly; Vec3 pos = P.Pos; ResetActor(P); P.Pos = pos; P.Fly = fly && P.St.CanFly; P.OnGround = !P.Fly; P.Q = null; Assist = false; }
            Mode = GameMode.Town; OnSparEnd?.Invoke(won);
        }

        // ================= 开战 =================
        /// <summary>剧情战斗: puppet / zhaoling / cloudgroup / town_blood_pit。</summary>
        public void StartFight(string kind, bool sandbox = false)
        {
            if (StartTowerFight(kind)) return;     // 试剑塔 tower_N(Sim.Tower.cs); 其他战斗: 退出试剑塔(换回陆沉)
            if (StartHuntFight(kind)) return;      // 正道第四章·围猎撼山兕(见 Sim.Hunt.cs); 其他战斗: 退出围猎状态
            if (StartRescueFight(kind)) return;    // 正道第五章·驰援 锁龙涧破阵(见 Sim.Rescue.cs); 其他战斗: 退出
            if (StartGuanxingFight(kind)) return;  // 正道第六章·酣战 观星楼(见 Sim.Guanxing.cs); 其他战斗: 退出
            if (StartEvilFight(kind)) return;      // 邪道线两章(见 Sim.Evil.cs)
            var P = Player; FightKind = kind; Sandbox = sandbox;
            bool group = kind == "cloudgroup", townFight = kind == "town_blood_pit"; string want = townFight ? "mortal_town" : group ? "cloud" : (sandbox ? SandboxScene ?? "plaza" : "plaza");
            RemoveEnemies();
            if (Env.Kind != want) LoadScene(want);
            ResetEdgeThought();
            if (!sandbox) { if (group) Ch2Player(P); else if (townFight) { P.Realm = 2; P.Stage = 0; } else { P.Realm = Tuning.R_JIDI; P.Stage = 0; } EnemyRealm = Tuning.R_JIDI; }
            ApplyRealm(P);
            float sx = Env.SpawnX, sz = Env.SpawnZ;
            if (group) foreach (var d in CloudRoster()) SpawnUnit(d);
            else if (townFight) foreach (var d in TownBloodRoster()) SpawnUnit(d);
            else SpawnEnemy(kind, sandbox ? EnemyRealm : Tuning.R_JIDI, kind == "zhaoling" ? (sandbox ? 3 : StoryTune.ZhaolingStage) : (sandbox ? 0 : StoryTune.PuppetStage), new Vec3(sx, 0, sz - 15));
            ResetActor(P); P.Q = null; P.ShieldHeld = P.JadeHeld = P.QiHeld = false; Assist = GongfaLv(P, "guanwei") > 0;
            P.Pos = new Vec3(sx, FloorAt(sx, sz), sz); P.Yaw = MathF.PI; P.Input.CamYaw = 0; P.Input.CamPitch = -.12f;
            if (AirOnly) { P.Fly = true; P.OnGround = false; P.Pos.Y += 4; }
            UpdateBoxes(P);
            Group = group; HasFoes = true; EAlive = Count(Team.Enemy); EndT = 1.8f;
            Mode = GameMode.Fight; Ready = sandbox ? .5f : 2.0f; FightT = 0; BarkLast = -99; Script = null;
            if (group || townFight)
            {
                var sc = new List<ScriptedBark>(); var b = group ? Story2 : Story3;
                var st = b?.Bark("start"); if (st != null) for (int i = 0, n = 0; i < st.Count; i++) { if (townFight && st[i].Who == "血羽妖禽") continue; sc.Add(new ScriptedBark { T = .5f + n++ * 2.6f, Who = st[i].Who, Text = st[i].Text }); }      // 废城已无血羽妖禽: 跳过它的台词
                var mi = b?.Bark(group ? "minion" : "enemy"); if (mi != null) for (int i = 0; i < mi.Count; i++) sc.Add(new ScriptedBark { T = 6.5f + i * 3, Who = mi[i].Who, Text = mi[i].Text });
                Script = sc;
            }
            SetupTownFight(townFight);      // 废城: 复原建筑、布置凡人与藏起来的师弟(Sim.Town.cs)
        }

        /// <summary>按倍率缩放气血上限并回满(关卡难度用; 1 = 不变)。</summary>
        public static void StoryScaleHp(Actor A, float k)
        {
            if (A == null || MathF.Abs(k - 1) < 1e-4f) return;
            A.MaxHp = MathF.Max(1, MathUtil.JsRound(A.MaxHp * k)); A.Hp = A.MaxHp;
        }
    }

    /// <summary>
    /// 剧情关卡(正道第 1–3 章、邪道第 1–3 章)的难度旋钮: 目标是普通玩家胜率约五五开。
    /// 测法: CoreTests/Tests/LevelWinRateTests.cs(主角交给 AiBrain 技能 .7 代打, 每关 ≥40 局), 数据见 Docs/BALANCE_REPORT.md 第 7 节。
    /// 只影响对应关卡的敌我配置(技能/小境界/气血倍率/人数/计时), 不动全局战斗公式与 Tuning 表。
    /// </summary>
    public static class StoryTune
    {
        // ---- 正道第一章 · 试炼木傀儡 / 赵凌(plaza) ----
        // 2026-12-04 五五开调整(旧值见注释; 每关测得胜率见 BALANCE_REPORT 第 7 节)
        // 同境界白板一致(2026-12-04 二次调整): 第 1–3 章、邪道第 1/3 章不再有修士的气血倍率(已删 PuppetHpK / ZhaolingHpK / CloudFoeHpK / CloudAllyHpK /
        // TownRaiderHpK / AmbushHpK / AmbushHeroHpK / PalaceBossHpK / PalacePursuerHpK / PalaceHeroHpK 与 ApplyStoryTune), 难度只来自下列设定内的旋钮。
        public static float PuppetSkill = .55f; public static int PuppetStage = 0;      // 旧 skill .1(玩家胜 99%)
        public static float ZhaolingSkill = .59f; public static int ZhaolingStage = 3;      // 筑基圆满(与沈长老台词一致; 旧 后期 2 + skill .6)
        // ---- 正道第二章 · 云海群战(林霜 vs 魇雾真人; 陆沉 vs 血影 + 鬼手) ----
        public static float CloudLinSkill = .9f, CloudYanwuSkill = .9f, CloudXueyingSkill = .7f, CloudGuishouSkill = .65f;
        /// <summary>小境界(台词只说"结丹 / 两个筑基"): 林霜 / 魇雾真人 / 血影 / 鬼手; 林霜的青云心法 / 锻体诀层数。</summary>
        public static int CloudLinStage = 1, CloudYanwuStage = 0, CloudXueyingStage = 3, CloudGuishouStage = 2, CloudLinQingyunLv = 3, CloudLinDuantiLv = 2;
        /// <summary>鬼手是否出场(false = 陆沉只对血影一人)。</summary>
        public static bool CloudGuishou = true;
        /// <summary>血影 / 鬼手各带几颗控水珠。</summary>
        public static int CloudMinionOrbs = 2;
        /// <summary>血影的破雾(0 = 不带; 破雾是他对陆沉的主要伤害来源)。</summary>
        public static int CloudXueyingPofog = 0;      // 旧 2
        /// <summary>鬼手是否带破雾掌。</summary>
        public static bool CloudGuishouPalm = false;      // 旧 true
        // ---- 正道第三章 · 血池大阵(陆沉结丹初期 vs 五名筑基邪修) ----
        public static float TownRaiderSkill = .45f;      // 旧 .68(玩家胜约 4%)
        /// <summary>血池每秒为池中邪修回复的气血比例(原 Sim.FormationHealK = .06)。</summary>
        public static float TownHealK = .035f;
        /// <summary>邪修出破雾的倾向(AiState.BeamP; 破雾是他们对陆沉的主要伤害)。</summary>
        public static float TownRaiderBeamP = .1f;      // 旧 .9 → .2(有 HpK 时) → .1
        /// <summary>邪修小境界上限(名单为 圆满/后期/中期/圆满/后期; 台词只说"五名筑基邪修", 现全为筑基初期) / 雾都功法层数(旧 2)。</summary>
        public static int TownRaiderStageMax = 0, TownRaiderGongfa = 1;
        // ---- 邪道第一章 · 山道截杀(韩松 / 苏芷) ----
        public static float AmbushHanSkill = .4f, AmbushSuSkill = .4f;      // 旧 skill .55/.6(玩家胜 18%, 多为有人跑掉)
        /// <summary>目标与墨寒水平相距超过此值(已察觉后)即算跑掉。</summary>
        public static float AmbushEscapeR = 110f;
        /// <summary>本章墨寒: 筑基后期(2, 设定与开场独白一致) / 风雨楼功法层数。</summary>
        public static int AmbushHeroStage = 2, AmbushHeroGongfa = 2;
        /// <summary>韩松 / 苏芷开场出现在南段山道上的 z(岔口 z = 0, 墨寒伏在 z ≈ 18 的西坡; 旧 118)。</summary>
        public static float AmbushStartZ = 118f;
        /// <summary>血羽鸦(结丹妖禽同伴, 与第二 / 三 / 四章同一数值)随墨寒设伏, 专盯苏芷。无它时一人缠斗、另一人必跑掉(去掉 AmbushHpK 后约 23%)。</summary>
        public static bool AmbushCrow = true;
        // ---- 邪道第二章 · 夜袭灵光寺(明灯禅师 + 林川/秦岳/白露; 墨寒 + 血羽鸦) ----
        // 同境界白板一致: 本章不再有修士的气血 / 法力 / 真气倍率(已删 TempleMonkHpK / TempleDiscipleHpK / TempleMonkQiK / TempleHeroHpK, 以及明灯禅师的 BOSS_LING_K)。
        /// <summary>明灯禅师的 AI 水平; 三名青云弟子(林川 / 秦岳 / 白露, 总在场)的 AI 水平(原设计 .55 / .6 / .65); 血羽鸦(妖禽, 非修士)气血倍率。</summary>
        public static float TempleMonkSkill = .5f, TempleLinchuanSkill = .55f, TempleQinyueSkill = .6f, TempleBailuSkill = .65f, TempleCrowHpK = 1f;        /// <summary>明灯禅师境界: 结丹中期(与设定、台词一致)。</summary>
        public static int TempleMonkRealm = 2, TempleMonkStage = 1;
        /// <summary>明灯禅师心灯录层数 / 是否高级心灯录(狮子吼大范围)。</summary>
        public static int TempleMonkGongfa = 3; public static bool TempleMonkAdv = false;
        /// <summary>明灯禅师是否带破雾掌 / 金刚杵(法宝)。</summary>
        public static bool TempleMonkPalm = true, TempleMonkPestle = false;
        /// <summary>心灯(建筑)耐久倍率。</summary>
        public static float TempleLampHpK = 1f;
        /// <summary>本章墨寒的小境界(0 = 结丹初期) / 风雨楼心法层数(≥4 = 高级); 血羽鸦(妖禽)小境界 / 法珠数。</summary>
        public static int TempleHeroStage = 0, TempleHeroGongfa = 4, TempleCrowStage = 0, TempleCrowOrbs = 4;
        // ---- 邪道第三章 · 古修洞府(顾长风; 三名追兵) ----
        public static float PalaceBossSkill = .6f, PalacePursuerSkill = .8f;      // 旧 .95
        /// <summary>
        /// 顾长风: 结丹圆满(与台词一致); 三名追兵: 筑基(台词已改为"三名正道筑基")。
        /// 追兵若为结丹, 墨寒(听雨诀气血减半)在结丹同境界伤害 ×2.5 下几无胜算(实测 3%), 故追兵用筑基。
        /// </summary>
        public static int PalaceBossRealm = 2, PalaceBossStage = 3, PalacePursuerRealm = 1;
        /// <summary>顾长风的飞剑数(旧 3) / 是否带剑气、破雾掌 / 青云心法层数(≥4 = 高级: 合剑齐射)。</summary>
        public static int PalaceBossSwords = 2, PalaceBossQingyunLv = 5;
        /// <summary>三名追兵的门派功法层数。</summary>
        public static int PalacePursuerGongfa = 2;
        /// <summary>顾长风的青云锻体诀层数(气血; 旧 3, 他主修剑法不修体术); 血羽鸦(结丹妖禽, 墨寒的同伴)随墨寒入洞府。</summary>
        public static int PalaceBossDuantiLv = 0; public static bool PalaceCrow = true;
        /// <summary>本章墨寒的小境界(结丹中期) / 风雨楼功法层数(4 = 高级, 与灵光寺、断云谷一致; 旧 3)。</summary>
        public static int PalaceHeroStage = 1, PalaceHeroGongfa = 4;
        /// <summary>太虚禁制耐久倍率(基数 PalacePlan.SealMaxHp)。</summary>
        public static float PalaceSealHpK = 1f; public static bool PalaceBossWave = true, PalaceBossPalm = true;
    }
}
