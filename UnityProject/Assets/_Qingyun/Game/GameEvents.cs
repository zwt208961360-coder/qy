using System;
using System.Collections.Generic;
using UnityEngine;
using Qingyun.Core;
using Qingyun.Net.Wire;

namespace Qingyun.Game
{
    /// <summary>Sim 事件 -> 飘字/粒子/音效/HUD 横幅/喊话/配音; 同时可记录为网络事件(房主)。</summary>
    public partial class GameEvents : SimEvents
    {
        public Fx Fx; public GameAudio Audio; public Hud Hud;
        public float PendingFreeze;
        public List<NetEvent> NetOut;           // 非空时记录(房主联机)
        public Action<Actor> OnKilled; public Action OnPlayerDefeated;
        public Action<Structure> OnStructureChanged;
        public bool Silent;                     // 联机房主: 只记录到 NetOut, 由 Dispatch 统一呈现(避免重复)
        public WorldView World;

        public static readonly string[] SfxNames = { "ting", "shatter", "clash", "parry", "jade", "qi", "hit", "hurt", "swish", "xiu", "pass", "slash", "blink", "wave", "cue", "stun" };
        public static readonly string[] Classes = { "dmg", "crit", "hurt", "qi", "stun", "clash", "parry" };

        public override void FloatText(Vec3 pos, string text, string cls)
        {
            if (!Silent && Fx != null) Fx.Text(pos, text, cls);
            if (NetOut != null) NetOut.Add(new NetEvent { Kind = (byte)NetEventKind.FloatText, Actor = ActorState.NoTarget, Pos = new NetVec3(pos.X, pos.Y, pos.Z), Arg = (short)Math.Max(0, Array.IndexOf(Classes, cls)), Text = text });
        }
        public override void Sfx(string name)
        {
            if (!Silent && Audio != null) Audio.Play(name);
            if (NetOut != null) { int i = Array.IndexOf(SfxNames, name); if (i >= 0) NetOut.Add(new NetEvent { Kind = (byte)NetEventKind.Sfx, Actor = ActorState.NoTarget, Arg = (short)i, Text = "" }); }
        }
        public override void Burst(Vec3 pos, int color, int n, float speed, float life, float size)
        {
            if (!Silent && Fx != null) Fx.Burst(pos, color, n, speed, life, size);
            if (NetOut != null) NetOut.Add(new NetEvent { Kind = (byte)NetEventKind.Burst, Actor = ActorState.NoTarget, Pos = new NetVec3(pos.X, pos.Y, pos.Z), Arg = (short)Math.Min(n, 32000), Text = color.ToString("x6") + "," + speed.ToString("0.#", System.Globalization.CultureInfo.InvariantCulture) + "," + life.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) + "," + size.ToString("0.##", System.Globalization.CultureInfo.InvariantCulture) });
        }
        public override void Hitstop(float t) { }
        public override void Shake(float v) { }
        public override void Bark(string who, string text)
        {
            if (!Silent) { if (Hud != null) Hud.ShowBark(who, text); if (Audio != null) Audio.PlayVoice(who, text); }
            if (NetOut != null) NetOut.Add(new NetEvent { Kind = (byte)NetEventKind.Bark, Actor = ActorState.NoTarget, Text = Trunc(who + "|" + text) });
        }
        public override void Banner(string name, int glow)
        {
            if (!Silent && Hud != null) Hud.ShowBanner(name, glow);
            if (NetOut != null) NetOut.Add(new NetEvent { Kind = (byte)NetEventKind.Banner, Actor = ActorState.NoTarget, Arg = (short)glow, Text = name });
        }
        public override void Hint(string text, float t) { if (Hud != null) Hud.ShowHint(text, t); }
        public override void QiShell(Actor a, float t) { if (World != null) World.Flash(a, t); }
        public override void ActorKilled(Actor a) { if (OnKilled != null) OnKilled(a); }
        public override void StructureChanged(Structure s) { if(OnStructureChanged!=null)OnStructureChanged(s); if (!Silent && Hud != null) Hud.OnStructureChanged(s); }
        public override void StructureHit(Structure s, Vec3 at) { if(!Silent&&Fx!=null) Fx.Burst(at,0xaaa49a,6,2,.35f,.18f); if (!Silent && Hud != null) Hud.OnStructureHit(s); if (!Silent) TownKit.Hit(s, at); }
        public override void PlayerDefeated() { if (OnPlayerDefeated != null) OnPlayerDefeated(); }

        static string Trunc(string s) { while (System.Text.Encoding.UTF8.GetByteCount(s) > NetEvent.MaxTextBytes - 4) s = s.Substring(0, s.Length - 1); return s; }

        /// <summary>客人侧: 播放网络事件</summary>
        public void Dispatch(NetEvent e)
        {
            switch ((NetEventKind)e.Kind)
            {
                case NetEventKind.FloatText: if (Fx != null) Fx.Text(new Vec3(e.Pos.X, e.Pos.Y, e.Pos.Z), e.Text ?? "", e.Arg >= 0 && e.Arg < Classes.Length ? Classes[e.Arg] : "dmg"); break;
                case NetEventKind.Sfx: if (Audio != null && e.Arg >= 0 && e.Arg < SfxNames.Length) Audio.Play(SfxNames[e.Arg]); break;
                case NetEventKind.Burst:
                    if (Fx != null && !string.IsNullOrEmpty(e.Text))
                    {
                        var p = e.Text.Split(','); if (p.Length >= 4)
                        {
                            var ci = System.Globalization.CultureInfo.InvariantCulture; int col; float sp, lf, sz;
                            if (int.TryParse(p[0], System.Globalization.NumberStyles.HexNumber, ci, out col) && float.TryParse(p[1], System.Globalization.NumberStyles.Float, ci, out sp) && float.TryParse(p[2], System.Globalization.NumberStyles.Float, ci, out lf) && float.TryParse(p[3], System.Globalization.NumberStyles.Float, ci, out sz))
                                Fx.Burst(new Vec3(e.Pos.X, e.Pos.Y, e.Pos.Z), col, e.Arg, sp, lf, sz);
                        }
                    }
                    break;
                case NetEventKind.Bark:
                    if (!string.IsNullOrEmpty(e.Text)) { int i = e.Text.IndexOf('|'); if (i >= 0) { if (Hud != null) Hud.ShowBark(e.Text.Substring(0, i), e.Text.Substring(i + 1)); if (Audio != null) Audio.PlayVoice(e.Text.Substring(0, i), e.Text.Substring(i + 1)); } }
                    break;
                case NetEventKind.Banner: if (Hud != null) Hud.ShowBanner(e.Text ?? "", e.Arg); break;
            }
        }
    }
}
