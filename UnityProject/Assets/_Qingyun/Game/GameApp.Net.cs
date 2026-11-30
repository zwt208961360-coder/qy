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

        void NetUpdate(float dt)
        {
            if (Sim.Mode != GameMode.Fight) Sim.Mode = GameMode.Fight;
            if (_bridge != null && _bridge.IsTeam) Hud.TopText = "剩余 " + Mathf.CeilToInt(_bridge.TimeLeft) + " 秒";
            else Hud.TopText = "";
        }

        void DrawNetHud()
        {
            var P = Local; if (P == null) return;
            if (P.Dead) Hud.Text(new Rect(0, Screen.height * .12f, Screen.width, 40), SpectateActor != null ? "已阵亡 · 观战 " + SpectateActor.Name : "已阵亡", Hud.Title, new Color(1f, .5f, .4f), TextAnchor.MiddleCenter);
        }
    }
}
