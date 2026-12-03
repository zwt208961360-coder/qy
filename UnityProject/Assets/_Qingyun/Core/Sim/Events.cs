using System.Collections.Generic;

namespace Qingyun.Core
{
    /// <summary>
    /// 模拟向表现层(Unity 特效/音效/UI)发出的事件。所有方法默认空实现, 按需覆写。
    /// 对应网页的 floatText / sfx.* / burst / hitstop / shake / bark / castBanner。
    /// </summary>
    public partial class SimEvents
    {
        /// <summary>飘字。cls: dmg/crit/hurt/qi/stun/clash/parry</summary>
        public virtual void FloatText(Vec3 pos, string text, string cls) { }
        /// <summary>音效名: ting shatter clash parry jade qi hit hurt swish xiu pass slash blink wave cue stun</summary>
        public virtual void Sfx(string name) { }
        /// <summary>粒子迸发(color 为 0xRRGGBB)</summary>
        public virtual void Burst(Vec3 pos, int color, int n, float speed, float life, float size) { }
        public virtual void Hitstop(float t) { }
        public virtual void Shake(float v) { }
        /// <summary>角色喊话(台词已选定; 配音按 VoiceHash(who,text) 取文件)</summary>
        public virtual void Bark(string who, string text) { }
        /// <summary>神通书法字(聚云/剑气/破雾/精准防御)</summary>
        public virtual void Banner(string name, int glow) { }
        public virtual void ActorKilled(Actor a) { }
        public virtual void StructureChanged(Structure s) { }
        public virtual void StructureHit(Structure s, Vec3 at) { }
        public virtual void PlayerDefeated() { }
        /// <summary>真气罩闪烁(受击/转化)</summary>
        public virtual void QiShell(Actor a, float t) { }
        /// <summary>提示条(神识/锁定等)</summary>
        public virtual void Hint(string text, float t) { }
    }

    /// <summary>记录所有事件, 供测试断言/调试面板。</summary>
    public sealed class RecordingEvents : SimEvents
    {
        public readonly List<string> Texts = new List<string>();
        public readonly List<string> Sfxs = new List<string>();
        public readonly List<string> Barks = new List<string>();
        public readonly List<string> Banners = new List<string>();
        public readonly List<string> Hints = new List<string>();
        public float HitstopTotal, ShakeMax;
        public int Kills; public bool Defeated;
        public override void FloatText(Vec3 pos, string text, string cls) => Texts.Add(text);
        public override void Sfx(string name) => Sfxs.Add(name);
        public override void Bark(string who, string text) => Barks.Add(who + "|" + text);
        public override void Banner(string name, int glow) => Banners.Add(name);
        public override void Hitstop(float t) => HitstopTotal += t;
        public override void Shake(float v) { if (v > ShakeMax) ShakeMax = v; }
        public override void ActorKilled(Actor a) => Kills++;
        public override void PlayerDefeated() => Defeated = true;
        public override void Hint(string text, float t) => Hints.Add(text);
        public bool HasText(string s) => Texts.Contains(s);
        public bool HasSfx(string s) => Sfxs.Contains(s);
        public void Clear() { Texts.Clear(); Sfxs.Clear(); Barks.Clear(); Banners.Clear(); Hints.Clear(); HitstopTotal = 0; ShakeMax = 0; Kills = 0; Defeated = false; }
    }
}
