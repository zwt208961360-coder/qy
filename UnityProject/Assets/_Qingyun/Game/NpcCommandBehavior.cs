using System;
using UnityEngine;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
using UnityEngine.Windows.Speech;
#endif
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>Player voice/text orders for the allied combat NPC. Model-like intent parsing stays bounded to explicit movement orders.</summary>
    public partial class GameApp
    {
        string _npcOrderText = "";
        string _npcOrderStatus = "靠近林霜后可输入或语音下令：前进、后退、左移、右移、跟随、原地";
        float _npcOrderStatusUntil;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        DictationRecognizer _npcDictation;
#endif

        void DrawNpcCommandHud()
        {
            if (Sim == null || Sim.Mode != GameMode.Fight || !Sim.Group) return;
            float w = Mathf.Min(600, Screen.width - 32), x = (Screen.width - w) * .5f, y = Screen.height - 112;
            GUI.Box(new Rect(x, y, w, 96), "林霜 · 战斗指令  |  信任 " + GetLinTrust());
            GUI.SetNextControlName("NpcOrderInput");
            _npcOrderText = GUI.TextField(new Rect(x + 10, y + 28, w - 175, 26), _npcOrderText, 100);
            if (GUI.Button(new Rect(x + w - 155, y + 28, 70, 26), "下达")) SubmitNpcOrder(_npcOrderText, 1f);
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            string voiceLabel = _npcDictation == null ? "语音" : "停止听写";
            if (GUI.Button(new Rect(x + w - 78, y + 28, 68, 26), voiceLabel)) ToggleNpcDictation();
#else
            GUI.Label(new Rect(x + w - 160, y + 30, 145, 22), "语音识别仅支持 Windows");
#endif
            GUI.Label(new Rect(x + 10, y + 61, w - 20, 24), _npcOrderStatus);
        }

        int GetLinTrust() => Mathf.Clamp(PlayerPrefs.GetInt("QY_NPC_TRUST_lin", 60), 0, 100);
        void SetLinTrust(int value) { PlayerPrefs.SetInt("QY_NPC_TRUST_lin", Mathf.Clamp(value, 0, 100)); PlayerPrefs.Save(); }

        void SubmitNpcOrder(string text, float confidence)
        {
            if (string.IsNullOrWhiteSpace(text)) { SetNpcOrderStatus("没有听清指令，再说一次。", 3); return; }
            Actor lin = null;
            foreach (var a in Sim.Actors) if (!a.IsPlayer && a.Team == Team.Player && a.Ai != null && a.Kind == "lin") { lin = a; break; }
            if (lin == null) { SetNpcOrderStatus("林霜当前不在战场。", 3); return; }
            if (confidence < .45f) { SetNpcOrderStatus("识别不够确定，请重复指令。", 3); return; }

            string t = text.Trim().ToLowerInvariant(); Vec3 dir; string label;
            float yaw = Sim.Player != null ? Sim.Player.Yaw : 0;
            Vec3 forward = new Vec3(MathF.Sin(yaw), 0, MathF.Cos(yaw));
            int tactic = 0; float tacticSeconds = 0;
            Vec3 right = new Vec3(forward.Z, 0, -forward.X);
            if (t.Contains("缠斗") || t.Contains("近身缠斗") || t.Contains("贴身打")) { tactic = 1; tacticSeconds = 9; dir = Vec3.Zero; label = "贴身缠斗"; }
            else if (t.Contains("离开战场") || t.Contains("脱离战场") || t.Contains("撤出战场") || t.Contains("撤离战场")) { tactic = 2; tacticSeconds = 8; dir = Vec3.Zero; label = "脱离战场"; }
            else if (t.Contains("注意恢复") || t.Contains("优先恢复") || t.Contains("调息") || t.Contains("恢复灵力")) { tactic = 3; tacticSeconds = 8; dir = Vec3.Zero; label = "拉开距离并恢复灵力"; }
            else if (t.Contains("跟随") || t.Contains("跟着") || t.Contains("follow")) { dir = (Sim.Player.Pos - lin.Pos).Normalized(); label = "跟随玩家"; }
            else if (t.Contains("原地") || t.Contains("待命") || t.Contains("停止") || t.Contains("hold")) { dir = Vec3.Zero; label = "原地待命"; }
            else if (t.Contains("后退") || t.Contains("撤退") || t.Contains("退后") || t.Contains("back")) { dir = -forward; label = "向后撤"; }
            else if (t.Contains("左移") || t.Contains("向左") || t.Contains("左边") || t.Contains("left")) { dir = -right; label = "向左移动"; }
            else if (t.Contains("右移") || t.Contains("向右") || t.Contains("右边") || t.Contains("right")) { dir = right; label = "向右移动"; }
            else if (t.Contains("前进") || t.Contains("冲") || t.Contains("向前") || t.Contains("推进") || t.Contains("forward")) { dir = forward; label = "向前推进"; }
            else { SetNpcOrderStatus("可说：前进/后退/左右移/跟随/原地/缠斗/离开战场/注意恢复。", 5); return; }

            int trust = GetLinTrust();
            // Low trust rejects direct orders. Mid trust may comply; high trust is reliable.
            float obedience = Mathf.Clamp01((trust - 20) / 65f) * Mathf.Clamp01(confidence);
            if (UnityEngine.Random.value > obedience)
            {
                SetLinTrust(trust - 1);
                SetNpcOrderStatus(trust < 35 ? "林霜（不信任）：“我有自己的判断，暂不听从。”" : "林霜迟疑了一下，没有照做。信任降低。", 4);
                return;
            }
            if (tactic > 0) { lin.Ai.Tactic = tactic; lin.Ai.TacticT = tacticSeconds; lin.Ai.OrderT = 0; }
            else { lin.Ai.Tactic = 0; lin.Ai.OrderMove = dir; lin.Ai.OrderT = 3.5f; }
            SetLinTrust(trust + 1);
            SetNpcOrderStatus("林霜：“明白，" + label + "。”（信任 +1）", 4);
        }

        void SetNpcOrderStatus(string value, float seconds)
        {
            _npcOrderStatus = value; _npcOrderStatusUntil = Time.unscaledTime + seconds;
        }

#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        void ToggleNpcDictation()
        {
            if (_npcDictation != null) { _npcDictation.Stop(); _npcDictation.Dispose(); _npcDictation = null; SetNpcOrderStatus("语音输入已停止。", 2); return; }
            try
            {
                _npcDictation = new DictationRecognizer(ConfidenceLevel.Medium);
                _npcDictation.DictationResult += (result, confidence) => { _npcOrderText = result; SubmitNpcOrder(result, confidence == ConfidenceLevel.High ? .9f : confidence == ConfidenceLevel.Medium ? .7f : .4f); };
                _npcDictation.DictationError += (error, hresult) => SetNpcOrderStatus("语音识别错误：" + error, 4);
                _npcDictation.Start(); SetNpcOrderStatus("正在听，请说出移动指令。", 3);
            }
            catch (Exception e) { SetNpcOrderStatus("无法启动语音识别：" + e.Message, 5); }
        }
#endif
    }
}

