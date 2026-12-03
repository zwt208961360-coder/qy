using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>
    /// 羽灯(风雨楼): 开灯期间(Actor.YudengOn)在施术者左后上方悬一盏羽灯, 缓慢自转、上下浮动; 关灯/身死/隐身即收起。
    /// 纯表现, 每帧读 GameApp.I.Sim; 没有精模时什么也不画(原本就没有灯的造型)。自启动, 无需在别处挂载。
    /// </summary>
    public class FabaoLampFx : MonoBehaviour
    {
        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.AfterSceneLoad)]
        static void Boot() { var g = new GameObject("QY_FabaoLampFx"); DontDestroyOnLoad(g); g.AddComponent<FabaoLampFx>(); }

        readonly Dictionary<Actor, Transform> _lamps = new Dictionary<Actor, Transform>();
        readonly HashSet<Actor> _seen = new HashSet<Actor>(); readonly List<Actor> _rm = new List<Actor>();
        bool _checked, _has;

        void LateUpdate()
        {
            var app = GameApp.I; var sim = app != null ? app.Sim : null;
            _seen.Clear();
            if (sim != null)
            {
                for (int i = 0; i < sim.Actors.Count; i++)
                {
                    var a = sim.Actors[i];
                    if (!a.YudengOn || a.Dead || a.Gone || (a.Hid && a != app.Local)) continue;
                    if (!_checked) { _checked = true; _has = FabaoModels.Has("yudeng_lamp"); }
                    if (!_has) break;
                    Transform t; if (!_lamps.TryGetValue(a, out t) || t == null)
                    {
                        var g = new GameObject("yudeng_" + a.Name); g.transform.SetParent(transform, false);
                        if (FabaoModels.Attach("yudeng_lamp", g.transform, null, 1.25f) == null) { Destroy(g); continue; }
                        t = g.transform; _lamps[a] = t;
                    }
                    _seen.Add(a);
                    float tm = Time.time + a.Id * 1.7f;
                    var rot = U.YawRot(a.Yaw);
                    t.position = U.V(a.Pos) + rot * new Vector3(-.5f, 2.05f + Mathf.Sin(tm * 1.6f) * .07f, -.3f);
                    t.rotation = rot * Quaternion.Euler(Mathf.Sin(tm * 1.1f) * 6f, tm * 25f, Mathf.Cos(tm * .9f) * 5f);
                }
            }
            if (_lamps.Count == _seen.Count) return;
            _rm.Clear(); foreach (var kv in _lamps) if (!_seen.Contains(kv.Key)) _rm.Add(kv.Key);
            foreach (var a in _rm) { if (_lamps[a] != null) Destroy(_lamps[a].gameObject); _lamps.Remove(a); }
        }
    }
}
