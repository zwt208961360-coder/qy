using System.IO;
using UnityEditor;
using UnityEngine;

namespace Qingyun.EditorTools
{
    /// <summary>开发用: 看到 cmd/shot.json 就进入播放; cmd/done.flag 出现后退出播放。</summary>
    [InitializeOnLoad]
    public static class QingyunDriver
    {
        // 工程根目录/cmd (UnityProject 的上一级), 不绑定 C:/QingyunUnity
        static readonly string Dir = Path.Combine(Path.GetDirectoryName(Path.GetDirectoryName(Application.dataPath)), "cmd").Replace('\\', '/');
        static double _t; static bool _auto { get { return SessionState.GetBool("qy_auto", false); } set { SessionState.SetBool("qy_auto", value); } }
        static QingyunDriver() { EditorApplication.update += Tick; }
        static void Tick()
        {
            if (EditorApplication.timeSinceStartup - _t < .5) return; _t = EditorApplication.timeSinceStartup;
            if (!EditorApplication.isPlaying && !EditorApplication.isCompiling && !EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(Dir + "/shot.json"))
            {
                try { File.Delete(Dir + "/done.flag"); } catch { }
                _auto = true; EditorApplication.isPlaying = true;
            }
            if (_auto && EditorApplication.isPlaying && File.Exists(Dir + "/done.flag")) { _auto = false; EditorApplication.isPlaying = false; }
            if (!EditorApplication.isPlaying && !EditorApplication.isCompiling && !EditorApplication.isPlayingOrWillChangePlaymode && File.Exists(Dir + "/build.flag") && !File.Exists(Dir + "/shot.json"))
            {
                // 打包: cmd/build.flag 出现就打一个 Windows 可执行包到 工程根/Build/Qingyun/Qingyun.exe, 结果写 cmd/build.txt
                try { File.Delete(Dir + "/build.flag"); } catch { }
                string root = Path.GetDirectoryName(Dir).Replace('\\', '/'), res;
                try
                {
                    var rep = BuildPipeline.BuildPlayer(new BuildPlayerOptions { scenes = new[] { "Assets/Scenes/Arena.unity" }, locationPathName = root + "/Build/Qingyun/Qingyun.exe", target = BuildTarget.StandaloneWindows64, options = BuildOptions.None });
                    res = rep.summary.result + " errors=" + rep.summary.totalErrors + " size=" + rep.summary.totalSize + " time=" + rep.summary.totalTime;
                }
                catch (System.Exception e) { res = "EXCEPTION " + e.Message; }
                File.WriteAllText(Dir + "/build.txt", res);
            }
            if (!EditorApplication.isPlaying && File.Exists(Dir + "/refresh.flag")) { try { File.Delete(Dir + "/refresh.flag"); } catch { } AssetDatabase.Refresh(); }
        }
    }
}
