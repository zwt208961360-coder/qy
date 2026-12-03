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
        public virtual void StructureHit(Structure s, Vec3 at, Actor by = null) { }
        public virtual void PlayerDefeated() { }
        /// <summary>真气罩闪烁(受击/转化)</summary>
        public virtual void QiShell(Actor a, float t) { }
        /// <summary>提示条(神识/锁定等)</summary>
        public virtual void Hint(string text, float t) { }
        /// <summary>血池大阵(第三章废城, Sim.Formation.cs): 阵罩受击 / 阵破 / 邪道元婴驾临 / 元婴将至预警(剩 120、30 秒)</summary>
        public virtual void FormationHit(Vec3 at, float dmg) { }
        public virtual void FormationBroken(Vec3 c) { }
        public virtual void YuanyingArrive(Actor a) { }
        public virtual void FormationWarn(int secondsLeft) { }
        /// <summary>血阵三分钟未破: 阵中筑基邪修齐齐突破结丹初期(Sim.EvilBreakthrough)。</summary>
        public virtual void EvilBreakthrough() { }
        /// <summary>古修洞府正殿禁制(邪道第三章, Sim.PalaceSeal.cs): 受击 / 破禁</summary>
        public virtual void SealHit(Vec3 at, float dmg) { }
        public virtual void SealBroken(Vec3 c) { }
        /// <summary>传讯烟花(第三章废城: 沈砚出城护送前放出): 从 at 升空约 40 米后炸开, color 为 0xRRGGBB。表现层负责光弹、炸开火花与音效。</summary>
        public virtual void Flare(Vec3 at, int color) { }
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
        public int Kills, Flares; public bool Defeated;
        public override void FloatText(Vec3 pos, string text, string cls) => Texts.Add(text);
        public override void Sfx(string name) => Sfxs.Add(name);
        public override void Bark(string who, string text) => Barks.Add(who + "|" + text);
        public override void Banner(string name, int glow) => Banners.Add(name);
        public override void Hitstop(float t) => HitstopTotal += t;
        public override void Shake(float v) { if (v > ShakeMax) ShakeMax = v; }
        public override void ActorKilled(Actor a) => Kills++;
        public override void PlayerDefeated() => Defeated = true;
        public override void Hint(string text, float t) => Hints.Add(text);
        public override void Flare(Vec3 at, int color) => Flares++;
        public bool HasText(string s) => Texts.Contains(s);
        public bool HasSfx(string s) => Sfxs.Contains(s);
        public void Clear() { Texts.Clear(); Sfxs.Clear(); Barks.Clear(); Banners.Clear(); Hints.Clear(); HitstopTotal = 0; ShakeMax = 0; Kills = 0; Flares = 0; Defeated = false; }
    }
}
