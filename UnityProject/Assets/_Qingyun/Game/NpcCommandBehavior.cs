using System;
using UnityEngine;
using UnityEngine.InputSystem;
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
        string _npcOrderStatus = "按 Enter 下令：前进、后退、左移、右移、跟随、原地";
        float _npcOrderStatusUntil;

        // ---- 快捷键 Enter: 战斗中没有鼠标, 按 Enter 解锁鼠标并聚焦输入框; Enter 发送并关闭, Esc 取消 ----
        bool _npcTyping, _npcTypeCloseReq, _npcFocusPending, _npcTypePrevLocked; float _npcTypeOpenT = -9; int _npcTypeCloseFrame = -9;

        /// <summary>Update 里在 Ctl.Poll 之前调用: 可下令时按 Enter 进入输入状态; 战斗结束等情况强制收起。</summary>
        void NpcCommandKeyUpdate()
        {
            bool avail = Sim.Mode == GameMode.Fight && Sim.Group && Phase != Phase.Title && Phase != Phase.Map && Local != null && !Local.Dead;
            if (_npcTyping) { if (!avail) { _npcTyping = false; _npcTypeCloseReq = false; Ctl.Typing = false; } return; }
            var kb = Keyboard.current;
            if (!avail || kb == null || !Ctl.Enabled || Ctl.InputBlocked || Dev.Open || _npcTypeCloseReq) return;
            if (kb[Key.Enter].wasPressedThisFrame || kb[Key.NumpadEnter].wasPressedThisFrame) OpenNpcTyping(Ctl.CursorLocked);
        }

        /// <summary>Update 里在 Ctl.Poll 之后调用: 关闭请求延后一帧生效, 让同一帧的 Esc/Enter 不会漏给 Poll。</summary>
        void NpcCommandKeyFlush()
        {
            if (_npcTypeCloseReq) { _npcTypeCloseReq = false; _npcTyping = false; Ctl.Typing = false; }
        }

        /// <summary>AutoShot "npccmd open" 打开输入框 / "npccmd say 文字" 填入并走发送路径 / "npccmd esc" 取消 / "npccmd info"。</summary>
        public string NpcCmdShot(string[] a)
        {
            string c = a.Length > 1 ? a[1] : "info";
            if (c == "open") { if (!_npcTyping) OpenNpcTyping(true); }
            else if (c == "say") { _npcTypeOpenT = -9; string t = a.Length > 2 ? string.Join(" ", a, 2, a.Length - 2) : ""; _npcOrderText = t; SubmitNpcOrder(t, 1f); _npcOrderText = ""; if (_npcTyping) CloseNpcTyping(); }
            else if (c == "esc") { if (_npcTyping) CloseNpcTyping(); }
            return "npccmd " + c + ": typing=" + _npcTyping + " ctlTyping=" + Ctl.Typing + " locked=" + Ctl.CursorLocked + " group=" + Sim.Group + " mode=" + Sim.Mode + " status=" + _npcOrderStatus + " | ";
        }

        void OpenNpcTyping(bool wasLocked)
        {
            _npcTyping = true; Ctl.Typing = true; _npcTypePrevLocked = wasLocked; _npcFocusPending = true; _npcTypeOpenT = Time.unscaledTime;
            Ctl.LoseFocus();      // 释放正按着的技能键/蓄力, 避免打字时角色还在动作
            Ctl.SetCursor(false);
            try { Input.imeCompositionMode = IMECompositionMode.On; } catch (Exception) { }
            SetNpcOrderStatus("Enter 发送 · Esc 取消", 60);
        }

        void CloseNpcTyping()
        {
            if (_npcTypeCloseReq) return;
            _npcTypeCloseReq = true; _npcFocusPending = false; _npcTypeCloseFrame = Time.frameCount;
            Ctl.SetCursor(_npcTypePrevLocked);
            GUI.FocusControl("");      // 放掉键盘焦点, 之后 WASD 不会打进输入框
            try { Input.imeCompositionMode = IMECompositionMode.Auto; } catch (Exception) { }
            if (_npcOrderStatus == "Enter 发送 · Esc 取消") SetNpcOrderStatus("按 Enter 下令：前进、后退、左移、右移、跟随、原地", 0);
        }

        /// <summary>输入中的 Enter/Esc。须在 TextField 之前处理并 Use(), 否则被输入框吃掉。输入法组字时 Enter 是上屏, 不发送。</summary>
        void HandleNpcTypingEvent()
        {
            var e = Event.current;
            if (!_npcTyping || _npcTypeCloseReq || e.type != EventType.KeyDown) return;
            if (e.keyCode == KeyCode.Escape) { e.Use(); CloseNpcTyping(); return; }
            if (e.keyCode != KeyCode.Return && e.keyCode != KeyCode.KeypadEnter) return;
            if (Time.unscaledTime - _npcTypeOpenT < .15f) return;      // 打开用的那一下 Enter 不算发送
            if (!string.IsNullOrEmpty(Input.compositionString)) return;      // 组字中: 让输入法自己上屏
            e.Use();
            string t = _npcOrderText;
            if (!string.IsNullOrWhiteSpace(t)) { _npcOrderText = ""; SubmitNpcOrder(t, 1f); }
            CloseNpcTyping();
        }
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
        DictationRecognizer _npcDictation;
#endif

        void DrawNpcCommandHud()
        {
            if (Sim == null || Sim.Mode != GameMode.Fight || !Sim.Group) return;
            float W0 = Screen.width, H0 = Screen.height, s = Mathf.Clamp(H0 / 900f, .7f, 1.6f);   // 与 Hud.cs 同一缩放因子
            EnsureNpcCmdStyles(s);
            int trust = GetLinTrust();
            if (trust != _npcCmdTitleTrust) { _npcCmdTitleTrust = trust; _npcCmdTitle = "林霜 · 战斗指令  |  信任 " + trust; }

            float pad = 10 * s, gap = 6 * s;
            float w = Mathf.Min(Mathf.Max(340f, 430f * s), W0 - 32), x = W0 - w - 16;
            float titleH = Mathf.Ceil(_npcCmdTitleStyle.lineHeight + 6 * s);
            float rowH = Mathf.Ceil(Mathf.Max(_npcCmdFieldStyle.lineHeight, _npcCmdButtonStyle.lineHeight) + 10 * s);
            float innerW = w - 2 * pad;
            _npcCmdTmp.text = _npcOrderStatus;
            float statusH = Mathf.Ceil(_npcCmdLabelStyle.CalcHeight(_npcCmdTmp, innerW));
            float h = pad + titleH + gap + rowH + gap + statusH + pad;

            // 右侧中部; 底边不得低于 H0-180s (底部神通栏 ~140s 与右下风雨楼面板之上), 顶边不高于左上状态区
            float y = H0 * .42f;
            y = Mathf.Min(y, H0 - 180 * s - h);
            y = Mathf.Max(y, 150 * s);

            GUI.Box(new Rect(x, y, w, h), GUIContent.none, _npcCmdBoxStyle);
            GUI.Label(new Rect(x + pad, y + pad, innerW, titleH), _npcCmdTitle, _npcCmdTitleStyle);
            GUI.Label(new Rect(x + pad, y + pad, innerW, titleH), _npcTyping ? "输入中" : "Enter 下令", _npcCmdHintStyle);      // 快捷键提示(右对齐)
            float ry = y + pad + titleH + gap;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            string voiceLabel = _npcDictation == null ? "语音" : "停止听写";
            float b1 = Mathf.Ceil(_npcCmdButtonStyle.CalcSize(_npcCmdBtnSubmit).x + 12 * s);
            _npcCmdTmp.text = voiceLabel;
            float b2 = Mathf.Ceil(_npcCmdButtonStyle.CalcSize(_npcCmdTmp).x + 12 * s);
#else
            float b1 = Mathf.Ceil(_npcCmdButtonStyle.CalcSize(_npcCmdBtnSubmit).x + 12 * s);
            _npcCmdTmp.text = "语音识别仅支持 Windows";
            float b2 = Mathf.Ceil(_npcCmdLabelStyle.CalcSize(_npcCmdTmp).x + 4 * s);
#endif
            float fieldW = Mathf.Max(60, innerW - b1 - b2 - 2 * gap);
            HandleNpcTypingEvent();
            var fieldRect = new Rect(x + pad, ry, fieldW, rowH);
            var ev = Event.current;
            if (!_npcTyping && ev.type == EventType.MouseDown && fieldRect.Contains(ev.mousePosition)) OpenNpcTyping(Ctl.CursorLocked);      // 鼠标点进输入框也算输入中
            GUI.SetNextControlName("NpcOrderInput");
            _npcOrderText = GUI.TextField(fieldRect, _npcOrderText, 100, _npcCmdFieldStyle);
            bool fieldFocused = GUI.GetNameOfFocusedControl() == "NpcOrderInput";
            if (_npcTyping && !_npcTypeCloseReq && _npcFocusPending) { GUI.FocusControl("NpcOrderInput"); if (fieldFocused && ev.type == EventType.Repaint) _npcFocusPending = false; }
            else if ((!_npcTyping || _npcTypeCloseReq) && fieldFocused) GUI.FocusControl("");      // 不在输入中就不留键盘焦点
            float bx = x + pad + fieldW + gap;
            if (GUI.Button(new Rect(bx, ry, b1, rowH), _npcCmdBtnSubmit, _npcCmdButtonStyle)) { SubmitNpcOrder(_npcOrderText, 1f); if (_npcTyping) CloseNpcTyping(); }
            bx += b1 + gap;
#if UNITY_STANDALONE_WIN || UNITY_EDITOR_WIN
            if (GUI.Button(new Rect(bx, ry, b2, rowH), voiceLabel, _npcCmdButtonStyle)) ToggleNpcDictation();
#else
            GUI.Label(new Rect(bx, ry, b2, rowH), "语音识别仅支持 Windows", _npcCmdLabelStyle);
#endif
            GUI.Label(new Rect(x + pad, ry + rowH + gap, innerW, statusH), _npcOrderStatus, _npcCmdLabelStyle);
        }

        GUIStyle _npcCmdBoxStyle, _npcCmdTitleStyle, _npcCmdFieldStyle, _npcCmdButtonStyle, _npcCmdLabelStyle, _npcCmdHintStyle;
        Font _npcCmdFont; int _npcCmdFontSize = -1;
        int _npcCmdTitleTrust = int.MinValue; string _npcCmdTitle = "";
        readonly GUIContent _npcCmdTmp = new GUIContent();
        readonly GUIContent _npcCmdBtnSubmit = new GUIContent("下达");

        /// <summary>战斗指令面板样式: 仅在首次/字体变化时创建, 缩放变化时只改字号 (无逐帧分配)。</summary>
        void EnsureNpcCmdStyles(float s)
        {
            var skin = GUI.skin; var font = skin.font;
            if (_npcCmdBoxStyle == null || _npcCmdFont != font)
            {
                _npcCmdFont = font; _npcCmdFontSize = -1;
                _npcCmdBoxStyle = new GUIStyle(skin.box);
                _npcCmdTitleStyle = new GUIStyle(skin.label) { alignment = TextAnchor.MiddleLeft, fontStyle = FontStyle.Bold, wordWrap = false, clipping = TextClipping.Clip };
                _npcCmdTitleStyle.normal.textColor = new Color(.95f, .88f, .65f);
                _npcCmdFieldStyle = new GUIStyle(skin.textField) { alignment = TextAnchor.MiddleLeft, wordWrap = false, clipping = TextClipping.Clip };
                _npcCmdButtonStyle = new GUIStyle(skin.button) { alignment = TextAnchor.MiddleCenter, wordWrap = false };
                _npcCmdLabelStyle = new GUIStyle(skin.label) { alignment = TextAnchor.UpperLeft, wordWrap = true };
                _npcCmdHintStyle = new GUIStyle(skin.label) { alignment = TextAnchor.MiddleRight, wordWrap = false, clipping = TextClipping.Clip };
                _npcCmdHintStyle.normal.textColor = new Color(.7f, .9f, 1f);
                foreach (var st in new[] { _npcCmdBoxStyle, _npcCmdTitleStyle, _npcCmdFieldStyle, _npcCmdButtonStyle, _npcCmdLabelStyle, _npcCmdHintStyle }) st.font = font;
            }
            int fs = Mathf.Clamp(Mathf.RoundToInt(13f * s), 11, 22);
            if (fs != _npcCmdFontSize)
            {
                _npcCmdFontSize = fs;
                _npcCmdTitleStyle.fontSize = fs + 1; _npcCmdFieldStyle.fontSize = fs; _npcCmdButtonStyle.fontSize = fs; _npcCmdLabelStyle.fontSize = fs; _npcCmdHintStyle.fontSize = fs;
                int p = Mathf.RoundToInt(4 * s);
                _npcCmdFieldStyle.padding = new RectOffset(p + 2, p + 2, p, p);
                _npcCmdButtonStyle.padding = new RectOffset(p + 2, p + 2, p, p);
            }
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

