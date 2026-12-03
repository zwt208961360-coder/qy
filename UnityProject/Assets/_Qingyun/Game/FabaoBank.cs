using System;
using UnityEngine;

namespace Qingyun.Game
{
    /// <summary>
    /// 法宝模型库(Resources/FabaoBank.asset): 由编辑器脚本 FabaoBankBuilder 从 Models/Fabao/*.fbx 自动生成,
    /// 运行时 FabaoModels 按 id 取网格。每个 id 一张网格, Slots[i] 为第 i 个子网格的材质槽名(solid / jade / glow / shell_*)。
    /// </summary>
    public class FabaoBank : ScriptableObject
    {
        [Serializable] public class Entry { public string Id; public Mesh Mesh; public string[] Slots; }
        public Entry[] Entries = new Entry[0];
    }
}
