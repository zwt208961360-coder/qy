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
    public class AutoShot : MonoBehaviour
    {
        // 工程根目录/cmd: 不绑定具体机器盘符, 换机器/换目录也能用。
        public static readonly string Dir = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Application.dataPath)), "cmd").Replace('\\', '/');
        public static bool Wanted() { return Application.isEditor && File.Exists(Dir + "/shot.json"); }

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
                    else if (c == "look") { foreach (var A in G.Sim.Actors) { if (A.IsPlayer || A.Team == G.Local.Team) continue; var d = A.Chest - G.Local.Chest; G.Ctl.Yaw = MathUtil.LookYaw(d.X, d.Z); G.Ctl.Pitch = -.02f; break; } }
                    else if (c == "foes") { foreach (var A in G.Sim.Actors) log += A.Name + " pos=" + A.Pos + " hid=" + A.Hid + " inMist=" + (A.InMist != null) + " sees=" + (A != G.Local && G.Sim.SenseSees(G.Local, A)) + " dist=" + A.Chest.DistanceTo(G.Local.Chest) + " | "; }
                    else if (c == "above") { var pp = U.V(G.Local.Pos); foreach (var rr in UnityEngine.Object.FindObjectsByType<Renderer>(FindObjectsSortMode.None)) { var b = rr.bounds.center; if (rr.enabled && rr.gameObject.activeInHierarchy && Mathf.Abs(b.x - pp.x) < 3 && Mathf.Abs(b.z - pp.z) < 3 && b.y > pp.y + 2.0f && b.y < pp.y + 6f) { string path = rr.name; var tr = rr.transform.parent; int n = 0; while (tr != null && n++ < 5) { path = tr.name + "/" + path; tr = tr.parent; } log += path + " y=" + (b.y - pp.y) + " | "; } } }
                    else if (c == "ch3") G.StartChapter3Entry();
                    else if (c == "pinfo") log += "pos=" + G.Local.Pos + " assist=" + G.Sim.Assist + " gf=" + G.Sim.GongfaLv(G.Local, "guanwei") + " env=" + G.Sim.Env.Kind + " cols=" + G.Sim.Env.Colliders.Count + " | ";
                    else if (c == "birdfight") { G.Sim.StartFight("town_blood_pit", true); G.Sim.Ready = 0; }
                    else if (c == "tobird") { foreach (var A in G.Sim.Actors) if (A.Kind == "blood_bird") { var P = G.Local; var d = A.Pos - P.Pos; P.Pos = A.Pos + new Vec3(0, 0, -9) + new Vec3(0, 0, 0); P.Pos.Y = A.Pos.Y; P.Fly = true; P.OnGround = false; G.Ctl.Yaw = MathUtil.LookYaw(0, 1); G.Ctl.Pitch = 0; log += "bird=" + A.Pos + " | "; break; } }
                    else if (c == "showbird") { var cm = Camera.main; var fa = new Actor { Kind = "blood_bird", Name = "血羽妖禽", Team = Team.Enemy }; var vv = new ActorView(fa, null); var fw = cm.transform.forward; fw.y = 0; fw.Normalize(); vv.Root.transform.position = cm.transform.position + fw * float.Parse(a.Length > 1 ? a[1] : "9") - Vector3.up * 2.2f; vv.Root.transform.rotation = Quaternion.LookRotation(-fw + cm.transform.right * .45f, Vector3.up); }
                    else if (c == "audioinfo") { var src = GameAudio.Instance != null ? GameAudio.Instance.GetComponentInChildren<AudioSource>(true) : null; foreach (var asr in GameAudio.Instance.GetComponentsInChildren<AudioSource>(true)) if (asr.clip != null && asr.clip.name == "battle_bgm") log += "bgm clip len=" + asr.clip.length + " playing=" + asr.isPlaying + " vol=" + asr.volume + " | "; }
                    else if (c == "nethost") { G.OpenNet(); var rt0 = Qingyun.Net.NetBootstrap.Runtime; rt0.Session.StartHost(7777, "测试", Qingyun.Net.Wire.NetGameMode.Arena3v3); log += "nethost " + (rt0.Session.Room != null) + " | "; }
                    else if (c == "netai") { var rt1 = Qingyun.Net.NetBootstrap.Runtime; int tm = int.Parse(a[1]), nn = int.Parse(a[2]); for (int i = 0; i < nn; i++) { var cmd = new Qingyun.Net.Wire.RoomCmd(); cmd.Kind = Qingyun.Net.Wire.RoomCmdKind.AddAi; cmd.Seat = (byte)Qingyun.Net.Wire.RoomState.SeatId(tm, i + (tm == 0 ? 1 : 0)); string er; rt1.Session.Room.Apply(rt1.Session.LocalClientId, cmd, out er); if (er != null) log += "ai err " + er + " | "; } }
                    else if (c == "netstart") { var rt2 = Qingyun.Net.NetBootstrap.Runtime; string er2; var ok = rt2.Session.Room.StartCountdown(out er2); log += "countdown " + ok + " " + er2 + " | "; if (ok) { while (rt2.Session.Room.State.Countdown > 0) rt2.Session.Room.TickCountdown(); rt2.Director.HostStartTeamMatch(); } }
                    else if (c == "netcount") { int z = 0, x = 0; foreach (var A in G.Sim.Actors) { if (A.Team == Team.Player) z++; else x++; } log += "actors zheng=" + z + " xie=" + x + " | "; }
                    else if (c == "fp") G.Ctl.FirstPerson = a[1] == "1";
                    else if (c == "sense") { G.Sim.Assist = true; }
                    else if (c == "post") Art.PostWeight(float.Parse(a[1]));
                    else if (c == "log") log += "fog " + RenderSettings.fogColor + " d=" + RenderSettings.fogDensity + " amb " + RenderSettings.ambientLight + " sun " + (Scenery.Sun != null ? Scenery.Sun.color + " i=" + Scenery.Sun.intensity : "null") + " rp=" + UnityEngine.Rendering.GraphicsSettings.currentRenderPipeline + "|";
                }
                catch (Exception e) { log += c + ": " + e.Message + "\n"; }
                if (c == "wait") yield return new WaitForSeconds(float.Parse(a[1]));
                else if (c == "vrm")
                {
                    GameObject vrmGo = null; yield return VrmLoader.Load(a.Length > 1 ? a[1] : VrmLoader.DefaultPath, g => vrmGo = g);
                    if (vrmGo != null) { var cm = Camera.main; var fw = cm.transform.forward; fw.y = 0; fw.Normalize(); vrmGo.transform.position = cm.transform.position + fw * 4f - Vector3.up * 1.6f; vrmGo.transform.rotation = Quaternion.LookRotation(-fw, Vector3.up); log += "vrm ok " + vrmGo.name + " | "; var an = vrmGo.GetComponent<Animator>(); if (an != null) { var ul = an.GetBoneTransform(HumanBodyBones.LeftUpperArm); var ur = an.GetBoneTransform(HumanBodyBones.RightUpperArm); if (ul != null) ul.localRotation *= Quaternion.Euler(0, 0, 65); if (ur != null) ur.localRotation *= Quaternion.Euler(0, 0, -65); }
                        if (a.Length > 2 && a[2] == "style") VrmStyle.Apply(vrmGo, VrmStyle.Daoist);
                        if (a.Length > 2 && a[2] == "probe") foreach (var rr in vrmGo.GetComponentsInChildren<Renderer>()) foreach (var mm in rr.sharedMaterials) { string n = mm.name; Color pc = Color.white; if (n.Contains("CLOTH_01")) pc = Color.red; else if (n.Contains("CLOTH_02")) pc = Color.green; else if (n.Contains("CLOTH_03")) pc = Color.blue; else if (n.Contains("Shoes")) pc = Color.yellow; else continue; mm.SetTexture("_MainTex", Texture2D.whiteTexture); mm.SetColor("_Color", pc); mm.SetColor("_ShadeColor", pc * .6f); mm.SetTexture("_ShadeTex", Texture2D.whiteTexture); } foreach (var rr in vrmGo.GetComponentsInChildren<Renderer>()) { log += rr.name + "{"; foreach (var mm in rr.sharedMaterials) log += mm.name + ":" + mm.shader.name + ":" + (mm.HasProperty("_Color") ? mm.GetColor("_Color").ToString() : "-") + ";"; log += "} "; } }
                    else log += "vrm FAILED | ";
                }
                else if (c == "shot")
                {
                    yield return new WaitForEndOfFrame();
                    var tex = ScreenCapture.CaptureScreenshotAsTexture();
                    try { File.WriteAllBytes(Dir + "/out/" + a[1] + ".png", tex.EncodeToPNG()); } catch (Exception e) { log += "shot: " + e.Message + "\n"; }
                    Destroy(tex);
                }
                else yield return new WaitForSeconds(.3f);
            }
            File.WriteAllText(Dir + "/done.flag", "ok\n" + log);
        }
        static void Hud_Spar(GameApp G, string kind) { G.DebugSpar(kind); }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { if (Wanted()) new GameObject("QY_AutoShot").AddComponent<AutoShot>(); }
    }
}
