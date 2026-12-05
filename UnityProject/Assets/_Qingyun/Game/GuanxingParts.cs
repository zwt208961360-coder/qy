using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 观星楼部件的显隐(挂在场景根上, 只读 Sim, 不改模拟): 院墙段、楼墙段、窗、大柱、木梯、门、拒马、床弩 —— Core 里每个可破坏部件一条。
    /// 楼体画面是 GuanxingModel 合并好的少数几个网格, 每个顶点带着所属部件的序号; 这里每帧把 Core 里各部件的状态(Destroyed 与否)写进「已毁部件表」(BuildKit.PartTable),
    /// 着色器据此隐去已毁部件、露出它的残骸。重来时 Core 把部件复原(GxResetStructures), 这里跟着复原。不建、不销毁任何 GameObject。
    /// </summary>
    public class GuanxingParts : MonoBehaviour
    {
        BuildKit.PartTable _table; WorldEnv _bound;
        readonly List<(Structure S, int Ix)> _live = new List<(Structure, int)>();
        /// <summary>当前已毁的部件数(AutoShot gxinfo / 调试用)。</summary>
        public int DeadCount { get; private set; }

        void Awake() { _table = new BuildKit.PartTable(); _table.Apply(); }
        void OnDestroy() { if (_table != null) _table.Dispose(); }

        void LateUpdate()
        {
            var app = GameApp.I; var sim = app != null ? app.Sim : null;
            if (sim != null && sim.Env is GuanxingEnv && sim.Env != _bound)
            {   // 换了场景实例: 按 id 找到 Core 里活的部件
                _bound = sim.Env; _live.Clear();
                foreach (var s in sim.Env.Structures) if (GuanxingModel.PartIx.TryGetValue(s.Id, out int ix)) _live.Add((s, ix));
            }
            int dead = 0;
            foreach (var (s, ix) in _live) { bool gone = s.State == StructState.Destroyed; if (gone) dead++; _table.Set(ix, gone); }
            DeadCount = dead; _table.Apply();
        }
    }
}
