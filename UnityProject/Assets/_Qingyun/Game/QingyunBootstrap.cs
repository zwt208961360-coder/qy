using System;
using UnityEngine;

namespace Qingyun.Game
{
    /// <summary>
    /// 入口: 放在场景里(菜单 Qingyun/Create Test Scene 会生成), 或由 RuntimeInitializeOnLoadMethod 在任意场景自动创建。
    /// 启动参数 -qynetdemo(Net 的冒烟测试) 或场景中已有 QY_NoBootstrap 物体时不自动创建。
    /// </summary>
    public class QingyunBootstrap : MonoBehaviour
    {
        void Awake()
        {
            if (GameApp.I == null)
            {
                var go = new GameObject("QingyunGame"); go.AddComponent<GameApp>();
            }
        }

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void AutoStart()
        {
            if (GameApp.I != null) return;
            foreach (var a in Environment.GetCommandLineArgs()) if (a == "-qynetdemo" || a == "-qynogame") return;
            if (GameObject.Find("QY_NoBootstrap") != null) return;
            var go = new GameObject("QingyunGame"); go.AddComponent<GameApp>();
        }
    }
}
