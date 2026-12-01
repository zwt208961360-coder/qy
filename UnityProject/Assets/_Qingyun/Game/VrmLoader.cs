using System;
using System.Collections;
using System.Threading.Tasks;
using UnityEngine;
using UniVRM10;

namespace Qingyun.Game
{
    /// <summary>运行时加载 VRoid/VRM 模型(支持 VRM 0.x 自动迁移与 VRM 1.0)。</summary>
    public static class VrmLoader
    {
        public static string DefaultPath { get { return System.IO.Path.Combine(Application.dataPath, "_Qingyun/Models/player.vrm"); } }

        /// <summary>协程: 加载 path, 完成时回调(失败回调 null)。</summary>
        public static IEnumerator Load(string path, Action<GameObject> done)
        {
            Task<Vrm10Instance> t = null; string err = null;
            try { t = Vrm10.LoadPathAsync(path, true, ControlRigGenerationOption.None); } catch (Exception e) { err = e.Message; }
            if (t != null) while (!t.IsCompleted) yield return null;
            GameObject go = null;
            if (t != null)
            {
                if (t.IsFaulted) err = t.Exception != null ? t.Exception.GetBaseException().Message : "faulted";
                else if (t.Result != null) go = t.Result.gameObject;
            }
            if (go == null) Debug.LogWarning("[VrmLoader] 加载失败: " + err);
            done?.Invoke(go);
        }
    }
}
