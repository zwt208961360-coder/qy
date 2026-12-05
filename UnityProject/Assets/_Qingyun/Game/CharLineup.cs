using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>开发用(AutoShot "chars [距离] [转角] [old]"): 在镜头前摆一排全部人物, 看精致人物模型的整体效果; old = 关掉 CharModels 看旧画法。</summary>
    public static class CharLineup
    {
        static readonly List<ActorView> _views = new List<ActorView>();
        public static void Show(string[] a)
        {
            foreach (var v in _views) v.Destroy(); _views.Clear();
            var cm = Camera.main; if (cm == null) return;
            float dist = a.Length > 1 ? float.Parse(a[1]) : 7f, turn = a.Length > 2 ? float.Parse(a[2]) : 25f;
            bool old = a.Length > 3 && a[3] == "old"; bool keep = CharModels.Enabled; CharModels.Enabled = !old;
            var specs = new[] {
                new Actor { Kind = "player", Name = "陆沉", Team = Team.Player },
                new Actor { Kind = "lin", Name = "林霜", Team = Team.Player, Tag = "lin" },
                new Actor { Kind = "junior", Name = "沈砚", Team = Team.Player, Tag = "junior" },
                new Actor { Kind = "fighter", Name = "素芷", Team = Team.Player, Tag = "suzhi" },
                new Actor { Kind = "mingdeng", Name = "明灯", Team = Team.Enemy, Tag = "mingdeng" },
                new Actor { Kind = "player", Name = "墨寒", Team = Team.Enemy, Tag = "mohan", Evil = true },
                new Actor { Kind = "fighter", Name = "风雨楼", Team = Team.Enemy, Sect = "fengyu", Evil = true },
                new Actor { Kind = "xueying", Name = "血影", Team = Team.Enemy, Tag = "xueying", Evil = true },
                new Actor { Kind = "yanwu", Name = "魇雾真人", Team = Team.Enemy, Tag = "yanwu", Evil = true },
                new Actor { Kind = "zhaoling", Name = "赵凌", Team = Team.Enemy, Tag = "zhaoling" },
                new Actor { Kind = "puppet", Name = "木傀儡", Team = Team.Enemy, Tag = "puppet" },
            };
            var fw = cm.transform.forward; fw.y = 0; fw.Normalize(); var rt = Vector3.Cross(Vector3.up, fw);
            float gap = .95f; int n = specs.Length;
            float center = a.Length > 4 ? float.Parse(a[4]) : (n - 1) * .5f;      // chars d turn new|old 中心序号
            var ground = cm.transform.position + fw * dist; ground.y = GameApp.I != null && GameApp.I.Local != null ? U.V(GameApp.I.Local.Pos).y : cm.transform.position.y - 1.55f;
            for (int i = 0; i < n; i++)
            {
                var v = new ActorView(specs[i], null) { ShowHp = false }; _views.Add(v);
                v.Root.transform.position = ground + rt * ((i - center) * gap);
                v.Root.transform.rotation = Quaternion.LookRotation(Quaternion.Euler(0, turn, 0) * -fw, Vector3.up);
                var nm = v.Root.transform.Find("name"); if (nm != null) nm.gameObject.SetActive(false);
                foreach (var nmChild in new[] { "jade", "qiShell", "puff", "bind", "carrySword" }) { var t = v.Root.transform.Find(nmChild); if (t != null) t.gameObject.SetActive(false); }
                var rp = v.Root.transform.position; var rf = v.Root.transform.forward;
                specs[i].Pos = new Vec3(rp.x, rp.y, -rp.z); specs[i].Yaw = Mathf.Atan2(rf.x, -rf.z); specs[i].OnGround = true;
            }
            CharModels.Enabled = keep;
        }

        /// <summary>charrun 速度 相位(弧度) [纵深]: 让这一排人物原地「跑」并定格在步态某一相位(-1 = 自然循环); charrun off 停。</summary>
        public static float RunSpd = -1f, RunPh = -1f;
        public static void Run(string[] a)
        {
            if (a.Length < 2 || a[1] == "off") { RunSpd = -1f; foreach (var v in _views) v.DebugPhase = -1f; return; }
            RunSpd = float.Parse(a[1]); RunPh = a.Length > 2 ? float.Parse(a[2]) : -1f;
        }
        public static void Tick()
        {
            if (RunSpd < 0 || _views.Count == 0 || GameApp.I == null || GameApp.I.Sim == null) return;
            var cam = Camera.main;
            foreach (var v in _views)
            {
                var A = v.A; if (A.Def == null) A.Def = new DefSet { Shield = new DefObj(), Jade = new DefObj(), Qi = new DefObj() };
                A.Hspeed = RunSpd; A.OnGround = true; A.Fly = false;
                A.Vel = new Vec3(Mathf.Sin(A.Yaw) * RunSpd, 0, Mathf.Cos(A.Yaw) * RunSpd);
                v.DebugPhase = RunPh;
                try { v.Update(GameApp.I.Sim, Time.deltaTime, cam, null, false); } catch (System.Exception e) { Debug.LogWarning("[charrun] " + A.Name + ": " + e.Message); }
            }
        }
    }
}
