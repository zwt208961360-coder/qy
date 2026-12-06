using System;
using System.Collections;
using System.Collections.Generic;
using System.IO;
using UnityEngine;
using UnityEngine.InputSystem;
using Qingyun.Core;

namespace Qingyun.Game
{
    public enum Phase { Title, Arena, Story, Map, Town, Net }

    /// <summary>
    /// 游戏总控: 创建 Sim、固定步长驱动(60Hz FixedUpdate)、视图同步、相机/输入/HUD/音频、剧情与地图流程。
    /// 一切由代码在运行时创建, 不需要场景/预制体。
    /// </summary>
    public partial class GameApp : MonoBehaviour
    {
        public static GameApp I;
        public Sim Sim; public StoryLines S1, S2, S3; public NpcDatabase Npcs; public JourneyState Journey; public StoryRunner Runner;
        public GameEvents Ev; public GameAudio Audio; public Fx Fx; public Hud Hud; public PlayerControl Ctl; public CameraRig Rig; public WorldView World; public DevPanel Dev;
        public Camera Cam; public Phase Phase = Phase.Title;
        public bool StepSim = true;                 // 联机客人: 关闭本地模拟
        public Actor LocalOverride;                 // 联机: 本地玩家 actor(客人镜像里)
        GameObject _sceneRoot; string _sceneKind = ""; Transform _viewRoot;
        Vector3 _cineCenter = new Vector3(0, 0, 5);
        GameMode _lastMode = GameMode.Title;
        bool _inited;

        public Actor Local { get { return LocalOverride != null ? LocalOverride : (Sim != null ? Sim.Player : null); } }

        void Awake()
        {
            if (I != null && I != this) { Destroy(gameObject); return; }
            I = this; DontDestroyOnLoad(gameObject);
            Time.fixedDeltaTime = 1f / 60f; Time.maximumDeltaTime = .1f; Application.runInBackground = true;      // 卡顿时每帧最多补 6 步 Sim, 防止追帧雪崩
            Init();
        }

        static string ReadData(string name)
        {
            try
            {
                string p = Path.Combine(Application.streamingAssetsPath, "Data/" + name); if (File.Exists(p)) return File.ReadAllText(p);
#if UNITY_EDITOR
                p = Path.Combine(Application.dataPath, "_Qingyun/Data/" + name); if (File.Exists(p)) return File.ReadAllText(p);
#endif
            }
            catch (Exception e) { Debug.LogWarning("[Qingyun] read " + name + ": " + e.Message); }
            return null;
        }

        void Init()
        {
            if (_inited) return; _inited = true;
            string j1 = ReadData("story1_lines.json"), j2 = ReadData("story2_lines.json"), j3 = ReadData("story3_lines.json"), jn = ReadData("npcs.json");
            try { if (j1 != null) S1 = StoryLines.Parse(j1); } catch (Exception e) { Debug.LogWarning("[Qingyun] story1: " + e.Message); }
            try { if (j2 != null) S2 = StoryLines.Parse(j2); } catch (Exception e) { Debug.LogWarning("[Qingyun] story2: " + e.Message); }
            try { if (j3 != null) S3 = StoryLines.Parse(j3); } catch (Exception e) { Debug.LogWarning("[Qingyun] story3: " + e.Message); }
            try { Npcs = jn != null ? NpcDatabase.Parse(jn) : new NpcDatabase(); } catch (Exception e) { Debug.LogWarning("[Qingyun] npcs: " + e.Message); Npcs = new NpcDatabase(); }
            if (S1 == null) S1 = new StoryLines(); if (S2 == null) S2 = new StoryLines(); if (S3 == null) S3 = new StoryLines();

            // 相机 / 听者
            Cam = Camera.main;
            if (Cam == null) { var cg = new GameObject("QY_Camera"); cg.tag = "MainCamera"; Cam = cg.AddComponent<Camera>(); cg.AddComponent<AudioListener>(); }
            else if (FindFirstObjectByType<AudioListener>() == null) Cam.gameObject.AddComponent<AudioListener>();
            Cam.clearFlags = CameraClearFlags.Skybox; Cam.backgroundColor = new Color(.6f, .75f, .9f); Cam.nearClipPlane = .1f; Cam.farClipPlane = 900f; Cam.fieldOfView = 58;
            Art.SetupPost(Cam, true);
            _viewRoot = new GameObject("QY_Views").transform; _viewRoot.SetParent(transform, false);

            Audio = GameAudio.Create(transform); Fx = Fx.Create(transform); Fx.Cam = Cam;
            Hud = new Hud { Cam = Cam, Local = () => Local };
            Ev = new GameEvents { Fx = Fx, Audio = Audio, Hud = Hud };
            Ctl = new PlayerControl { LocalActor = () => Local };
            Rig = new CameraRig(Cam, Ctl);
            World = new WorldView(_viewRoot); Ev.World = World;
            Dev = new DevPanel { Hud = Hud, StartArena = k => StartArena(k) };
            Ctl.OnToggleGongfa = BagToggle;      // B 原为功法面板, 现为背包(Backpack.cs, 含心法栏); 按键由 BagTick 读
            Ctl.OnToggleCultivation = ToggleCultivation;
            Ctl.OnToggleDev = () => { Dev.Open = !Dev.Open; Ctl.InputBlocked = Dev.Open; if (Dev.Open) Ctl.SetCursor(false); };
            Ctl.OnInteract = OnInteract; Ctl.OnSpar = TrySpar;
            Ctl.OnEscape = () => { if (Phase == Phase.Net) { ToggleNetMenu(); return; } if (_cultivationOpen) { _cultivationOpen = false; Ctl.InputBlocked = false; Ctl.SetCursor(true); } else if (Phase != Phase.Title && Phase != Phase.Net) { if (!Hud.InDialogue) ToTitle(); } };

            NewSim();
            Scenery.SetupLight(transform, new Color(1f, .95f, .85f), 1.2f, new Color(.62f, .66f, .74f), new Color(.79f, .84f, .91f), .0055f, new Color(.5f, .7f, .95f));
            if (RenderSettings.skybox == null) { Cam.clearFlags = CameraClearFlags.SolidColor; Cam.backgroundColor = new Color(.62f, .76f, .9f); }
            ToTitle();
        }

        /// <summary>创建一个全新的 Sim(重置全部状态), 并连接事件/环境工厂。</summary>
        public void NewSim()
        {
            var t = Tuning.Default(); Dev.LoadSaved(t);
            Sim = new Sim(t, ArenaEnv.Make("plaza"), Ev, new Rng(Environment.TickCount));
            Sim.Story1 = S1; Sim.Story2 = S2; Sim.Story3 = S3; Sim.EnvFactory = MakeEnv; Sim.OnSparEnd = won => { if (won) Hud.ShowBanner("切磋 · 获胜", 1); };
            Sim.CreatePlayer(); Sim.Player.Input.CamPos = new Vec3(0, 3, 12);
            Ctl.Sim = Sim; Hud.Sim = Sim; Dev.Sim = Sim; Ev.OnPlayerDefeated = () => { }; Ev.OnKilled = a => { };
            Ev.OnStructureChanged=TownBuilder.RefreshStructure;
            World.Clear(); LocalOverride = null; StepSim = true;
            BuildScene("plaza");
        }

        // ------------------------------------------------------------ 场景
        WorldEnv MakeEnv(string kind)
        {
            BuildScene(kind);
            if (kind == "mountain_path") return new MountainEnv();          // 邪道线(campaign)
            if (kind == "lingguang_temple") return new TempleEnv();
            if (kind == "gu_palace") return new PalaceEnv();
            if (kind == "beast_valley") return new ValleyEnv();             // 正道第四章 断云谷(GameApp.Hunt.cs)
            if (kind == CityPlan.Scene) return new CityEnv();               // 邪道第五章 皇城(GameApp.Evil5.cs / CityScene.cs)
            if (kind == "suolong_gorge") return new GorgeEnv();             // 正道第五章 锁龙涧(GameApp.Rescue.cs)
            if (kind == GuanxingPlan.Scene) return new GuanxingEnv();       // 正道第六章 观星楼(GameApp.Guanxing.cs)
            if (kind == "plaza" || kind == "cloud") return ArenaEnv.Make(kind);
            var info = _town ?? TownBuilder.Info(kind); var e = ArenaEnv.MakeTown(kind, info.Radius); e.SpawnX = info.SpawnX; e.SpawnZ = info.SpawnZ; return e;
        }

        public void BuildScene(string kind)
        {
            if (_sceneRoot != null) Destroy(_sceneRoot);
            foreach (var n in _npcs) if (n.View != null) n.View.Destroy(); _npcs.Clear();
            _sceneKind = kind; _town = null; _exitMarker = null;
            if (Audio != null) Audio.SetScene(kind);      // 换场景: 停掉当前战斗 BGM, 下一场战斗从第一首重新开始
            if (kind == "cloud") { _sceneRoot = Scenery.BuildBattle("cloud"); }
            else if (kind == "mountain_path") { _town = EvilScenes.BuildMountainPath(EvilScenes.MountainInfo(new TownInfo { Kind = kind })); _sceneRoot = _town.Root; }
            else if (kind == "lingguang_temple") { _town = EvilScenes.BuildTemple(EvilScenes.TempleInfo(new TownInfo { Kind = kind })); _sceneRoot = _town.Root; }
            else if (kind == "gu_palace") { _town = PalaceScene.Build(PalaceScene.Info(new TownInfo { Kind = kind })); _sceneRoot = _town.Root; }
            else if (kind == "beast_valley") { _town = HuntScene.Build(new TownInfo { Kind = kind }); _sceneRoot = _town.Root; }
            else if (kind == CityPlan.Scene) { _town = CityScene.Build(new TownInfo { Kind = kind }); _sceneRoot = _town.Root; }      // 皇城(CityScene.cs)
            else if (kind == "suolong_gorge") { _town = RescueScene.Build(new TownInfo { Kind = kind }); _sceneRoot = _town.Root; }      // 正道第五章 锁龙涧(RescueScene.cs)
            else if (kind == GuanxingPlan.Scene) { _town = GuanxingScene.Build(new TownInfo { Kind = kind }); _sceneRoot = _town.Root; }      // 正道第六章 观星楼(GuanxingScene.cs)
            else { _town = TownBuilder.Build(kind); _sceneRoot = _town.Root; }
            if (Npcs != null && Npcs.Locations.TryGetValue(kind, out var residents)) foreach (var nd in residents.Npcs) SpawnNpc(nd);
            if (kind == "plaza" && !_npcs.Exists(n => n.Def != null && n.Def.Id == "exam_deacon")) SpawnExamDeaconFallback();
            _sceneRoot.transform.SetParent(transform, false);
            EnvPolish.Apply(kind, _sceneRoot.transform);      // 场景氛围: 远景雾带/天色/调色/主光保活(EnvPolish.cs, 只改画面)
            _cineCenter = kind == "cloud" ? new Vector3(10, 4, -6) : new Vector3(0, 0, 5);
            if (kind == "mountain_path") _cineCenter = new Vector3(0, 8, 0); else if (kind == "lingguang_temple") _cineCenter = new Vector3(0, 3, -26); else if (kind == "gu_palace") _cineCenter = new Vector3(0, 4, -4);      // 灵光寺: 中庭(香炉与放生池之间), 原 (0,3,0) 的环绕轨道有一半钻进大雄宝殿; 古修洞府: 长庭尽头(顾长风处, Unity z = -Core z)
        }

        // ------------------------------------------------------------ 主循环
        void FixedUpdate()
        {
            if (Sim == null || !StepSim) return;
            if (Phase == Phase.Title || Phase == Phase.Map) return;
            float dt = Mathf.Min(Time.fixedDeltaTime, .05f);
            if (Sim.Mode == GameMode.Fight || Sim.Mode == GameMode.Town || Sim.Mode == GameMode.Dialogue || Sim.Mode == GameMode.Wait || Sim.Mode == GameMode.Dead) { PmSim.Begin(); Sim.Step(dt); PmSim.End(); }
        }
        // 帧时间分项(AutoShot perf 读这些名字): 模拟 / 视图同步 / OnGUI
        public static readonly Unity.Profiling.ProfilerMarker PmSim = new Unity.Profiling.ProfilerMarker("QY.SimStep"), PmSync = new Unity.Profiling.ProfilerMarker("QY.WorldSync"), PmGui = new Unity.Profiling.ProfilerMarker("QY.OnGUI");

        void Update()
        {
            if (Sim == null) return; float dt = Mathf.Min(Time.deltaTime, .1f);
            if (Phase == Phase.Map && !_bagOpen && KeyBinds.Pressed("cultivation")) ToggleCultivation();
            var P = Local;
            bool fighting = Sim.Mode == GameMode.Fight && (Phase == Phase.Arena || Phase == Phase.Story || Phase == Phase.Net || Phase == Phase.Town);
            if (Audio != null) Audio.SetBattle(fighting && Sim.Ready <= 0 && !(Local != null && Local.Dead), Sim.FightKind);      // 战斗才放 BGM, 平时无 BGM; 第一首按战斗种类(GameAudio.FightFirst)
            bool town = Sim.Mode == GameMode.Town && Phase == Phase.Town;
            Ctl.Enabled = !Hud.InDialogue && _choice == null && !_cultivationOpen && Phase != Phase.Title && Phase != Phase.Map;
            Ctl.Sim = Sim;
            NpcCommandKeyUpdate();      // Enter 打开战斗指令框(NpcCommandBehavior.cs), 打字期间 Ctl.Typing 屏蔽游戏键
            if (Phase != Phase.Title && Phase != Phase.Map) Ctl.Poll(dt, fighting, town);
            NpcCommandKeyFlush();
            BagTick(dt);      // 背包: 开关/换装/改键捕获(Backpack.cs)
            Hud.Sim = Sim; Hud.Tick(dt);
            if (Sim.Mode != _lastMode) { OnModeChanged(_lastMode, Sim.Mode); _lastMode = Sim.Mode; }
            if (Sim.Mode == GameMode.Dead && Phase != Phase.Net && Keyboard.current != null && Keyboard.current[Key.R].wasPressedThisFrame) Retry();
            if (Phase == Phase.Town) TownUpdate(dt);
            if (Phase == Phase.Net) NetUpdate(dt);

            bool cine = Phase == Phase.Title || Phase == Phase.Map || Sim.Mode == GameMode.Dialogue || Sim.Mode == GameMode.Wait || Sim.Mode == GameMode.End;
            if (Phase == Phase.Town && Sim.Mode == GameMode.Dialogue && Hud.InDialogue) cine = false;
            Ctl.FirstPerson = Ctl.FirstPerson && !cine;
            if (P != null) { var camA = (SpectateActor != null && P.Dead && Sim.Actors.Contains(SpectateActor)) ? SpectateActor : P; if (!P.Dead) SpectateActor = null; Rig.Update(Sim, camA, dt, cine, _cineCenter, fighting); }
            World.HideLocalBody = (Ctl.FirstPerson || (Local != null && Local.MergeT > 0)) && !cine;
            PmSync.Begin(); World.Sync(Sim, dt, Cam, P); PmSync.End();
            foreach (var n in _npcs) { UpdateNpc(n, dt, P); }
            if (!Application.isFocused && P != null) Ctl.LoseFocus();
            Cursor.visible = !Ctl.CursorLocked;
        }

        void OnModeChanged(GameMode from, GameMode to)
        {
            if (to == GameMode.Fight && Phase != Phase.Title) { Ctl.SetCursor(true); Rig.Snap = true; var P = Local; if (P != null) { Ctl.Yaw = P.Input.CamYaw; Ctl.Pitch = P.Input.CamPitch; } }
            if (to == GameMode.Dialogue || to == GameMode.Dead || to == GameMode.Map || to == GameMode.Wait) { Ctl.SetCursor(false); }
            if (to == GameMode.Town) { Ctl.SetCursor(true); Rig.Snap = true; }
        }

        void OnGUI()
        {
            if (Sim == null) return;
            PmGui.Begin(); try { DrawGui(); } finally { PmGui.End(); }
        }
        void DrawGui()
        {
            var cjk = Fonts.Cjk; if ((object)GUI.skin.font != cjk) GUI.skin.font = cjk;
            bool lobby = Net.NetBootstrap.Runtime != null && Net.NetBootstrap.Runtime.Lobby != null && Net.NetBootstrap.Runtime.Lobby.Visible;
            bool room = Net.NetBootstrap.Runtime != null && Net.NetBootstrap.Runtime.Room != null && Net.NetBootstrap.Runtime.Room.Visible && Net.NetBootstrap.Runtime.Session != null && Net.NetBootstrap.Runtime.Session.Room != null;
            Hud.Draw(Sim.Mode == GameMode.Fight || Sim.Mode == GameMode.Dead);
            if (lobby && Phase == Phase.Title && !(Net.NetBootstrap.Runtime.Session != null && Net.NetBootstrap.Runtime.Session.IsActive))
            { if (Button(new Rect(Screen.width - 170, 12, 150, 36), "返回标题")) Net.NetBootstrap.Runtime.Lobby.Visible = false; }
            if (Phase == Phase.Title && !lobby) DrawTitle();
            else if (Phase == Phase.Map) DrawMap();
            else if (Phase == Phase.Town) DrawTownHud();
            if (_cultivationOpen) DrawCultivationMenu();
            if (Phase == Phase.Net) DrawNetHud();
            DrawChoice();
            SenseView.PanelOpen = Dev != null && Dev.Open;      // F2 面板开着时画气血法力条(SenseView)
            if (Dev != null) Dev.Draw();
            DrawNpcCommandHud();
            DrawEvilHud();      // 邪道线关卡目标/胜负(GameApp.Evil.cs)
            DrawHuntHud();      // 正道第四章 围猎撼山兕(GameApp.Hunt.cs)
            DrawRescueHud();    // 正道第五章 驰援 · 锁龙涧(GameApp.Rescue.cs)
            DrawGuanxingHud();  // 正道第六章 酣战 · 观星楼(GameApp.Guanxing.cs)
            DrawTowerHud();     // 试剑塔(GameApp.Tower.cs)
            DrawEvil4Hud();     // 邪道第四章 断云谷夺丹(GameApp.Evil4.cs)
            DrawEvil5Hud();     // 邪道第五章 皇城(GameApp.Evil5.cs)
            DrawBag();          // 背包(Backpack.cs), 画在最上层
        }

        // ------------------------------------------------------------ 开局 / 演武场
        public void ToTitle()
        {
            Phase = Phase.Title; Sim.Mode = GameMode.Title; Hud.BigMessage = ""; Hud.TopText = ""; Ctl.SetCursor(false); Hud.FadeTarget = 0;
            if (Net.NetBootstrap.Runtime != null) { var lv = Net.NetBootstrap.Runtime.Lobby; if (lv != null) lv.Visible = false; }
            if (_sceneKind != "plaza") Sim.LoadScene("plaza");
            Sim.RemoveEnemies(); _cineCenter = new Vector3(0, 0, 5);
            foreach (var n in _npcs) if (n.View != null) n.View.Destroy(); _npcs.Clear();
        }

        /// <summary>演武场: kind = puppet / zhaoling / cloudgroup; 全装备方便体验所有机制。</summary>
        public void StartArena(string kind)
        {
            if (Phase == Phase.Net) return;
            Dev.Open = false; Ctl.InputBlocked = false; Hud.BigMessage = "";
            Phase = Phase.Arena; var P = Sim.Player;
            P.Gongfa = new List<GongfaLv> { new GongfaLv("qingyun", 3), new GongfaLv("guanwei", 2), new GongfaLv("juyun", 2), new GongfaLv("wudu", 1) };
            P.Realm = Tuning.R_JIDI; P.Stage = 2;
            P.Loadout = new Loadout { Swords = 3, Guard = true, Jade = false, Qi = true, Blink = true, Wave = true, Mist = true, Pofog = 2, Palm = true };
            Sim.EnsurePools(P); Sim.ResetActor(P); Sim.ApplyRealm(P);
            Sim.SandboxScene = kind == "cloudgroup" ? "cloud" : "plaza";
            Sim.EnemyRealm = Tuning.R_JIDI; Sim.StartFight(kind, true);
        }

        public void Retry()
        {
            Hud.BigMessage = "";
            if (Sim.Spar) { Sim.EndSpar(false); return; }
            if (Phase == Phase.Story && Sim.FightKind != null) { Sim.Sandbox = false; Sim.StartFight(Sim.FightKind); }
            else if (Sim.FightKind != null) Sim.StartFight(Sim.FightKind, Sim.Sandbox);
        }

        public void SetLocalOverride(Actor a) { LocalOverride = a; }
        public void FadeThen(Action a) { StartCoroutine(FadeRoutine(a)); }
        IEnumerator FadeRoutine(Action a)
        {
            Hud.FadeTarget = 1; float t = 0; while (!Hud.FadedOut && t < 2) { t += Time.unscaledDeltaTime; yield return null; }
            if (a != null) a(); Hud.FadeTarget = 0;
        }
    }
}

