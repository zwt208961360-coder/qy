using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 观星楼楼体部件的外观(挂在场景根上, 只读 Sim, 不改模拟): 院墙每段、楼墙每段(窗间墙墩 / 窗槛横墙 / 门楣)、每扇木窗棂各一个网格,
    /// 与 Core 的部件按 id 一一对应(GuanxingPlan.Build 的 id 固定); 部件 Destroyed → 隐去网格, 换成一堆碎砖断木; 重来时复原。
    /// 大柱、门、拒马、床弩仍由 GuanxingView 画。
    /// </summary>
    public class GuanxingParts : MonoBehaviour
    {
        sealed class Part { public Structure Shape, Live; public GameObject Go, Ruin; public StructState Shown = (StructState)(-1); }
        readonly List<Part> _parts = new List<Part>();
        WorldEnv _bound;

        void Start()
        {
            foreach (var s in GuanxingPlan.Build())
            {
                if (!GuanxingScene.IsPart(s)) continue;
                var k = new KitMesh(); GuanxingScene.DrawPart(k, s);
                _parts.Add(new Part { Shape = s, Go = k.Build(s.Name, transform, TownKit.Body, TownKit.Warm) });
            }
        }

        void LateUpdate()
        {
            var app = GameApp.I; var sim = app != null ? app.Sim : null;
            if (sim == null || !(sim.Env is GuanxingEnv)) return;
            if (sim.Env != _bound)
            {   // 换了场景实例: 按 id 找到 Core 里活的部件
                _bound = sim.Env; var byId = new Dictionary<int, Structure>();
                foreach (var s in sim.Env.Structures) byId[s.Id] = s;
                foreach (var p in _parts) { p.Live = byId.TryGetValue(p.Shape.Id, out var l) ? l : null; p.Shown = (StructState)(-1); }
            }
            foreach (var p in _parts)
            {
                var st = p.Live != null ? p.Live.State : StructState.Intact; if (st == p.Shown) continue;
                p.Shown = st; bool gone = st == StructState.Destroyed;
                if (p.Go != null && p.Go.activeSelf == gone) p.Go.SetActive(!gone);
                if (gone && p.Ruin == null)
                {
                    var k = new KitMesh(); GuanxingScene.DrawRuin(k, p.Shape, new System.Random(p.Shape.Id));
                    p.Ruin = k.Build(p.Shape.Name + "_ruin", transform, TownKit.Body, TownKit.Warm);
                }
                if (p.Ruin != null && p.Ruin.activeSelf != gone) p.Ruin.SetActive(gone);
            }
        }
    }
}
