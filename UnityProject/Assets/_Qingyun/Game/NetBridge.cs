using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;
using Qingyun.Net;
using Qingyun.Net.Wire;
using CLoadout = Qingyun.Core.Loadout;
using CGongfa = Qingyun.Core.GongfaLv;
using CTeam = Qingyun.Core.Team;
using RoomOptions = Qingyun.Net.Wire.RoomOptions;

namespace Qingyun.Game
{
    /// <summary>
    /// 联机桥: 房主持有真实 Sim(权威), 客人持有"镜像 Sim"(仅作容器供 WorldView 渲染)。
    /// 实现 INetTeamGameBridge(3v3)与基础 INetGameBridge(合作/对战)。
    /// 武器 id = 角色 id * 16 + 规范槽位序号(飞剑/控水珠/破雾/剑气/破雾掌); 快照只含非袖中/非闲置的武器。
    /// </summary>
    public sealed class GameNetBridge : INetTeamGameBridge
    {
        readonly GameApp _app; Sim S { get { return _app.Sim; } }
        bool _host; NetGameMode _mode; ulong _localId;
        readonly Dictionary<ulong, Actor> _byClient = new Dictionary<ulong, Actor>();
        readonly Dictionary<int, string> _names = new Dictionary<int, string>();
        readonly Dictionary<int, PlannedActor> _plan = new Dictionary<int, PlannedActor>();
        readonly Dictionary<Actor, int> _respawnLeft = new Dictionary<Actor, int>();
        readonly Dictionary<Actor, float> _deadT = new Dictionary<Actor, float>();
        readonly Dictionary<Actor, PlannedActor> _planOf = new Dictionary<Actor, PlannedActor>();
        readonly Dictionary<ulong, ushort> _btnPrev = new Dictionary<ulong, ushort>();
        readonly Dictionary<ulong, float> _yawPrev = new Dictionary<ulong, float>();
        readonly Dictionary<Actor, int> _kills = new Dictionary<Actor, int>(), _deaths = new Dictionary<Actor, int>();
        readonly Dictionary<Actor, float> _dmg = new Dictionary<Actor, float>();
        readonly Dictionary<Actor, bool> _wasDead = new Dictionary<Actor, bool>();
        readonly Dictionary<Actor, float> _lastHp = new Dictionary<Actor, float>();
        RoomOptions _opt = new RoomOptions(); bool _team; bool _over;
        readonly List<string> _pendingActs = new List<string>(); ushort _actSeq;
        float _timer; Actor _spectate;
        // 角色外观 id(快照 ActorState.Kind): 只能在末尾追加, 不能改顺序。未知 kind 发 7(fighter)。
        static readonly string[] Kinds = { "player", "lin", "zhaoling", "puppet", "yanwu", "xueying", "guishou", "fighter", "npc", "blood_bird", "phantom" };

        public GameNetBridge(GameApp app) { _app = app; }

        // ------------------------------------------------------------ 生命周期
        public void OnModeStart(NetModeStartInfo info)
        {
            _host = info.IsHost; _mode = info.Mode; _localId = info.LocalClientId; _team = info.Mode == NetGameMode.Arena3v3; _over = false;
            _byClient.Clear(); _names.Clear(); _plan.Clear(); _respawnLeft.Clear(); _deadT.Clear(); _planOf.Clear(); _kills.Clear(); _deaths.Clear(); _dmg.Clear(); _wasDead.Clear(); _lastHp.Clear(); _spectate = null;
            _pendingActs.Clear();
            var app = _app; app.Dev.Open = false; app.Ctl.InputBlocked = false; app.Hud.BigMessage = ""; app.Hud.TopText = ""; app.Hud.ShowGongfa = false;
            if (Net.NetBootstrap.Runtime != null && Net.NetBootstrap.Runtime.Lobby != null) Net.NetBootstrap.Runtime.Lobby.Visible = false;
            app.NewSim(); var sim = app.Sim; var p0 = sim.Player; if (p0 != null) sim.RemoveActor(p0);
            app.Phase = Phase.Net; app.StepSim = _host; app.LocalOverride = null;
            string scene = _mode == NetGameMode.Duel ? "plaza" : "cloud";
            sim.LoadScene(scene);
            sim.Mode = GameMode.Fight; sim.Ready = _host ? 1.0f : 0f; sim.HasFoes = false; sim.Sandbox = false; sim.Assist = true;
            app.Ev.Silent = _host; app.Ev.NetOut = _host ? new List<NetEvent>() : null;
            app.Ctl.OnAct = QueueAct; app.Ctl.NoSense = false;
            app.Ctl.SetCursor(true); app.Rig.Snap = true;
        }

        public void OnModeEnd(NetEndReason reason, string text)
        {
            var app = _app; app.Ctl.OnAct = null; app.Ctl.NoSense = false; app.Ev.Silent = false; app.Ev.NetOut = null;
            app.NewSim(); app.ToTitle(); app.Hud.ShowHint(string.IsNullOrEmpty(text) ? "对局结束" : text, 4f);
            var rt = Net.NetBootstrap.Runtime; if (rt != null && rt.Lobby != null && reason != NetEndReason.GameOver) rt.Lobby.Visible = true;
        }

        void QueueAct(string a) { _pendingActs.Add(a); }

        // ------------------------------------------------------------ 房主: 生成
        // 门派: 房间配置里本方门派(Catalog.SectIds 下标) -> Core Sects id
        static string SectOf(PlannedActor p) { return Catalog.SectId(p.Sect); }
        // 门派功法层数按境界: 凡人 1 层, 筑基 2 层, 结丹及以上 3 层
        static int SectGongfaLv(int realm) { return realm <= 0 ? 1 : realm == 1 ? 2 : 3; }

        ActorSpec SpecFromPlan(PlannedActor p, bool forMirror)
        {
            // 法宝/功法/正邪/配色全部按本方门派(含 AI 补位); 境界仍取座位生效配置(统一修为已套用)
            var L = p.Loadout; string sect = SectOf(p); bool evil = Sects.IsEvil(sect);
            var cl = Sects.LoadoutOf(sect);
            var spec = new ActorSpec { IsPlayer = !p.IsAi, Team = p.Team == 0 ? CTeam.Player : CTeam.Enemy, Kind = p.IsAi ? "fighter" : "player", Name = p.Nick, Realm = L.Realm, Stage = L.Stage, Loadout = cl, Evil = evil, HbR = p.IsAi ? .5f : .38f, Look = evil ? "evil" : "zheng" };
            spec.Gongfa.AddRange(Sects.GongfaOf(sect, SectGongfaLv(L.Realm)));
            if (p.IsAi)
                spec.Ai = new AiState { Skill = p.Skill, Sense = p.Sense, CanFly = true, Want = 10 + p.Skill * 4, AtkMin = 1.8f - p.Skill * .6f, AtkMax = 3.4f - p.Skill, Aggr = 1, WaveP = .18f, DefP = Mathf.Clamp01(.5f + p.Skill * .5f), MistUse = cl.Mist, BeamP = cl.Pofog > 0 ? (evil ? .9f : .4f) : 0, PalmP = cl.Palm ? .35f : 0 };
            return spec;
        }

        /// <summary>生成后套门派: Actor.Sect(外观层据此取 Sects.Robe/Trim)、Evil、灯师 AI 等(Sects.Apply); 法宝池按新 loadout 补齐。</summary>
        void ApplySect(Actor a, PlannedActor p)
        {
            Sects.Apply(a, SectOf(p), SectGongfaLv(a.Realm));
            S.EnsurePools(a);
        }

        void Place(Actor a, int team, int index, bool friendly)
        {
            // 出生点: 同队按「每行 8 人」排开, 超出则往后加行; 双方隔着场地相对。人数不限。
            var sim = S; bool air = sim.AirOnly; bool ruin = sim.Env.Kind == "mortal_town";
            int col = index % 8, row = index / 8; float spread = friendly ? 3.2f : 7f;
            float x = (col - 3.5f) * spread; if (!friendly) x += team == 0 ? 3f : -3f;
            float baseZ = ruin ? (team == 0 ? 78f : -78f) : (team == 0 ? 9f : -27f);
            float z = baseZ + (team == 0 ? row * 3.2f : -row * 3.2f);
            float y = air ? 10f + (index % 4) * 2.5f + row * 2f : 0f;
            a.Pos = new Vec3(x, air ? y : sim.Env.TerrainH(x, z), z); a.Yaw = team == 0 ? Mathf.PI : 0f; a.Vel = Vec3.Zero;
            if (air && sim.T.REALMS[a.Realm].Fly) { a.Fly = true; a.OnGround = false; }
            else { a.Fly = false; a.OnGround = true; }
            if (a.IsPlayer) { a.Input.CamYaw = team == 0 ? 0f : Mathf.PI; a.Input.CamPitch = -.12f; }
            sim.UpdateBoxes(a);
        }

        public int ServerSpawnFighter(PlannedActor p)
        {
            var sim = S; var spec = SpecFromPlan(p, false); var a = sim.CreateActor(spec); ApplySect(a, p);
            a.Tag = spec.Look; Place(a, p.Team, p.Index, _opt.FriendlySpawn);
            a.Ling = a.MaxLing; a.Hp = a.MaxHp;
            _planOf[a] = p; _names[a.Id] = p.Nick; _plan[a.Id] = p;
            _respawnLeft[a] = _opt.RespawnOn ? _opt.RespawnMax : 0; _kills[a] = 0; _deaths[a] = 0; _dmg[a] = 0; _wasDead[a] = false; _lastHp[a] = a.Hp;
            if (!p.IsAi) { _byClient[p.ClientId] = a; if (p.ClientId == _localId) { _app.LocalOverride = a; _app.Ctl.Yaw = a.Input.CamYaw; _app.Ctl.Pitch = a.Input.CamPitch; } }
            if (_opt.SenseLimit == 1 && !p.IsAi) { }
            return a.Id;
        }

        public void OnTeamMatchStart(RoomState room, List<PlannedActor> fighters)
        {
            _opt = room.Options.Clone(); _timer = _opt.RoundSeconds;
            var sim = S;
            string scene = _opt.Map == 0 ? "cloud" : _opt.Map == 2 ? "mortal_town" : "plaza";
            if (sim.Env.Kind != scene) { sim.LoadScene(scene); }
            if(scene=="mortal_town") sim.Env.Destructible=false;
            sim.Mode = GameMode.Fight; sim.Assist = _opt.SenseLimit == 0; _app.Ctl.NoSense = _opt.SenseLimit == 1;
            if (!_host)
            {
                foreach (var p in fighters)
                {
                    if (p.ActorId < 0) continue; _plan[p.ActorId] = p; _names[p.ActorId] = p.Nick;
                    var a = sim.CreateActor(SpecFromPlan(p, true)); a.Id = p.ActorId; ApplySect(a, p);
                    if (!p.IsAi && p.ClientId == _localId) { _app.LocalOverride = a; _app.Ctl.Yaw = p.Team == 0 ? 0f : Mathf.PI; _app.Ctl.Pitch = -.12f; a.Input.CamYaw = _app.Ctl.Yaw; _app.Rig.Snap = true; }
                    Place(a, p.Team, p.Index, _opt.FriendlySpawn); _mirror[a.Id] = a;
                }
            }
            else
            {
                sim.Ready = Mathf.Max(sim.Ready, .5f);
            }
        }

        // 合作/对战
        public int ServerSpawnPlayer(NetPlayerInfo player)
        {
            var sim = S; bool first = player.IsHost; ActorSpec spec;
            if (_mode == NetGameMode.Coop)
            {
                if (first) { spec = new ActorSpec { IsPlayer = true, Team = CTeam.Player, Kind = "player", Name = player.Nick, Realm = Tuning.R_JIDI, Stage = 2, HbR = .38f }; spec.Gongfa.Add(new CGongfa("qingyun", 2)); spec.Gongfa.Add(new CGongfa("guanwei", 1)); spec.Gongfa.Add(new CGongfa("juyun", 1)); spec.Loadout = new CLoadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true, Mist = true }; }
                else { spec = new ActorSpec { IsPlayer = true, Team = CTeam.Player, Kind = "lin", Name = player.Nick, Realm = 2, Stage = 1, HbR = .5f, Loadout = new CLoadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true, Mist = true } }; spec.Gongfa.Add(new CGongfa("qingyun", 3)); spec.Gongfa.Add(new CGongfa("duanti", 2)); spec.Gongfa.Add(new CGongfa("juyun", 2)); spec.Gongfa.Add(new CGongfa("guanwei", 1)); }
            }
            else
            {
                spec = new ActorSpec { IsPlayer = true, Team = first ? CTeam.Player : CTeam.Enemy, Kind = first ? "player" : "zhaoling", Name = player.Nick, Realm = Tuning.R_JIDI, Stage = 2, HbR = .38f, Evil = !first, Loadout = new CLoadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true } };
                spec.Gongfa.Add(new CGongfa("qingyun", 2)); spec.Gongfa.Add(new CGongfa("guanwei", 1));
            }
            var a = sim.CreateActor(spec); _names[a.Id] = player.Nick; _byClient[player.ClientId] = a;
            bool duel = _mode == NetGameMode.Duel; int team = a.Team == CTeam.Player ? 0 : 1;
            Place(a, team, first ? 1 : (duel ? 1 : 2), false);
            if (duel && !first) { a.Pos = new Vec3(0, 0, -20); }
            if (first)
            {
                _app.LocalOverride = a; _app.Ctl.Yaw = a.Input.CamYaw; _app.Ctl.Pitch = a.Input.CamPitch;
                if (_mode == NetGameMode.Coop) { foreach (var d in sim.CloudRoster()) { if (d.Team == CTeam.Enemy) sim.SpawnUnit(d); } sim.HasFoes = true; }
            }
            if (player.IsHost && _mode == NetGameMode.Coop) { }
            sim.Ready = 1f; return a.Id;
        }

        public void ServerDespawnPlayer(NetPlayerInfo player, string reason)
        {
            Actor a; if (!_byClient.TryGetValue(player.ClientId, out a)) return; _byClient.Remove(player.ClientId);
            a.IsPlayer = false; a.Input = null; a.Ai = new AiState { Skill = .6f, Sense = true, CanFly = true, Monk = a.Sect == "xindeng" }; a.Name += "(托管)"; a.Lock = null; a.LmbDown = false; a.ShieldHeld = a.JadeHeld = a.QiHeld = false;
        }

        // ------------------------------------------------------------ 房主: 输入与模拟
        public void ServerApplyInput(ulong clientId, InputFrameMsg inp, float dt)
        {
            Actor A; if (!_byClient.TryGetValue(clientId, out A) || A.Dead || A.Input == null) { if (A != null) ApplyHeldOnly(A, inp); return; }
            var sim = S; var I = A.Input;
            float prevYaw; if (!_yawPrev.TryGetValue(clientId, out prevYaw)) prevYaw = inp.Yaw;
            I.CamYaw = inp.Yaw; I.CamPitch = inp.Pitch;
            I.Forward = inp.MoveZ > .3f; I.Back = inp.MoveZ < -.3f; I.Right = inp.MoveX > .3f; I.Left = inp.MoveX < -.3f;
            I.Up = (inp.Buttons & InputButtons.Up) != 0; I.Down = (inp.Buttons & InputButtons.Down) != 0; I.Dash = (inp.Buttons & InputButtons.Dash) != 0; I.QiChannel = (inp.Buttons & InputButtons.QiConv) != 0;
            if (A.CtlW != null) { float dyaw = Mathf.DeltaAngle(prevYaw * Mathf.Rad2Deg, inp.Yaw * Mathf.Rad2Deg) * Mathf.Deg2Rad; if (Mathf.Abs(dyaw) > 1e-5f) sim.CtlMouse(A, -dyaw / .0045f, 0, .0045f); }
            _yawPrev[clientId] = inp.Yaw; I.CamMt = .1f;
            if (_mode == NetGameMode.Arena3v3 || true) { I.CamPos = A.Chest + new Vec3(0, .4f, 0) - Sim.AimFrom(I.CamYaw, I.CamPitch) * 6.4f; }
            for (int i = 0; i < inp.Actions.Count; i++) DoAction(A, inp.Actions[i]);
        }

        void ApplyHeldOnly(Actor A, InputFrameMsg inp) { }

        void DoAction(Actor A, ActionEvt e)
        {
            var sim = S; bool ctl = A.CtlW != null;
            switch ((ActionKind)e.Kind)
            {
                case ActionKind.Sword: if (!ctl) sim.PressAct(A, "sword"); break;
                case ActionKind.Wave: if (e.Arg == 1) { if (!ctl) sim.BeginSkillCharge(A, false); } else if (e.Arg == 2) sim.ReleaseSkillCharge(A, false); else if (!ctl) sim.KeyWave(A); break;      // 1/2 = 按下/松开(蓄力), 0 = 旧客户端直接发
                case ActionKind.Blood: if (!ctl) sim.KeyBlood(A); break;
                case ActionKind.Blink: if (!ctl) sim.KeyBlink(A); break;
                case ActionKind.Mist: if (e.Arg == 3) { if (!ctl) sim.BeginSkillCharge(A, true); } else if (e.Arg == 4) sim.ReleaseSkillCharge(A, true); else if (!ctl) { if (e.Arg == 0) sim.KeyMist(A); else sim.KeyCastSpell(A, e.Arg == 2); } break;      // 3/4 = 破雾掌按下/松开(蓄力)
                case ActionKind.CloudCast: if (!ctl) { if (e.Arg == 1) sim.KeyFly(A); else sim.KeyJump(A); } break;
                case ActionKind.Jade: if (!ctl) { if (e.Arg == 1) sim.GuardDown(A, DefKind.Jade); else sim.GuardUp(A, DefKind.Jade); } break;
                case ActionKind.Qi: if (!ctl) { if (e.Arg == 1) sim.GuardDown(A, DefKind.Qi); else sim.GuardUp(A, DefKind.Qi); } break;
                case ActionKind.CtlStart: if (e.Arg == 1) sim.LmbPress(A); else sim.LmbRelease(A); break;
                case ActionKind.CtlEnd: sim.CtlWheel(A, -e.Arg); break;
                case ActionKind.Sect:      // 门派神通(与 Control.cs 本地按键同一套 Sim 入口)
                    switch (e.Arg)
                    {
                        case SectAct.Piaoyao: if (!ctl) sim.KeyPiaoyao(A); break;
                        case SectAct.YoumingPress: if (!ctl) sim.YoumingPress(A); break;
                        case SectAct.YoumingRelease: sim.YoumingRelease(A); break;
                        case SectAct.Yudeng: if (!ctl) sim.KeyYudeng(A); break;
                        case SectAct.Seal: if (!ctl) sim.KeySeal(A); break;
                        case SectAct.Roar: if (!ctl) sim.KeyRoar(A); break;
                        case SectAct.Vajra: if (!ctl) sim.KeyVajra(A); break;
                        case SectAct.Xuefu: if (!ctl) sim.KeyXuefu(A); break;
                        case SectAct.Panshu: if (!ctl) sim.KeyPanshu(A); break;
                        case SectAct.Tiyun: if (!ctl) sim.KeyTiyun(A); break;
                        case SectAct.Jiangang: if (!ctl) sim.KeyJiangang(A); break;
                        case SectAct.Nizhong: if (!ctl) sim.KeyNizhong(A); break;
                        case SectAct.XuefuUp: if (A.Loadout.Xuefu) sim.KeyXuefuCount(A, 1); break;
                        case SectAct.XuefuDown: if (A.Loadout.Xuefu) sim.KeyXuefuCount(A, -1); break;
                        case SectAct.WxDraw: if (!ctl) sim.KeyWxDraw(A); break;
                        case SectAct.WxCast: if (!ctl) sim.KeyWxCast(A); break;
                        case SectAct.WxImbue: if (!ctl) sim.KeyWxImbue(A); break;
                        case SectAct.WxCycle: if (!ctl) sim.KeyWxCycle(A); break;
                        case SectAct.FuluSummon: if (!ctl) sim.KeyFuluSummon(A); break;
                        case SectAct.FuluTal: if (!ctl) sim.KeyFuluTalisman(A); break;
                    }
                    break;
                case ActionKind.Melee:
                    switch (e.Arg)
                    {
                        case 1: if (_opt.SenseLimit == 0) sim.ToggleSense(A); break;
                        case 2: sim.LockPress(A); break;
                        case 10: sim.RmbPress(A); break;
                        case 11: sim.RmbRelease(A); break;
                        case 12: if (!ctl) sim.GuardDown(A, DefKind.Sword); break;
                        case 13: sim.GuardUp(A, DefKind.Sword); break;
                    }
                    break;
            }
        }

        public void ServerStep(float dt)
        {
            var sim = S; if (_over) return;
            if (sim.Mode == GameMode.Dead) sim.Mode = GameMode.Fight;
            if (_team) _timer -= dt;
            sim.Step(dt);
            if (sim.Mode == GameMode.Dead) sim.Mode = GameMode.Fight;
            // 统计与复活
            foreach (var a in sim.Actors)
            {
                bool wd; _wasDead.TryGetValue(a, out wd); float lh; if (_lastHp.TryGetValue(a, out lh) && a.Hp < lh) { }
                if (a.Dead && !wd)
                {
                    _wasDead[a] = true; int d; _deaths.TryGetValue(a, out d); _deaths[a] = d + 1; _deadT[a] = 0;
                    foreach (var w in sim.Weapons) if (w.Owner == a) { if (w.State == WState.Fly) sim.EndFly(w); if (w.State != WState.Idle) sim.KnockDown(w, 99); }
                    a.ShieldUp = false; a.Lock = null;
                    // 击杀归属: 最近攻击者近似为最近的敌方活人/AI
                    var k = a.Phantom ? null : sim.NearestOpp(a.Team, a.Chest); if (k != null) { int kk; _kills.TryGetValue(k, out kk); _kills[k] = kk + 1; }
                }
                if (a.Dead)
                {
                    float t; _deadT.TryGetValue(a, out t); t += dt; _deadT[a] = t; int left; _respawnLeft.TryGetValue(a, out left);
                    if (left > 0 && t > 3f)
                    {
                        _respawnLeft[a] = left - 1; sim.ResetActor(a); a.Invuln = 2f; PlannedActor p; if (_planOf.TryGetValue(a, out p)) Place(a, p.Team, p.Index, _opt.FriendlySpawn);
                        if (sim.AirOnly && sim.T.REALMS[a.Realm].Fly) { a.Fly = true; a.OnGround = false; }
                        _wasDead[a] = false;
                    }
                }
                float prev; if (_lastHp.TryGetValue(a, out prev) && a.Hp < prev && !a.Dead) { }
                _lastHp[a] = a.Hp;
            }
        }

        // ------------------------------------------------------------ 房主: 快照
        static byte KindId(string k) { for (int i = 0; i < Kinds.Length; i++) if (Kinds[i] == k) return (byte)i; return 7; }
        static List<Weapon> Canon(Actor a)
        {
            var l = new List<Weapon>(); l.AddRange(a.Swords); l.AddRange(a.Orbs); l.AddRange(a.Beams); l.AddRange(a.Waves); l.AddRange(a.Palms); return l;
        }

        public void ServerFillSnapshot(SnapshotMsg into)
        {
            var sim = S; into.Mode = (byte)(_over ? 2 : 1); into.Wave = 0; into.Timer = _team ? Mathf.Max(0, _timer) : sim.FightT;
            foreach (var a in sim.Actors)
            {
                ushort fl = 0; if (a.Fly) fl |= ActorFlags.Fly; if (a.ShieldUp) fl |= ActorFlags.ShieldUp; fl = ActorFlags.SetDefKind(fl, (int)a.DefKind);
                if (a.Dead) fl |= ActorFlags.Dead; if (a.Bind > 0) fl |= ActorFlags.Bind; if (a.CloudBroken) fl |= ActorFlags.CloudBroken; if (a.Dashing) fl |= ActorFlags.Dashing; if (a.CtlW != null) fl |= ActorFlags.Ctl;
                if (a.OnGround) fl |= ActorFlags.OnGround; if (a.Hid) fl |= ActorFlags.Hidden; if (a.Stagger > 0) fl |= ActorFlags.Stagger; if (a.SlashT > 0) fl |= ActorFlags.Slashing; if (a.QiConv > 0) fl |= ActorFlags.QiChannel; if (a.Dry) fl |= ActorFlags.ManaDry;
                if (a.Phantom) fl |= ActorFlags.Phantom;      // 羽灯鸟妖: 普通 actor 同步位置/气血, 客人据此标为幻影
                into.Actors.Add(new ActorState
                {
                    Id = (ushort)a.Id, Team = (byte)(a.Team == CTeam.Player ? 0 : 1), Kind = KindId(a.Kind), Flags = fl,
                    Pos = new NetVec3(a.Pos.X, a.Pos.Y, a.Pos.Z), Vel = new NetVec3(a.Vel.X, a.Vel.Y, a.Vel.Z), Yaw = a.Yaw, Pitch = a.Input != null ? a.Input.CamPitch : 0,
                    Hp = a.Hp, Ling = a.Ling, Qi = a.Qi, TBind = Mathf.Min(a.Bind, 6.3f), TStagger = Mathf.Min(a.Stagger, 6.3f), TRecall = Mathf.Min(a.RecallSlow, 6.3f), TManaLock = Mathf.Min(a.ManaLock, 6.3f),
                    LockId = a.Lock != null ? (ushort)a.Lock.Id : ActorState.NoTarget,
                });
                var cl = Canon(a);
                for (int i = 0; i < cl.Count && into.Weapons.Count < 40; i++)
                {
                    var w = cl[i]; if (w.State == WState.Orbit || w.State == WState.Idle) continue;
                    into.Weapons.Add(new WeaponState { Id = (ushort)(a.Id * 16 + i), Owner = (ushort)a.Id, Kind = (byte)((int)w.Style * 2 + (int)w.Kind), State = (byte)w.State, Pos = new NetVec3(w.Pos.X, w.Pos.Y, w.Pos.Z), Dir = new NetVec3(w.Dir.X, w.Dir.Y, w.Dir.Z) });
                }
            }
            for (int i = 0; i < sim.Mists.Length; i++)
            {
                var m = sim.Mists[i]; if (!m.On) continue;
                into.Mists.Add(new MistState { Id = (ushort)i, Team = (byte)(m.Team == CTeam.Player ? 0 : 1), Center = new NetVec3(m.C.X, m.C.Y, m.C.Z), Radius = m.R, Life = m.Life });
            }
        }

        public void ServerDrainEvents(List<NetEvent> into)
        {
            var o = _app.Ev.NetOut; if (o == null || o.Count == 0) return; into.AddRange(o); o.Clear();
        }

        public void ServerQueryTeamStatus(TeamStatus into)
        {
            foreach (var kv in _planOf)
            {
                var a = kv.Key; int left; _respawnLeft.TryGetValue(a, out left); bool gone = !S.Actors.Contains(a);
                into.Actors.Add(new TeamActorStatus { ActorId = a.Id, Team = kv.Value.Team, Alive = !a.Dead && !gone, OutForGood = gone || (a.Dead && left <= 0), HpFrac = a.MaxHp > 0 ? Mathf.Clamp01(a.Hp / a.MaxHp) : 0 });
            }
        }

        public void ServerCollectResults(MatchResultMsg into)
        {
            _over = true;
            into.Rows.Clear();
            foreach (var kv in _planOf)
            {
                var a = kv.Key; var p = kv.Value;
                int k, d; float dm; _kills.TryGetValue(a, out k); _deaths.TryGetValue(a, out d); _dmg.TryGetValue(a, out dm);
                var row = new ResultRow { Team = p.Team, Seat = (byte)p.SeatId, IsAi = p.IsAi, Nick = p.Nick ?? "" };
                row.Kills = (ushort)k; row.Deaths = (ushort)d; row.Damage = dm > 0 ? dm : Mathf.Max(0, a.MaxHp - a.Hp);
                row.PerfectDefs = (ushort)a.NPerfect; row.HpFrac = a.MaxHp > 0 ? Mathf.Clamp01(a.Hp / a.MaxHp) : 0;
                into.Rows.Add(row);
            }
            into.Rows.Sort((x, y) => x.Team != y.Team ? x.Team.CompareTo(y.Team) : y.Kills.CompareTo(x.Kills));
        }

        public void OnMatchResult(MatchResultMsg result)
        {
            _over = true; _app.Ctl.Enabled = false; _app.Ctl.SetCursor(false);
            _app.Hud.ShowBanner(result.Winner == MatchResultMsg.Draw ? "平局" : Catalog.TeamLabel(_opt, result.Winner) + "胜", 1);
        }

        // ------------------------------------------------------------ 客人
        readonly Dictionary<int, Actor> _mirror = new Dictionary<int, Actor>();
        readonly Dictionary<int, Weapon> _wmap = new Dictionary<int, Weapon>();
        readonly HashSet<int> _seen = new HashSet<int>();
        readonly List<int> _tmpIds = new List<int>();

        public bool ClientSampleInput(InputFrameMsg into)
        {
            var P = _app.Local; var app = _app;
            if (P == null || P.Input == null) return false;
            var I = P.Input;
            into.MoveX = (I.Right ? 1 : 0) - (I.Left ? 1 : 0); into.MoveZ = (I.Forward ? 1 : 0) - (I.Back ? 1 : 0);
            ushort b = 0; if (I.Up) b |= InputButtons.Up; if (I.Down) b |= InputButtons.Down; if (I.Dash) b |= InputButtons.Dash; if (I.QiChannel) b |= InputButtons.QiConv;
            into.Buttons = b; into.Yaw = app.Ctl.Yaw; into.Pitch = app.Ctl.Pitch; into.LockId = P.Lock != null ? (ushort)P.Lock.Id : ActorState.NoTarget;
            foreach (var a in _pendingActs)
            {
                var ev = new ActionEvt { Seq = 0 };
                switch (a)
                {
                    case "blood": ev.Kind = (byte)ActionKind.Blood; break; case "sword": ev.Kind = (byte)ActionKind.Sword; break; case "wave": ev.Kind = (byte)ActionKind.Wave; break; case "blink": ev.Kind = (byte)ActionKind.Blink; break;
                    // 剑气/破雾掌是按住蓄力(Control.cs 发 wave+/wave-、spell2+/spell2-), 原来这里只认 "wave"/"spell2", 房间里玩家这两个神通一直发不出去
                    case "wave+": ev.Kind = (byte)ActionKind.Wave; ev.Arg = 1; break; case "wave-": ev.Kind = (byte)ActionKind.Wave; ev.Arg = 2; break;
                    case "spell2+": ev.Kind = (byte)ActionKind.Mist; ev.Arg = 3; break; case "spell2-": ev.Kind = (byte)ActionKind.Mist; ev.Arg = 4; break;
                    case "mist": ev.Kind = (byte)ActionKind.Mist; ev.Arg = 0; break; case "spell1": ev.Kind = (byte)ActionKind.Mist; ev.Arg = 1; break; case "spell2": ev.Kind = (byte)ActionKind.Mist; ev.Arg = 2; break;
                    case "jump": ev.Kind = (byte)ActionKind.CloudCast; ev.Arg = 0; break; case "fly": ev.Kind = (byte)ActionKind.CloudCast; ev.Arg = 1; break;
                    case "gd+Q": ev.Kind = (byte)ActionKind.Jade; ev.Arg = 1; break; case "gd-Q": ev.Kind = (byte)ActionKind.Jade; ev.Arg = 0; break;
                    case "gd+Z": ev.Kind = (byte)ActionKind.Qi; ev.Arg = 1; break; case "gd-Z": ev.Kind = (byte)ActionKind.Qi; ev.Arg = 0; break;
                    case "gd+K": ev.Kind = (byte)ActionKind.Melee; ev.Arg = 12; break; case "gd-K": ev.Kind = (byte)ActionKind.Melee; ev.Arg = 13; break;
                    case "rmb+": ev.Kind = (byte)ActionKind.Melee; ev.Arg = 10; break; case "rmb-": ev.Kind = (byte)ActionKind.Melee; ev.Arg = 11; break;
                    case "lmb+": ev.Kind = (byte)ActionKind.CtlStart; ev.Arg = 1; break; case "lmb-": ev.Kind = (byte)ActionKind.CtlStart; ev.Arg = 0; break;
                    case "sense": ev.Kind = (byte)ActionKind.Melee; ev.Arg = 1; break; case "lock": ev.Kind = (byte)ActionKind.Melee; ev.Arg = 2; break;
                    case "wheel+": ev.Kind = (byte)ActionKind.CtlEnd; ev.Arg = 1; break; case "wheel-": ev.Kind = (byte)ActionKind.CtlEnd; ev.Arg = -1; break;
                    default:
                        short sa = SectAct.FromString(a);      // piao / you+ / you- / yudeng / seal / roar / vajra
                        if (sa == 0) continue;
                        ev.Kind = (byte)ActionKind.Sect; ev.Arg = sa; break;
                }
                into.Actions.Add(ev);
            }
            _pendingActs.Clear();
            return true;
        }

        public void ClientPredict(InputFrameMsg latestInput, float dt) { }
        public bool ClientGetPredictedPosition(out NetVec3 pos) { pos = default(NetVec3); return false; }
        public void ClientApplyPositionCorrection(NetVec3 delta) { }

        public void ClientApplySnapshot(SnapshotMsg snapshot) { if (!_host) _timer = snapshot.Timer; }

        Actor MirrorActor(ActorState st)
        {
            Actor a; if (_mirror.TryGetValue(st.Id, out a)) return a;
            var sim = S; ActorSpec spec; PlannedActor p;
            bool phantom = (st.Flags & ActorFlags.Phantom) != 0;
            if (_plan.TryGetValue(st.Id, out p)) spec = SpecFromPlan(p, true);
            else if (phantom)
            {
                // 羽灯鸟妖: 不带法宝(避免镜像出环绕飞剑), Summoner 取同队最近的非幻影修士(快照不带施术者 id, 近似)
                string kind = st.Kind < Kinds.Length && st.Kind != 7 ? Kinds[st.Kind] : "blood_bird";
                spec = new ActorSpec { Kind = kind, Name = "鸟妖", Realm = 1, Stage = 2, Evil = true, HbR = .5f, Team = st.Team == 0 ? CTeam.Player : CTeam.Enemy, IsPlayer = false,
                    Loadout = new CLoadout { Swords = 0, Guard = false, Jade = false, Blink = false, Wave = false } };
                a = sim.CreateActor(spec); a.Id = st.Id; _mirror[st.Id] = a;
                Actor best = null; float bd = float.MaxValue; var sp = new Vec3(st.Pos.X, st.Pos.Y, st.Pos.Z);
                foreach (var kv in _mirror) { var o = kv.Value; if (o == a || o.Phantom || o.Team != a.Team) continue; float d = (o.Pos - sp).Length; if (d < bd) { bd = d; best = o; } }
                a.Summoner = best; if (best != null && !best.Phantoms.Contains(a)) best.Phantoms.Add(a);
                return a;
            }
            else
            {
                string kind = st.Kind < Kinds.Length ? Kinds[st.Kind] : "fighter";
                spec = null; foreach (var d in sim.CloudRoster()) if (d.Kind == kind) spec = d;
                if (spec == null) { spec = new ActorSpec { Kind = kind, Name = _names.ContainsKey(st.Id) ? _names[st.Id] : "修士", Realm = 1, Stage = 2, Loadout = new CLoadout { Swords = 3, Guard = true, Jade = true, Blink = true, Wave = true } }; spec.Gongfa.Add(new CGongfa("qingyun", 2)); }
                spec.Team = st.Team == 0 ? CTeam.Player : CTeam.Enemy; spec.IsPlayer = false;
                var rt = Net.NetBootstrap.Runtime; var info = rt != null ? rt.Director.CurrentInfo : null;
                if (info != null) { for (int i = 0; i < info.Players.Count; i++) if (info.Players[i].ActorId == st.Id) { spec.Name = info.Players[i].Nick; spec.IsPlayer = true; if (info.Players[i].ClientId == _localId) { } } }
            }
            a = sim.CreateActor(spec); a.Id = st.Id; _mirror[st.Id] = a;
            if (p != null) ApplySect(a, p);
            var rt2 = Net.NetBootstrap.Runtime; var inf2 = rt2 != null ? rt2.Director.CurrentInfo : null;
            if (inf2 != null && inf2.LocalActorId == st.Id) { a.IsPlayer = true; _app.LocalOverride = a; }
            if (_app.LocalOverride == null && inf2 != null) { var me = inf2.FindPlayer(_localId); if (me != null && me.ActorId == st.Id) { a.IsPlayer = true; _app.LocalOverride = a; } }
            return a;
        }

        public void ClientRender(InterpFrame frame, float dt)
        {
            var sim = S; _seen.Clear(); _timer = frame.Timer;
            sim.Mode = GameMode.Fight; sim.Ready = 0;
            for (int i = 0; i < frame.Actors.Count; i++)
            {
                var st = frame.Actors[i]; var a = MirrorActor(st); _seen.Add(st.Id);
                a.Pos = new Vec3(st.Pos.X, st.Pos.Y, st.Pos.Z); a.Vel = new Vec3(st.Vel.X, st.Vel.Y, st.Vel.Z); a.Hspeed = a.Vel.Length; a.Yaw = st.Yaw;
                bool local = a == _app.LocalOverride; if (local && a.Input != null) { a.Yaw = _app.Ctl.Yaw + Mathf.PI; }
                a.Hp = st.Hp; a.Ling = st.Ling; a.Qi = st.Qi; var f = st.Flags;
                a.Fly = (f & ActorFlags.Fly) != 0; a.ShieldUp = (f & ActorFlags.ShieldUp) != 0; a.DefKind = (DefKind)ActorFlags.GetDefKind(f); a.Dead = (f & ActorFlags.Dead) != 0;
                a.Bind = st.TBind; a.Stagger = st.TStagger; a.RecallSlow = st.TRecall; a.ManaLock = st.TManaLock; a.CloudBroken = (f & ActorFlags.CloudBroken) != 0; a.Dashing = (f & ActorFlags.Dashing) != 0;
                a.OnGround = (f & ActorFlags.OnGround) != 0; a.Hid = (f & ActorFlags.Hidden) != 0 && !local && a.Team != (_app.Local != null ? _app.Local.Team : a.Team); a.Dry = (f & ActorFlags.ManaDry) != 0;
                a.SlashT = (f & ActorFlags.Slashing) != 0 ? .12f : 0; a.QiConv = (f & ActorFlags.QiChannel) != 0 ? 1 : 0; a.Gone = false;
                if (!a.IsPlayer && a.Input != null) { }
                Actor lk = null; if (st.LockId != ActorState.NoTarget) _mirror.TryGetValue(st.LockId, out lk); a.Lock = lk;
                sim.UpdateBoxes(a);
                Vec3 fwd = new Vec3(Mathf.Sin(a.Yaw), 0, Mathf.Cos(a.Yaw)); Vec3 aim = fwd;
                if (a.Input != null && (local || a.IsPlayer)) { aim = Sim.AimFrom(local ? _app.Ctl.Yaw : a.Yaw + Mathf.PI, local ? _app.Ctl.Pitch : st.Pitch); }
                a.AimDir = aim; sim.UpdateGuardGeometry(a, dt, aim, fwd);
            }
            // 移除消失的角色
            _tmpIds.Clear(); foreach (var kv in _mirror) if (!_seen.Contains(kv.Key)) _tmpIds.Add(kv.Key);
            foreach (var id in _tmpIds) { var m = _mirror[id]; if (m.Summoner != null) m.Summoner.Phantoms.Remove(m); sim.RemoveActor(m); _mirror.Remove(id); }
            // 武器: 先全部复位为袖中/闲置
            foreach (var a in sim.Actors)
            {
                var cl = Canon(a); for (int i = 0; i < cl.Count; i++) { var w = cl[i]; w.State = (w.Kind == WeaponKind.Wave || w.IsPalm) ? WState.Idle : WState.Orbit; w.Team = a.Team; }
            }
            for (int i = 0; i < frame.Weapons.Count; i++)
            {
                var ws = frame.Weapons[i]; Actor o; if (!_mirror.TryGetValue(ws.Owner, out o)) continue; var cl = Canon(o); int idx = ws.Id - ws.Owner * 16; if (idx < 0 || idx >= cl.Count) continue;
                var w = cl[idx]; w.State = (WState)ws.State; w.Pos = new Vec3(ws.Pos.X, ws.Pos.Y, ws.Pos.Z); w.Dir = new Vec3(ws.Dir.X, ws.Dir.Y, ws.Dir.Z).Normalized();
            }
            foreach (var a in sim.Actors)
            {
                a.CtlW = null; var cl = Canon(a);
                if (a.Input != null) { /* 御剑镜头: 取飞行中的第一把剑 */ }
                foreach (var w in cl) if (w.State == WState.Orbit) { sim.SlotPos(w, out var p0, out var d0); w.Pos = p0; w.Dir = d0; }
            }
            var P = _app.Local;
            if (P != null) { Weapon fw = null; foreach (var w in Canon(P)) if (w.State == WState.Fly && w.Kind == WeaponKind.Sword && !w.IsBeam && !w.IsFinger) { fw = w; break; }
                bool ctlFlag = false; foreach (var st in frame.Actors) if (st.Id == P.Id) ctlFlag = (st.Flags & ActorFlags.Ctl) != 0;
                if (ctlFlag && fw != null) { P.CtlW = fw; P.CtlLast = fw; if (fw.Ctl == null) fw.Ctl = new CtlState(); P.CtlUp = Vec3.Up; } }
            // 云团
            for (int i = 0; i < sim.Mists.Length; i++) { sim.Mists[i].On = false; }
            for (int i = 0; i < frame.Mists.Count && i < sim.Mists.Length; i++)
            {
                var ms = frame.Mists[i]; var m = sim.Mists[i]; m.On = true; m.Live = true; m.C = new Vec3(ms.Center.X, ms.Center.Y, ms.Center.Z); m.R = ms.Radius; m.R2 = m.R * m.R; m.Life = ms.Life; m.Max = Mathf.Max(m.Max, ms.Life); m.Age = 1; m.Team = ms.Team == 0 ? CTeam.Player : CTeam.Enemy;
            }
            // 观战目标
            if (_spectate != null && !_mirror.ContainsValue(_spectate)) _spectate = null;
        }

        public void ClientDispatchEvents(List<NetEvent> events) { for (int i = 0; i < events.Count; i++) _app.Ev.Dispatch(events[i]); }

        public void ClientSpectate(int actorId)
        {
            Actor a = null; if (actorId >= 0) { if (_host) { foreach (var x in S.Actors) if (x.Id == actorId) a = x; } else _mirror.TryGetValue(actorId, out a); }
            _app.SpectateActor = a; _app.Hud.ShowHint(a != null ? "观战：" + a.Name : "", a != null ? 3f : .1f);
        }

        public float TimeLeft { get { return _timer; } }
        public bool IsTeam { get { return _team; } }
    }
}
