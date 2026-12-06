using System;
using System.Collections;
using System.IO;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 开发用: 编辑器里按指令文件自动演示并截图(供 AI 迭代画面)。仅在 Editor 且存在 C:/QingyunUnity/cmd/shot.json 时启用。
    /// shot.json = ["arena puppet","wait 3","shot a", "town hall", "up 20", "cam 0.5 -0.2", "title", "spar zhaoling", ...]
    /// 完成后写 cmd/done.flag, 编辑器侧脚本据此退出播放。
    /// </summary>
    [DefaultExecutionOrder(100)]      // 在 VrmPose(IK) 之后: handcam 取到本帧的手位置
    public class AutoShot : MonoBehaviour
    {
        // 工程根目录/cmd: 不绑定具体机器盘符, 换机器/换目录也能用。
        /// <summary>打包后的 exe 里设环境变量 QY_AUTOSHOT_DIR(放 shot.json 的目录)也能跑同一套截图脚本, 跑完自动退出。</summary>
        static readonly string EnvDir = System.Environment.GetEnvironmentVariable("QY_AUTOSHOT_DIR");
        public static readonly string Dir = (string.IsNullOrEmpty(EnvDir) ? Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Application.dataPath)), "cmd") : EnvDir).Replace('\\', '/');
        public static bool Wanted() { return (Application.isEditor || !string.IsNullOrEmpty(EnvDir)) && File.Exists(Dir + "/shot.json"); }

        IEnumerator Start()
        {
            DontDestroyOnLoad(gameObject);
            yield return null; yield return null;
            var G = GameApp.I; int guard = 0; while (G == null && guard++ < 100) { yield return null; G = GameApp.I; }
            string[] steps = null; string err = "";
            try { steps = Newtonsoft.Json.JsonConvert.DeserializeObject<string[]>(File.ReadAllText(Dir + "/shot.json")); } catch (Exception e) { err = e.Message; }
            try { File.Delete(Dir + "/shot.json"); } catch (Exception) { }
            Directory.CreateDirectory(Dir + "/out");
            if (steps == null) { File.WriteAllText(Dir + "/done.flag", "bad json " + err); yield break; }
            string log = "";
            foreach (var st in steps)
            {
                var a = st.Trim().Split(' '); string c = a[0];
                try
                {
                    if (c == "wait") { }
                    else if (c == "arena") G.StartArena(a.Length > 1 ? a[1] : "puppet");
                    else if (c == "title") G.ToTitle();
                    else if (c == "town") G.DebugEnterSite(a.Length > 1 ? a[1] : "plaza");
                    else if (c == "spar") { Hud_Spar(G, a.Length > 1 ? a[1] : "puppet"); }
                    else if (c == "up") { var P = G.Local; P.Pos.Y += float.Parse(a[1]); if (G.Sim.T.REALMS[P.Realm].Fly) { P.Fly = true; P.OnGround = false; } }
                    else if (c == "cam") { G.Ctl.Yaw = float.Parse(a[1]); G.Ctl.Pitch = float.Parse(a[2]); }
                    else if (c == "walk") { var P = G.Local; P.Pos.X = float.Parse(a[1]); P.Pos.Z = float.Parse(a[2]); }
                    else if (c == "front") G.Rig.DebugFront = float.Parse(a[1]);
                else if (c == "fp") G.Ctl.FirstPerson = a.Length > 1 ? float.Parse(a[1]) > .5f : true;
                    else if (c == "mist") G.Sim.KeyMist(G.Local);
                    else if (c == "emist") { foreach (var A in G.Sim.Actors) { if (A.IsPlayer || A.Team == G.Local.Team) continue; var m = G.Sim.Mists[0]; m.On = true; m.Live = true; m.Age = 1; m.C = A.Chest; m.R = 14; m.R2 = 196; m.Life = m.Max = 40; m.Tier = A.Realm; m.Team = A.Team; m.Owner = A; G.Sim.MistN = 1; break; } }
                    else if (c == "palm") { G.Local.Loadout.Palm = true; G.Local.PalmCd = 0; G.Local.Ling = G.Local.MaxLing; G.Sim.KeyCastSpell(G.Local, true); }
                    else if (c == "realm") { G.Local.Realm = int.Parse(a[1]); G.Sim.ApplyRealm(G.Local); }
                    else if (c == "look") { foreach (var A in G.Sim.Actors) { if (A.IsPlayer || A.Team == G.Local.Team) continue; var d = A.Chest - G.Local.Chest; G.Ctl.Yaw = MathUtil.LookYaw(d.X, -d.Z); G.Ctl.Pitch = -.02f; break; } }      // Ctl.Yaw=0 朝 -Z
                    else if (c == "foes") { foreach (var A in G.Sim.Actors) log += A.Name + " realm=" + A.Realm + " ph=" + A.Phantom + " yd=" + A.Loadout.Yudeng + " orb=" + A.Loadout.Orb + " dead=" + A.Dead + " root=" + A.RootT + " pos=" + A.Pos + " hid=" + A.Hid + " inMist=" + (A.InMist != null) + " sees=" + (A != G.Local && G.Sim.SenseSees(G.Local, A)) + " dist=" + A.Chest.DistanceTo(G.Local.Chest) + " | "; }
                    else if (c == "weps") { foreach (var w in G.Sim.Weapons) if (w.Owner != null && !w.Owner.IsPlayer && (w.Flying || w.IsFinger || w.IsPestle)) log += "wep " + w.Owner.Name + " " + w.Style + " " + w.State + " " + w.Pos + " | "; }
                    else if (c == "kill") { foreach (var A in G.Sim.Actors) if (A.Name == a[1] && !A.Dead) { G.Sim.KillActor(A); log += "killed " + A.Name + " | "; break; } }
                    else if (c == "camfoe") { CamFoe = a.Length > 1 ? a[1] : null; }      // camfoe <名字>: 镜头跟拍该角色(同 camjr 的取景); camfoe 关闭
                    else if (c == "above") { var pp = U.V(G.Local.Pos); foreach (var rr in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) { var b = rr.bounds.center; if (rr.enabled && rr.gameObject.activeInHierarchy && Mathf.Abs(b.x - pp.x) < 3 && Mathf.Abs(b.z - pp.z) < 3 && b.y > pp.y + 2.0f && b.y < pp.y + 6f) { string path = rr.name; var tr = rr.transform.parent; int n = 0; while (tr != null && n++ < 5) { path = tr.name + "/" + path; tr = tr.parent; } log += path + " y=" + (b.y - pp.y) + " | "; } } }
                    else if (c == "ch3") G.StartChapter3Entry();
                    else if (c == "bag") log += G.BagShot(a);      // bag open|close|tab N|equip id|unequip id|bind 动作 键码|capture 动作|swap|cancel|reset|clearsave|info: 背包(Backpack.cs)
                    else if (c == "npccmd") log += G.NpcCmdShot(a);      // npccmd open|say <文字>|esc|info: 战斗指令框(NpcCommandBehavior.cs)
                    else if (c == "flow") log += G.DebugFlow(a);      // 旅程/章节流程(GameApp.Journey.cs DebugFlow)
                    else if (c == "tower") log += G.TowerShot(a);      // 试剑塔: tower menu [门派] / tower N [门派] / tower win|god|unlock|phase K(GameApp.Tower.cs)
                    else if (c == "ch4" || c == "hunt" || c == "huntcam" || c == "beastact" || c == "huntinfo") log += G.HuntShot(a);      // 正道第四章 围猎撼山兕(GameApp.Hunt.cs)
                    else if (c == "ch5" || c == "rescue" || c.StartsWith("rs")) log += G.RescueShot(a);      // 正道第五章 驰援(GameApp.Rescue.cs)
                    else if (c == "ch6" || c.StartsWith("gx")) log += G.GuanxingShot(a);      // 正道第六章 酣战 · 观星楼(GameApp.Guanxing.cs)
                    else if (c == "evil4" || c.StartsWith("ev4")) log += G.Evil4Shot(a);      // 邪道第四章 断云谷夺丹(GameApp.Evil4.cs)
                    else if (c == "evil5" || c.StartsWith("ev5")) log += G.Evil5Shot(a);      // 邪道第五章 皇城(GameApp.Evil5.cs)
                    else if (c.StartsWith("ev2")) log += G.TempleShot(a);      // 邪道第二章 灵光寺: 护寺阵 / 元婴驰援(GameApp.Temple.cs)
                    else if (c == "pinfo") log +="pos=" + G.Local.Pos + " assist=" + G.Sim.Assist + " gf=" + G.Sim.GongfaLv(G.Local, "guanwei") + " env=" + G.Sim.Env.Kind + " cols=" + G.Sim.Env.Colliders.Count + " | ";
                    else if (c == "camjr") { CamJr = float.Parse(a[1]); CamJrH = a.Length > 2 ? float.Parse(a[2]) : 4f; }      // camjr d h: 镜头跟拍沈砚(前侧方 d 米, 高 h 米); camjr 0 关闭
                    else if (c == "jinfo") { var J = G.Sim.Junior; log += "t=" + Time.timeSinceLevelLoad.ToString("0.0") + " "; if (J == null) log += "junior=null | "; else log += "junior pos=" + J.Pos + " fly=" + J.Fly + " gone=" + J.Gone + " dead=" + J.Dead + " hp=" + J.Hp + " vel=" + J.Vel + " ground=" + G.Sim.FloorAt(J.Pos.X, J.Pos.Z) + " | "; var cnt = new System.Collections.Generic.Dictionary<MortalState, int>(); float near = 0; int nn = 0; foreach (var m in G.Sim.Mortals) { cnt[m.State] = cnt.TryGetValue(m.State, out var q) ? q + 1 : 1; if (J != null && m.Pos.DistanceTo(J.Pos) < 12) { nn++; near += m.Pos.DistanceTo(J.Pos); } } foreach (var kv in cnt) log += kv.Key + "=" + kv.Value + " "; log += "near12=" + nn + " | "; }
                    else if (c == "fight") { G.Sim.T.God = true; G.Phase = Phase.Story; G.Sim.StartFight(a[1]); G.Sim.Ready = 0; }      // fight <kind>: 正式阵容开打(玩家无敌, 供测帧率)
                    else if (c == "birdfight") { G.Sim.StartFight("town_blood_pit", true); G.Sim.Ready = 0; }
                    else if (c == "tobird") { foreach (var A in G.Sim.Actors) if (A.Kind == "blood_bird") { var P = G.Local; var d = A.Pos - P.Pos; P.Pos = A.Pos + new Vec3(0, 0, -9) + new Vec3(0, 0, 0); P.Pos.Y = A.Pos.Y; P.Fly = true; P.OnGround = false; G.Ctl.Yaw = MathUtil.LookYaw(0, 1); G.Ctl.Pitch = 0; log += "bird=" + A.Pos + " | "; break; } }
                    else if (c == "chars") CharLineup.Show(a);      // chars [距离] [转角] [old]: 镜头前摆一排人物(CharLineup.cs)
                    else if (c == "charrun") CharLineup.Run(a);      // charrun 速度 相位(弧度, -1=循环) | off: 让 chars 摆出的一排人原地跑, 定格在步态某一相位
                    else if (c == "act") { if (a[1] == "ctl") G.Sim.CtlStart(G.Local, null); else G.Sim.PressAct(G.Local, a[1]); }      // act sword|wave|ctl: 发剑/剑气/御剑
                    else if (c == "showbird") { var cm = Camera.main; var fa = new Actor { Kind = "blood_bird", Name = "血羽妖禽", Team = Team.Enemy }; var vv = new ActorView(fa, null); var fw = cm.transform.forward; fw.y = 0; fw.Normalize(); vv.Root.transform.position = cm.transform.position + fw * float.Parse(a.Length > 1 ? a[1] : "9") - Vector3.up * 2.2f; vv.Root.transform.rotation = Quaternion.LookRotation(-fw + cm.transform.right * .45f, Vector3.up); }
                    else if (c == "audioinfo") { var src = GameAudio.Instance != null ? GameAudio.Instance.GetComponentInChildren<AudioSource>(true) : null; foreach (var asr in GameAudio.Instance.GetComponentsInChildren<AudioSource>(true)) if (asr.clip != null && asr.gameObject.name == "BGM") log += "bgm clip=" + asr.clip.name + " len=" + asr.clip.length + " playing=" + asr.isPlaying + " vol=" + asr.volume + " | "; }
                    else if (c == "nethost") { G.OpenNet(); var rt0 = Qingyun.Net.NetBootstrap.Runtime; rt0.Session.StartHost(7777, "测试", Qingyun.Net.Wire.NetGameMode.Arena3v3); log += "nethost " + (rt0.Session.Room != null) + " | "; }
                    else if (c == "netai") { var rt1 = Qingyun.Net.NetBootstrap.Runtime; int tm = int.Parse(a[1]), nn = int.Parse(a[2]); for (int i = 0; i < nn; i++) { var cmd = new Qingyun.Net.Wire.RoomCmd(); cmd.Kind = Qingyun.Net.Wire.RoomCmdKind.AddAi; cmd.Seat = (byte)Qingyun.Net.Wire.RoomState.SeatId(tm, i + (tm == 0 ? 1 : 0)); string er; rt1.Session.Room.Apply(rt1.Session.LocalClientId, cmd, out er); if (er != null) log += "ai err " + er + " | "; } }
                    else if (c == "netstart") { var rt2 = Qingyun.Net.NetBootstrap.Runtime; string er2; var ok = rt2.Session.Room.StartCountdown(out er2); log += "countdown " + ok + " " + er2 + " | "; if (ok) { while (rt2.Session.Room.State.Countdown > 0) rt2.Session.Room.TickCountdown(); rt2.Director.HostStartTeamMatch(); } }
                    else if (c == "netcount") { int z = 0, x = 0; foreach (var A in G.Sim.Actors) { if (A.Team == Team.Player) z++; else x++; } log += "actors zheng=" + z + " xie=" + x + " | "; }
                    else if (c == "fp") G.Ctl.FirstPerson = a[1] == "1";
                    else if (c == "sense") { G.Sim.Assist = true; }
                    else if (c == "post") Art.PostWeight(float.Parse(a[1]));
                    else if (c == "fabao") log += "fabao " + FabaoModels.Showcase(a.Length > 1 ? a[1] : "all", a.Length > 2 ? float.Parse(a[2]) : 3f) + " | ";      // fabao <id,id|all> <距离>: 法宝精模展台
                    else if (c == "meadow") log += MeadowScene.Command(a);      // meadow [off|time N|ground x z tx tz]: 日间草甸展台(MeadowScene.cs)
                    else if (c == "nature") log += NatureScene.Command(a);      // nature [off|view a..m|time N|tier low|mid|high|info]: 自然效果演示台(NatureScene.cs, 网页 nature.js 的移植)
                    else if (c == "shanmen") log += ShanmenDay.Command(a);      // shanmen grass|shadow|atmo 0|1: 山门白昼各层开关(ShanmenDay.cs)
                    else if (c == "fabaorot") FabaoModels.Rotate(float.Parse(a[1]));
                    else if (c == "camat") { CamAt = a.Length >= 7; if (CamAt) { CamAtP = new Vector3(float.Parse(a[1]), float.Parse(a[2]), float.Parse(a[3])); CamAtT = new Vector3(float.Parse(a[4]), float.Parse(a[5]), float.Parse(a[6])); CamAtFov = a.Length >= 8 ? float.Parse(a[7]) : 0; } }      // camat px py pz tx ty tz [fov]: 固定机位(Unity 坐标, 可选竖直视角); camat 关闭
                    else if (c == "gorgefx") RescueScene.GorgeFx.Skip = a.Length > 1 && a[1] == "off";
                    else if (c == "dressfx") NatureDress.Fx.Skip = a.Length > 1 && a[1] == "off";      // dressfx off|on: 各关换装的草 / 树冠 / 落叶开关(NatureDress.cs, 测帧对照)
                    else if (c == "hide" && a.Length > 1)
                    {      // hide 名字前缀 [on]: 关掉(on = 打开)名字以此开头的网格渲染器, 测帧时间时找贵的那一项
                        int nh = 0; bool show = a.Length > 2 && a[2] == "on";
                        foreach (var r in FindObjectsByType<MeshRenderer>(FindObjectsInactive.Exclude, FindObjectsSortMode.None)) if (r.gameObject.name.StartsWith(a[1])) { r.enabled = show; nh++; }
                        log += "hide " + a[1] + " " + nh + " | ";
                    }
                    else if (c == "vsync") { QualitySettings.vSyncCount = a.Length > 1 ? int.Parse(a[1]) : 1; Application.targetFrameRate = -1; log += "vsync " + QualitySettings.vSyncCount + " | "; }      // vsync 0: 测帧时间时不被刷新率卡住(只改运行时, 不存盘)
                    else if (c == "webcam") { CamAt = a.Length >= 7; if (CamAt) { CamAtP = new Vector3(float.Parse(a[1]), float.Parse(a[2]), -float.Parse(a[3])); CamAtT = new Vector3(float.Parse(a[4]), float.Parse(a[5]), -float.Parse(a[6])); CamAtFov = a.Length >= 8 ? float.Parse(a[7]) : 0; } }      // webcam px py pz tx ty tz [fov]: 同 camat, 但用网页调试台(WebLab)/Sim 坐标(z 取反), 对齐 shanmen.js 的 VIEWS
                    else if (c == "flylean") { ForceLean = a.Length >= 3; if (ForceLean) { ForceVf = float.Parse(a[1]); ForceVr = float.Parse(a[2]); } }      // flylean vf vr: 本机角色按此速度(前/右, m/s)算倾斜(飞行前冲/转弯姿势); flylean off
                    else if (c == "slashat") log += SlashAt(G, float.Parse(a[1]));      // slashat u: 主角贴近最近的敌人起一次随身剑近身斩, 挥到相位 u 时冻结时间(u&gt;1 = 收招, 1+r); 之后用 rwait / shot / unfreeze
                    else if (c == "unfreeze") { Time.timeScale = 1; FreezeU = -1; }
                    else if (c == "freeze") Time.timeScale = 0;
                    else if (c == "nosense") G.Sim.Assist = false;      // nosense: 关神识(截图时不挂满姓名条)      // freeze: 冻结时间(之后用 rwait / shot / unfreeze)
                    else if (c == "markgx") log += GxMarkCam(G, a);      // markgx [距离] [侧偏]: 主角站到四层机关柱朝天井一侧, 固定机位从主角身后看柱子; markgx break = 打断它(浑天仪炸开)
                    else if (c == "wx") log += WxCmd(G, a);      // wx give 行 [化] [次数] [量] | draw | cast | imbue | aim | st 状态 秒 [self|foe|名字] | info: 基础五行诀(WuxingFx.cs / Hud.Wuxing.cs)
                    else if (c == "camrel") { CamRel = a.Length >= 4; if (CamRel) { CamRelD = float.Parse(a[1]); CamRelH = float.Parse(a[2]); CamRelYaw = float.Parse(a[3]); } }      // camrel 距离 高度 方位角: 镜头绕主角(0 = 正前方), 看胸口; camrel 关闭
                    else if (c == "lookgx") log += GxLook(G, a);      // lookgx ally|foe 兵种|序号 [距离 高度 方位角 第几个]: 镜头对准观星楼某个凡人兵
                    else if (c == "posegx") log += GxPose(G, a);      // posegx ally|foe 兵种 第几个 wind|strike|aim 秒: 把该兵的动作摆到某一刻并冻结时间(调试凡人挥砍/拉弓)
                    else if (c == "god") G.Sim.T.God = a.Length < 2 || a[1] != "0";      // god [0]: 玩家无敌(截图时不被打死打断姿势)
                    else if (c == "handcam") { HandCam = a.Length >= 5; if (HandCam) { HandCamR = a[1] != "L"; HandCamD = float.Parse(a[2]); HandCamYaw = float.Parse(a[3]); HandCamPitch = float.Parse(a[4]); } }      // handcam R|L 距离 方位角 俯仰: 镜头近拍本机角色的手(方位角相对角色朝向, 0=正前方); handcam off
                    else if (c == "banner") G.Hud.ShowBanner(st.Trim().Substring(7), 1);      // banner <文字>: 标题卡截图
                    else if (c == "cine") G.Sim.Mode = GameMode.Wait;
                    else if (c == "gvec") Shader.SetGlobalVector(a[1], new Vector4(float.Parse(a[2]), float.Parse(a[3]), float.Parse(a[4]), float.Parse(a[5])));      // gvec <全局名> x y z w: 调氛围参数(QYAtmo.hlsl)不用重编译
                    else if (c == "gget") { for (int gi = 1; gi < a.Length; gi++) log += a[gi] + "=" + Shader.GetGlobalVector(a[gi]).ToString("F5") + " | "; }      // gget <全局名>...: 读氛围参数
                    else if (c == "sun") { var sn = Scenery.Sun; if (a.Length == 2 && a[1] == "on") sn.enabled = true; if (a.Length > 3) sn.transform.rotation = Quaternion.LookRotation(-new Vector3(float.Parse(a[1]), float.Parse(a[2]), float.Parse(a[3])).normalized); if (a.Length > 4) sn.intensity = float.Parse(a[4]); log += "sun dir=" + (-sn.transform.forward) + " sh=" + sn.shadows + " i=" + sn.intensity + " on=" + sn.isActiveAndEnabled + " en=" + sn.enabled + " self=" + sn.gameObject.activeSelf + " hier=" + sn.gameObject.activeInHierarchy + " mask=" + sn.cullingMask + " parent=" + (sn.transform.parent != null ? sn.transform.parent.name : "-") + " mlc=" + Shader.GetGlobalVector("_MainLightColor") + " mlp=" + Shader.GetGlobalVector("_MainLightPosition") + " atmo=" + Shader.GetGlobalVector("_QYAtmo") + " rsSun=" + (RenderSettings.sun != null ? RenderSettings.sun.name : "-") + " | "; }      // sun dx dy dz [强度]: 主光方向(指向光源)
                    else if (c == "haze") { foreach (var rr in UnityEngine.Object.FindObjectsByType<MeshRenderer>(FindObjectsSortMode.None)) if (rr.name == "hazeRing") rr.enabled = a[1] == "1"; }      // haze 0/1: 远景雾带开关(同场景对比帧率)      // cine: 切到过场环绕镜头(截图看取景用)
                    else if (c == "dlg") { G.Hud.StartDialogue(new System.Collections.Generic.List<DialogueLine> { new DialogueLine(a.Length > 1 ? a[1] : "林霜", "云海之下便是凡人村落。此战只许胜，不许把邪修引下去——你可听明白了？") }, null); }      // dlg <说话人>: 对白框截图
                    else if (c == "log") log +="fog " + RenderSettings.fogColor + " d=" + RenderSettings.fogDensity + " amb " + RenderSettings.ambientLight + " sun " + (Scenery.Sun != null ? Scenery.Sun.color + " i=" + Scenery.Sun.intensity : "null") + " rp=" + UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline + "|";
                }
                catch (Exception e) { log += c + ": " + e.Message + "\n"; }
                if (c == "wait") yield return new WaitForSeconds(float.Parse(a[1]));
                else if (c == "rwait") yield return new WaitForSecondsRealtime(float.Parse(a[1]));      // 冻结时间(timeScale 0)时也能等
                else if (c == "vrm")
                {
                    GameObject vrmGo = null; yield return VrmLoader.Load(a.Length > 1 ? a[1] : VrmLoader.DefaultPath, g => vrmGo = g);
                    if (vrmGo != null) { var cm = Camera.main; var fw = cm.transform.forward; fw.y = 0; fw.Normalize(); vrmGo.transform.position = cm.transform.position + fw * 4f - Vector3.up * 1.6f; vrmGo.transform.rotation = Quaternion.LookRotation(-fw, Vector3.up); log += "vrm ok " + vrmGo.name + " | "; var an = vrmGo.GetComponent<Animator>(); if (an != null) { var ul = an.GetBoneTransform(HumanBodyBones.LeftUpperArm); var ur = an.GetBoneTransform(HumanBodyBones.RightUpperArm); if (ul != null) ul.localRotation *= Quaternion.Euler(0, 0, 65); if (ur != null) ur.localRotation *= Quaternion.Euler(0, 0, -65); }
                        if (a.Length > 2 && a[2] == "style") VrmStyle.Apply(vrmGo, VrmStyle.Daoist);
                        if (a.Length > 2 && a[2] == "probe") foreach (var rr in vrmGo.GetComponentsInChildren<Renderer>()) foreach (var mm in rr.sharedMaterials) { string n = mm.name; Color pc = Color.white; if (n.Contains("CLOTH_01")) pc = Color.red; else if (n.Contains("CLOTH_02")) pc = Color.green; else if (n.Contains("CLOTH_03")) pc = Color.blue; else if (n.Contains("Shoes")) pc = Color.yellow; else continue; mm.SetTexture("_MainTex", Texture2D.whiteTexture); mm.SetColor("_Color", pc); mm.SetColor("_ShadeColor", pc * .6f); mm.SetTexture("_ShadeTex", Texture2D.whiteTexture); } foreach (var rr in vrmGo.GetComponentsInChildren<Renderer>()) { log += rr.name + "{"; foreach (var mm in rr.sharedMaterials) log += mm.name + ":" + mm.shader.name + ":" + (mm.HasProperty("_Color") ? mm.GetColor("_Color").ToString() : "-") + ";"; log += "} "; } }
                    else log += "vrm FAILED | ";
                }
                else if (c == "perf")
                {   // perf <秒> <标签>: 采样帧时间 + 渲染/脚本统计, 写进 done.flag 的日志
                    float dur = a.Length > 1 ? float.Parse(a[1]) : 5; string tag = a.Length > 2 ? a[2] : "perf";
                    string[] names = { "Main Thread", "Render Thread", "Batches Count", "SetPass Calls Count", "Draw Calls Count", "Triangles Count", "GC Allocated In Frame",
                        "BehaviourUpdate", "PreLateUpdate.ScriptRunBehaviourLateUpdate", "FixedBehaviourUpdate", "UniversalRenderTotal", "Gfx.WaitForPresentOnGfxThread", "GUI.Repaint", "PostLateUpdate.UpdateAllRenderers", "Shadows.RenderShadowMap", "MainLightShadow", "ParticleSystem.Update",
                        "FixedUpdate.ScriptRunBehaviourFixedUpdate", "Update.ScriptRunBehaviourUpdate", "QY.SimStep", "QY.WorldSync", "QY.ActorViews", "QY.WeaponViews", "QY.VrmPose", "QY.CityCrowd", "QY.Evil5Ship", "QY.OnGUI", "PostLateUpdate.FinishFrameRendering", "CullScriptable", "RenderPipelineManager.DoRenderLoop_Internal()", "PreLateUpdate.DirectorUpdateAnimationEnd", "PostLateUpdate.UpdateCustomRenderTextures", "GPU Frame Time", "CPU Main Thread Frame Time", "CPU Render Thread Frame Time", "Gfx.PresentFrame", "Gfx.WaitForGfxCommandsFromMainThread", "Camera.Render", "Inl_DrawOpaqueObjects", "Inl_DrawTransparentObjects", "GC.Alloc" };
                    var recs = new System.Collections.Generic.List<Unity.Profiling.ProfilerRecorder>();
                    foreach (var nm in names) { var pr = new Unity.Profiling.ProfilerRecorder(nm, 1); if (!pr.IsRunning) pr.Start(); recs.Add(pr); }
                    var sums = new double[names.Length]; var maxs = new double[names.Length]; int frames = 0; float t0 = Time.realtimeSinceStartup; float worst = 0;
                    var dts = new System.Collections.Generic.List<float>();
                    yield return null;
                    while (Time.realtimeSinceStartup - t0 < dur)
                    {
                        yield return null; frames++; dts.Add(Time.unscaledDeltaTime); worst = Mathf.Max(worst, Time.unscaledDeltaTime);
                        for (int i = 0; i < recs.Count; i++) { var r = recs[i]; if (!r.Valid) continue; double v = r.LastValue; sums[i] += v; if (v > maxs[i]) maxs[i] = v; }
                    }
                    float el = Time.realtimeSinceStartup - t0; dts.Sort();
                    const string NL = "\n";
                    log += NL + "[" + tag + "] fps=" + (frames / el).ToString("F1") + " p50=" + (dts[dts.Count / 2] * 1000).ToString("F1") + "ms p95=" + (dts[(int)(dts.Count * .95f)] * 1000).ToString("F1") + "ms worst=" + (worst * 1000).ToString("F1") + "ms" + NL;
                    for (int i = 0; i < recs.Count; i++)
                    {
                        var r = recs[i]; if (!r.Valid) { log += "  " + names[i] + ": n/a" + NL; r.Dispose(); continue; }
                        bool ns = r.UnitType == Unity.Profiling.ProfilerMarkerDataUnit.TimeNanoseconds; double avg = sums[i] / Mathf.Max(1, frames);
                        log += "  " + names[i] + ": avg " + (ns ? (avg / 1e6).ToString("F2") + "ms" : avg.ToString("F0")) + "  max " + (ns ? (maxs[i] / 1e6).ToString("F2") + "ms" : maxs[i].ToString("F0")) + NL; r.Dispose();
                    }
                    var rends = UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None); int onR = 0, shad = 0; var mats = new System.Collections.Generic.HashSet<Material>();
                    foreach (var r in rends) { if (!r.enabled || !r.gameObject.activeInHierarchy) continue; onR++; if (r.shadowCastingMode != UnityEngine.Rendering.ShadowCastingMode.Off) shad++; foreach (var m in r.sharedMaterials) if (m != null) mats.Add(m); }
                    log += "  renderers=" + rends.Length + " active=" + onR + " castShadow=" + shad + " materials=" + mats.Count
                        + " textmesh=" + UnityEngine.Object.FindObjectsByType<TextMesh>(FindObjectsSortMode.None).Length
                        + " behaviours=" + UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None).Length
                        + " particles=" + UnityEngine.Object.FindObjectsByType<ParticleSystem>(FindObjectsSortMode.None).Length
                        + " lights=" + UnityEngine.Object.FindObjectsByType<Light>(FindObjectsSortMode.None).Length
                        + " gos=" + UnityEngine.Object.FindObjectsByType<Transform>(FindObjectsSortMode.None).Length + NL;
                    var byType = new System.Collections.Generic.Dictionary<string, int>(); foreach (var mb in UnityEngine.Object.FindObjectsByType<MonoBehaviour>(FindObjectsSortMode.None)) { var tn = mb.GetType().Name; byType[tn] = byType.TryGetValue(tn, out var q) ? q + 1 : 1; }
                    foreach (var kv in byType) if (kv.Value >= 5) log += "  mb " + kv.Key + " x" + kv.Value + NL;
                    log += "  codeopt=" +
#if UNITY_EDITOR
                        UnityEditor.Compilation.CompilationPipeline.codeOptimization +
#else
                        (Debug.isDebugBuild ? "dev" : "release") +
#endif
                        " screen=" + Screen.width + "x" + Screen.height + " quality=" + QualitySettings.names[QualitySettings.GetQualityLevel()] + " vsync=" + QualitySettings.vSyncCount + NL;
                }
                else if (c == "shot")
                {
                    yield return new WaitForEndOfFrame();
                    var tex = ScreenCapture.CaptureScreenshotAsTexture();
                    try { File.WriteAllBytes(Dir + "/out/" + a[1] + ".png", tex.EncodeToPNG()); } catch (Exception e) { log += "shot: " + e.Message + "\n"; }
                    Destroy(tex);
                }
                else if (c == "slashat" || c == "posegx" || c == "unfreeze" || Time.timeScale <= 0) yield return new WaitForSecondsRealtime(.3f);      // 会冻结时间的命令: 按真实时间等
                else yield return new WaitForSeconds(.3f);
            }
            Time.timeScale = 1; FreezeU = -1;
            File.WriteAllText(Dir + "/done.flag", "ok\n" + log);
            if (!Application.isEditor) { try { File.Delete(Dir + "/shot.json"); } catch { } Application.Quit(); }
        }
        public static float CamJr, CamJrH = 4f; public static string CamFoe; public static bool CamAt; public static Vector3 CamAtP, CamAtT; public static float CamAtFov;
        public static bool ForceLean; public static float ForceVf, ForceVr;
        public static bool HandCam, HandCamR = true; public static float HandCamD = .45f, HandCamYaw, HandCamPitch;
        // ---- 挥剑/凡人动作截图(冻结在某一相位)
        public static float FreezeU = -1; static float _recT; public static bool CamRel; public static float CamRelD, CamRelH, CamRelYaw;
        /// <summary>
        /// 基础五行诀截图: wx give metal|wood|water|fire|earth [plain|jianmang|wind|rain|fog|lamp] [次数] [量]: 主角身前直接悬一团(满法力);
        /// wx draw / cast / imbue: 按键同一入口(摄取 / 放 / 附); wx aim: 准星对着的来源; wx st burn|wet|root|bind|lit|wind|heal|rain 秒 [self|foe|名字]: 给人挂状态;
        /// wx zone rain|lamp [距离]: 主角前方起一片雨幕/灯火; wx info。
        /// </summary>
        static string WxCmd(GameApp G, string[] a)
        {
            var S = G.Sim; var P = G.Local; string sub = a.Length > 1 ? a[1] : "info";
            Wx El(string n) => n == "metal" ? Wx.Metal : n == "wood" ? Wx.Wood : n == "water" ? Wx.Water : n == "fire" ? Wx.Fire : n == "earth" ? Wx.Earth : Wx.None;
            WxForm Fm(string n) => n == "jianmang" ? WxForm.Jianmang : n == "wind" ? WxForm.Wind : n == "rain" ? WxForm.Rain : n == "fog" ? WxForm.Fog : n == "lamp" ? WxForm.Lamp : WxForm.Plain;
            Actor Who(string n)
            {
                if (n == null || n == "self") return P;
                Actor best = null; float bd = 1e9f;
                foreach (var A in S.Actors) { if (A == P || A.Dead || A.Gone) continue; if (n == "foe" ? A.Team == P.Team : A.Name != n) continue; float d = A.Pos.DistanceTo(P.Pos); if (d < bd) { bd = d; best = A; } }
                return best;
            }
            switch (sub)
            {
                case "give":
                    P.WxEl = El(a[2]); P.WxForm = a.Length > 3 ? Fm(a[3]) : WxForm.Plain; P.WxN = a.Length > 4 ? int.Parse(a[4]) : 2; P.WxAmt = a.Length > 5 ? float.Parse(a[5]) : 1f; P.WxHoldT = 15f; P.Ling = P.MaxLing;
                    return "wx give " + P.WxEl + "/" + P.WxForm + " | ";
                case "draw": P.Ling = P.MaxLing; S.KeyWxDraw(P); return "wx draw src=" + (P.WxSrc != null ? P.WxSrc.Kind + "/" + P.WxSrc.El : "-") + " | ";
                case "cast": P.Ling = P.MaxLing; { int n0 = P.WxCasts; S.KeyWxCast(P); return "wx cast ok=" + (P.WxCasts > n0) + " | "; }
                case "imbue": S.KeyWxImbue(P); return "wx imbue pend=" + P.WxPend + " | ";
                case "aim": { var s = S.WxAimSource(P); return "wx aim " + (s != null ? s.Kind + "/" + s.El + " at " + s.Point : "-") + " | "; }
                case "st":
                    {
                        var B = Who(a.Length > 4 ? a[4] : "self"); if (B == null) return "wx st: nobody | "; float t = a.Length > 3 ? float.Parse(a[3]) : 6f;
                        switch (a[2]) { case "burn": B.WxBurnT = t; break; case "wet": B.WxWetT = t; break; case "root": B.RootT = t; break; case "bind": B.Bind = t; B.BindMax = t; break; case "lit": B.WxLitT = t; break; case "wind": B.WxWindT = t; break; case "heal": B.WxHealT = t; break; case "rain": B.WxRainT = t; break; }
                        return "wx st " + a[2] + " on " + B.Name + " | ";
                    }
                case "skill":
                    {   // wx skill beam|palm: 五行妙诀 / 五行掌诀(吃身前那团)
                        bool palm = a.Length > 2 && a[2] == "palm"; P.Ling = P.MaxLing;
                        if (palm) { P.Loadout.Palm = true; P.PalmCd = 0; } else { if (P.Loadout.Pofog <= 0) P.Loadout.Pofog = 1; P.Loadout.Nianhua = false; P.BeamCd = 0; }
                        S.KeyCastSpell(P, palm); return "wx skill " + (palm ? "palm" : "beam") + " fires=" + P.WxSkillFires + " | ";
                    }
                case "bats":
                    {   // wx bats [只数]: 主角带上血蝠契放一次(看几只是否分得开)
                        P.Loadout.Xuefu = true; P.XuefuN = a.Length > 2 ? int.Parse(a[2]) : 5; P.XuefuCd = 0; P.Ling = P.MaxLing; P.Hp = P.MaxHp;
                        S.KeyXuefu(P); int n = 0; foreach (var w in S.Weapons) if (w.Bat && w.Owner == P && w.State == WState.Fly) n++;
                        return "wx bats flying=" + n + " | ";
                    }
                case "hitwall":
                    {   // wx hitwall 比例: 把最近一道土墙打掉这么多耐久(看裂损)
                        float k = a.Length > 2 ? float.Parse(a[2]) : .5f; int n = 0;
                        foreach (var s in S.Env.Structures.ToArray()) if (s.Name == Wuxing.WallName && s.State != StructState.Destroyed) { S.DamageStructure(s, s.MaxHp * k, P); n++; }
                        return "wx hitwall " + n + " | ";
                    }
                case "zone":
                    {
                        float d = a.Length > 3 ? float.Parse(a[3]) : 8f; var f = new Vec3(MathF.Sin(P.Yaw), 0, MathF.Cos(P.Yaw)); var c = P.Pos + f * d;
                        S.WxZones.Add(new WxZone { Kind = a.Length > 2 && a[2] == "lamp" ? WxForm.Lamp : WxForm.Rain, C = c, R = 7f, Life = 30f, Max = 30f, Team = P.Team, Owner = P });
                        return "wx zone at " + c + " | ";
                    }
            }
            return "wx el=" + P.WxEl + "/" + P.WxForm + " n=" + P.WxN + " amt=" + P.WxAmt + " draw=" + P.WxDrawT + " pend=" + P.WxPend + " casts=" + P.WxCasts + " canUse=" + S.WxCanUse(P) + " | ";
        }

        static string GxMarkCam(GameApp G, string[] a)
        {
            var S = G.Sim; var gx = S.Gx; if (gx == null || gx.Marked == null) return "markgx: no marked pillar | ";
            var m = gx.Marked; var P = G.Local;
            if (a.Length > 1 && a[1] == "break")
            {   // 打断机关柱, 固定机位改看观星台(浑天仪 + 台面)
                if (m.State != StructState.Destroyed) S.DamageStructure(m, m.Hp + 1, P);
                var ar = GuanxingPlan.Armillary; CamAt = true; CamAtP = U.V(ar + new Vec3(17, 11, 20)); CamAtT = U.V(ar + new Vec3(0, 2.5f, 4)); CamAtFov = 0;
                return "markgx break blasted=" + gx.Blasted + " shocked=" + gx.Shocked.Count + " | ";
            }
            var b = m.Boxes[0]; float dist = a.Length > 1 ? float.Parse(a[1]) : 6f, side = a.Length > 2 ? float.Parse(a[2]) : 1.5f;
            var dir = new Vec3(GuanxingPlan.TC.X - b.X, 0, GuanxingPlan.TC.Z - b.Z); if (dir.LengthSq < .01f) dir = new Vec3(0, 0, 1); dir = dir.Normalized(); var sd = new Vec3(dir.Z, 0, -dir.X);
            dir = -dir;      // 站在背向天井的回廊一侧(天井一侧是空的, 站上去会掉下去)
            var foot = new Vec3(b.X, b.Y0, b.Z) + dir * dist + sd * side; P.Pos = foot; P.Vel = Vec3.Zero; P.Fly = false; P.OnGround = true; P.Yaw = MathUtil.LookYaw(-dir.X, -dir.Z);
            var eye = new Vec3(b.X, b.Y0, b.Z) + dir * (dist + 3f) + sd * (side * .2f) + new Vec3(0, 2.4f, 0); var look = new Vec3(b.X, b.Y0 + 2.6f, b.Z);
            CamAt = true; CamAtP = U.V(eye); CamAtT = U.V(look); CamAtFov = 0; G.Rig.Snap = true;
            return "markgx at " + new Vec3(b.X, b.Y0, b.Z) + " h=" + (b.Y1 - b.Y0) + " | ";
        }

        static string SlashAt(GameApp G, float u)
        {
            var P = G.Local; Actor tg = null; float best = 1e9f;
            foreach (var A in G.Sim.Actors) { if (A == P || A.Dead || A.Gone || A.Team == P.Team) continue; float d = A.Pos.DistanceTo(P.Pos); if (d < best) { best = d; tg = A; } }
            if (tg == null) return "slashat: no target | ";
            var fw = new Vec3(Mathf.Sin(tg.Yaw), 0, Mathf.Cos(tg.Yaw));
            P.Pos = new Vec3(tg.Pos.X + fw.X * 1.9f, tg.Pos.Y, tg.Pos.Z + fw.Z * 1.9f); P.Vel = Vec3.Zero; P.Yaw = MathUtil.LookYaw(tg.Pos.X - P.Pos.X, tg.Pos.Z - P.Pos.Z);
            P.MeleeCd = 0; P.SlashT = 0; P.ShieldUp = false; P.Stagger = 0; P.Ling = P.MaxLing; G.Sim.Ready = 0;
            { G.Ctl.Yaw = MathUtil.AngLerp(P.Yaw + Mathf.PI, P.Yaw + Mathf.PI, 1); G.Ctl.Pitch = -.05f; if (P.Input != null) P.Input.CamYaw = G.Ctl.Yaw; }      // 镜头(第一人称)也转向目标: 角色朝向 = Ctl.Yaw + π(NetBridge 同一约定)
            bool ok = G.Sim.MeleeSlash(P); FreezeU = u; _recT = 0;
            if (!ok) { P.SlashMax = P.SlashT = G.Sim.T.MISC.MELEE_T; P.SlashHit = false; P.SlashTgt = tg; P.SlashDir = (tg.Chest - P.Chest).Normalized(); P.SlashYaw = MathUtil.LookYaw(P.SlashDir.X, P.SlashDir.Z); }      // 目标判定没过(例如木傀儡在雾里): 直接起挥剑动画(截图用)
            return "slashat " + ok + " tgt=" + tg.Name + (ok ? "" : " stag=" + P.Stagger + " broken=" + P.Def.Shield.Broken + " ready=" + G.Sim.Ready + " guard=" + P.Loadout.Guard + " d=" + tg.Pos.DistanceTo(P.Pos) + " cd=" + P.MeleeCd + " ling=" + P.Ling) + " shUp=" + P.ShieldUp + " slashT=" + P.SlashT + " | ";
        }
        static System.Collections.Generic.List<GxSoldier> GxList(GameApp G, string side) { var X = G.Sim.Gx; return X == null ? null : side == "ally" ? X.Allies : X.Soldiers; }
        static GxSoldier GxFind(GameApp G, string side, string who, int nth)
        {
            var l = GxList(G, side); if (l == null) return null; int idx;
            if (int.TryParse(who, out idx)) return idx >= 0 && idx < l.Count ? l[idx] : null;
            foreach (var s in l) if (s.Role.ToString().ToLowerInvariant() == who.ToLowerInvariant() && !s.A.Dead && !s.A.Gone && nth-- <= 0) return s;
            return null;
        }
        static string GxLook(GameApp G, string[] a)
        {
            int nth = a.Length > 6 ? int.Parse(a[6]) : 0; var s = GxFind(G, a[1], a[2], nth); if (s == null) return "gxlook: none | ";
            float d = a.Length > 3 ? float.Parse(a[3]) : 4, h = a.Length > 4 ? float.Parse(a[4]) : 1.2f, yaw = a.Length > 5 ? float.Parse(a[5]) : 30;
            var t = U.V(s.A.Pos) + Vector3.up * 1.15f; var dir = U.YawRot(s.A.Yaw) * Quaternion.Euler(0, yaw, 0) * Vector3.forward;
            CamAt = true; CamAtP = t + dir * d + Vector3.up * h; CamAtT = t; CamAtFov = 0;
            return "gxlook " + s.Role + " ally=" + s.Ally + " pos=" + s.A.Pos + " | ";
        }
        static string GxPose(GameApp G, string[] a)
        {
            var s = GxFind(G, a[1], a[2], int.Parse(a[3])); if (s == null) return "gxpose: none | ";
            string m = a[4]; float x = float.Parse(a[5]);
            if (m == "wind") { s.Act = GxAct.Wind; s.ActT = x; }
            else if (m == "aim") { s.Act = GxAct.Aim; s.ActT = x; }
            else { s.Act = GxAct.Idle; s.StrikeT = G.Sim.Time - x; }
            Time.timeScale = 0; return "gxpose " + s.Role + " " + m + " " + x + " | ";
        }

        void Update() { CharLineup.Tick(); }      // 在 VrmPose / SleeveDrape 的 LateUpdate 之前驱动 chars 那一排人

        void LateUpdate()
        {
            var G = GameApp.I; if (G == null || G.Sim == null) return; var cm = Camera.main; if (cm == null) return;
            if (FreezeU >= 0 && G.Local != null)
            {
                var P = G.Local; bool hit;
                if (FreezeU <= 1) hit = P.SlashT <= 0 || 1 - P.SlashT / P.SlashMax >= FreezeU;
                else { if (P.SlashT <= 0) _recT += Time.deltaTime; hit = _recT >= (FreezeU - 1) * SwordSwing.PlayerRecoverT; }
                if (hit) { Time.timeScale = 0; FreezeU = -1; }
            }
            if (CamRel && G.Local != null)
            {
                var p = U.V(G.Local.Pos) + Vector3.up * 1.2f; var dir = U.YawRot(G.Local.Yaw) * Quaternion.Euler(0, CamRelYaw, 0) * Vector3.forward;
                cm.transform.position = p + dir * CamRelD + Vector3.up * CamRelH; cm.transform.LookAt(p); return;
            }
            if (CamAt) { cm.transform.position = CamAtP; cm.transform.LookAt(CamAtT); if (CamAtFov > 0) cm.fieldOfView = CamAtFov; return; }
            if (HandCam && G.Local != null && G.World != null)
            {
                ActorView v; if (G.World.Actors.TryGetValue(G.Local, out v) && v != null)
                {
                    var h = v.CharBone(HandCamR ? "handR" : "handL");
                    if (h != null)
                    {
                        var c = h.position;
                        var md = h.Find("mid"); if (md != null) c = Vector3.Lerp(h.position, md.position, .6f);
                        var dir = Quaternion.Euler(-HandCamPitch, HandCamYaw, 0) * (v.Root.transform.rotation * Vector3.forward);
                        cm.nearClipPlane = .02f; cm.transform.position = c + dir * HandCamD; cm.transform.LookAt(c); return;
                    }
                }
            }
            if (G.HuntCamOn) { cm.transform.position = G.HuntCamPos; cm.transform.LookAt(G.HuntCamAt); return; }
            Actor J = G.Sim.Junior; float camD = CamJr;
            if (!string.IsNullOrEmpty(CamFoe)) { J = null; camD = 7; foreach (var A in G.Sim.Actors) if (A.Name == CamFoe && !A.Dead) { J = A; break; } }
            else if (CamJr <= 0) return;
            if (J == null) return;
            var jp = U.V(J.Pos) + Vector3.up * 1.1f; var fw = new Vector3(Mathf.Sin(J.Yaw), 0, -Mathf.Cos(J.Yaw)); var rt = new Vector3(fw.z, 0, -fw.x);
            cm.transform.position = jp + fw * camD + rt * camD * .5f + Vector3.up * CamJrH; cm.transform.LookAt(jp - fw * 2.5f);
        }
        static void Hud_Spar(GameApp G, string kind) { G.DebugSpar(kind); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (Wanted()) new GameObject("QY_AutoShot").AddComponent<AutoShot>(); }
    }
}
