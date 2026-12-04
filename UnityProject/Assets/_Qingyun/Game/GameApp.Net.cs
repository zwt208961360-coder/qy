using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;
using Qingyun.Net;

namespace Qingyun.Game
{
    public partial class GameApp
    {
        GameNetBridge _bridge; public Actor SpectateActor;

        /// <summary>标题页「联机」: 创建 NGO 运行时并显示大厅; 3v3 房间界面由 RoomView 自动显示。</summary>
        public void OpenNet()
        {
            if (_bridge == null) _bridge = new GameNetBridge(this);
            var rt = NetBootstrap.EnsureRuntime(_bridge, true);
            if (rt == null) { Hud.ShowHint("无法创建联机运行时(场景里已有 NetworkManager?)", 3f); return; }
            if (rt.Lobby != null) rt.Lobby.Visible = true;
        }

        bool _netMenu;
        void ToggleNetMenu()
        {
            _netMenu = !_netMenu; Ctl.InputBlocked = _netMenu; Ctl.SetCursor(!_netMenu);
        }

        void NetUpdate(float dt)
        {
            if (Sim.Mode != GameMode.Fight) Sim.Mode = GameMode.Fight;
            Ctl.EscapeOpensMenu = Phase == Phase.Net;
            if (_bridge != null && _bridge.IsTeam) Hud.TopText = "剩余 " + Mathf.CeilToInt(_bridge.TimeLeft) + " 秒";
            else Hud.TopText = "";
            // 阵亡观战: Tab/→/D 下一个, ←/A 上一个, 左键下一个
            var P = Local; var kb = UnityEngine.InputSystem.Keyboard.current; var ms = UnityEngine.InputSystem.Mouse.current;
            if (P != null && P.Dead && kb != null && !_netMenu && !Ctl.Typing)
            {
                var rt = NetBootstrap.Runtime; var dir = rt != null ? rt.Director : null;
                if (dir != null)
                {
                    if (kb[UnityEngine.InputSystem.Key.Tab].wasPressedThisFrame || kb[UnityEngine.InputSystem.Key.RightArrow].wasPressedThisFrame || kb[UnityEngine.InputSystem.Key.D].wasPressedThisFrame || (ms != null && ms.leftButton.wasPressedThisFrame)) dir.SpectateNext(1);
                    else if (kb[UnityEngine.InputSystem.Key.LeftArrow].wasPressedThisFrame || kb[UnityEngine.InputSystem.Key.A].wasPressedThisFrame) dir.SpectateNext(-1);
                }
            }
        }

        void DrawNetHud()
        {
            var P = Local; if (P == null) return;
            if (P.Dead)
            {
                Hud.Text(new Rect(0, Screen.height * .12f, Screen.width, 40), SpectateActor != null ? "已阵亡 · 观战 " + SpectateActor.Name : "已阵亡 · 无可观战对象", Hud.Title, new Color(1f, .5f, .4f), TextAnchor.MiddleCenter);
                Hud.Text(new Rect(0, Screen.height * .12f + 38, Screen.width, 26), "Tab / 左键 / → 下一个   ← 上一个   Esc 菜单", Hud.Small, new Color(.85f, .9f, .95f), TextAnchor.MiddleCenter);
            }
            if (_netMenu)
            {
                float w = 320, h = 190, x = (Screen.width - w) * .5f, y = (Screen.height - h) * .5f;
                GUI.Box(new Rect(x, y, w, h), "");
                Hud.Text(new Rect(x, y + 12, w, 30), "对局菜单", Hud.Title, new Color(1f, .93f, .75f), TextAnchor.MiddleCenter);
                if (Button(new Rect(x + 40, y + 60, w - 80, 40), "继续")) ToggleNetMenu();
                if (Button(new Rect(x + 40, y + 112, w - 80, 40), "离开对局"))
                {
                    _netMenu = false; Ctl.InputBlocked = false;
                    var rt = NetBootstrap.Runtime; if (rt != null && rt.Director != null) rt.Director.LeaveSession(); else ToTitle();
                }
            }
        }
    }
}
