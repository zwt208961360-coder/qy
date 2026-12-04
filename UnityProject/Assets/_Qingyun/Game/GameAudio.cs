using System;
using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using UnityEngine.Networking;
using Qingyun.Core;

namespace Qingyun.Game
{
    /// <summary>程序化音效(参数镜像网页 sfx)、五声音阶 BGM(OnAudioFilterRead)、配音播放。</summary>
    public class GameAudio : MonoBehaviour
    {
        const int SR = 44100;
        readonly Dictionary<string, AudioClip> _clips = new Dictionary<string, AudioClip>();
        readonly Dictionary<string, float> _last = new Dictionary<string, float>();
        AudioSource[] _pool; int _pi;
        AudioSource _voice, _bgmSrc;
        public float SfxVol = 1f, VoiceVol = 1f;
        public bool BgmOn = true;
        bool _battle; public float BgmVol = .55f;
        // 战斗 BGM 曲库: Resources/Audio/Bgm/ 下全部音频。每场战斗(按 Sim.FightKind)第一首按 FightFirst 指定, 之后随机(不连放同一首)。
        AudioClip[] _bgm = new AudioClip[0];
        public static readonly Dictionary<string, string> FightFirst = new Dictionary<string, string>
        {
            { "cloudgroup", "chihei_juebie" },      // 正道第二章 · 云海群战: 赤黑诀别(影之刃零)
            { "evil_temple", "tianfoku_jiamo" },    // 邪道第二章 · 灵光寺(佛寺): 天佛窟·迦摩战(逸剑风云决)
            { "evil_palace", "saiwai_zhanchang" },  // 邪道第三章 · 古修洞府: 塞外战场(逸剑风云决)
            { "hunt_beast", "saiwai_zhanchang" },   // 正道第四章 · 断云谷围猎撼山兕: 塞外战场(逸剑风云决)
            { "evil_hunt", "chihei_juebie" },       // 邪道第四章 · 断云谷夺丹: 赤黑诀别(影之刃零)
            { "evil_siege", "saiwai_zhanchang" },   // 邪道第五章 · 皇城: 塞外战场(逸剑风云决)
            { "puppet", "xiangyang_ersheng" },      // 演武 · 木傀儡: 向阳而生(影之刃零)
            { "zhaoling", "xiangyang_ersheng" },    // 演武 · 赵凌: 向阳而生(影之刃零)
        };
        string _scene = "", _fight; bool _firstDone; AudioClip _lastClip;
        readonly Dictionary<string, AudioClip> _voiceCache = new Dictionary<string, AudioClip>();
        System.Random _rnd = new System.Random(7);

        public static GameAudio Instance;

        public static GameAudio Create(Transform parent)
        {
            var g = new GameObject("QY_Audio"); g.transform.SetParent(parent, false);
            var a = g.AddComponent<GameAudio>(); Instance = a; a.Init(); return a;
        }

        void Init()
        {
            _pool = new AudioSource[16];
            for (int i = 0; i < _pool.Length; i++) { var s = gameObject.AddComponent<AudioSource>(); s.playOnAwake = false; s.spatialBlend = 0; _pool[i] = s; }
            _voice = gameObject.AddComponent<AudioSource>(); _voice.playOnAwake = false; _voice.spatialBlend = 0;
            var bg = new GameObject("BGM"); bg.transform.SetParent(transform, false);
            _bgmSrc = bg.AddComponent<AudioSource>(); _bgmSrc.loop = false; _bgmSrc.spatialBlend = 0; _bgmSrc.volume = 0; _bgmSrc.playOnAwake = false;
            // 战斗 BGM: Resources/Audio/Bgm/ 下的曲子, 仅战斗时渐入播放, 平时静音; 原程序化 BGM 已移除
            _bgm = Resources.LoadAll<AudioClip>("Audio/Bgm");
            Build();
        }

        public void SetBgm(bool on) { BgmOn = on; }

        /// <summary>场景切换(GameApp.BuildScene 调用): 换场景则停掉当前曲子, 下一场战斗重新从第一首开始。</summary>
        public void SetScene(string kind)
        {
            kind = kind ?? "";
            if (kind == _scene) return;
            _scene = kind; ResetPlaylist();
        }

        void ResetPlaylist() { _firstDone = false; if (_bgmSrc != null) { _bgmSrc.Stop(); _bgmSrc.clip = null; _bgmSrc.volume = 0; } }

        AudioClip Find(string name) { foreach (var c in _bgm) if (c != null && c.name == name) return c; return null; }

        AudioClip NextClip()
        {
            if (!_firstDone)
            {
                _firstDone = true; string first;
                if (_fight != null && FightFirst.TryGetValue(_fight, out first)) { var c = Find(first); if (c != null) return c; }
            }
            if (_bgm.Length == 0) return null;
            if (_bgm.Length == 1) return _bgm[0];
            AudioClip pick; do pick = _bgm[_rnd.Next(_bgm.Length)]; while (pick == _lastClip);
            return pick;
        }

        /// <summary>战斗中(true)渐入播放战斗 BGM, 否则渐出并暂停(回到战斗时接着放)。一首放完自动随机换下一首。每帧调用。</summary>
        public void SetBattle(bool battle, string fightKind = null)
        {
            if (_bgmSrc == null || _bgm.Length == 0) return;
            if (battle && fightKind != _fight) { _fight = fightKind; ResetPlaylist(); }      // 换了一场战斗 → 从该战斗指定的第一首开始
            _battle = battle && BgmOn; float target = _battle ? BgmVol : 0f;
            _bgmSrc.volume = Mathf.MoveTowards(_bgmSrc.volume, target, Time.unscaledDeltaTime * (_battle ? .5f : .9f));
            if (_battle && !_bgmSrc.isPlaying)
            {
                // 暂停中的曲子还没放完 → 接着放; 否则(没有曲子/已放完) → 换下一首
                bool resume = _bgmSrc.clip != null && _bgmSrc.time > 0f && _bgmSrc.time < _bgmSrc.clip.length - .05f;
                if (resume) _bgmSrc.UnPause();
                else { var c = NextClip(); if (c == null) return; _bgmSrc.clip = c; _lastClip = c; _bgmSrc.time = 0; _bgmSrc.Play(); }
            }
            else if (!_battle && _bgmSrc.isPlaying && _bgmSrc.volume <= .001f) _bgmSrc.Pause();
        }
        public void ToggleBgm() { SetBgm(!BgmOn); }

        public void Play(string name, float vol = 1f)
        {
            AudioClip c; if (!_clips.TryGetValue(name, out c)) return;
            float lim = name == "ting" ? .05f : name == "clash" ? .04f : name == "jade" ? .04f : name == "qi" ? .06f : name == "xiu" ? .05f : name == "pass" ? .3f : name == "slash" ? .08f : 0f;
            float now = Time.unscaledTime; float last; if (lim > 0 && _last.TryGetValue(name, out last) && now - last < lim) return; _last[name] = now;
            var s = _pool[_pi++ % _pool.Length]; s.pitch = 1f + ((float)_rnd.NextDouble() - .5f) * .06f; s.volume = SfxVol * vol; s.clip = c; s.Play();
        }

        // ---------------- 合成 ----------------
        class Buf
        {
            public float[] d; public Buf(float sec) { d = new float[(int)(sec * SR)]; }
            public void Ping(float[] f, float[] v, float dur, float delay = 0, float vol = 1)
            {
                for (int i = 0; i < f.Length; i++)
                {
                    float dd = dur * (1 - i * .18f); int s0 = (int)(delay * SR), n = (int)((dd + .02f) * SR);
                    for (int k = 0; k < n && s0 + k < d.Length; k++)
                    {
                        float t = (float)k / SR; float env = t < .002f ? t / .002f : Mathf.Exp(-t / dd * 7f);
                        d[s0 + k] += Mathf.Sin(6.2831853f * f[i] * t) * v[i] * vol * env;
                    }
                }
            }
            public void Tone(float f0, float dur, int type, float vol, float slide = 0)
            {
                int n = (int)(dur * SR); double ph = 0;
                for (int k = 0; k < n && k < d.Length; k++)
                {
                    float t = (float)k / SR; float f = f0 + slide * (t / dur);
                    ph += f / SR; float p = (float)(ph - Math.Floor(ph)); float w;
                    switch (type) { case 1: w = p < .5f ? 1 : -1; break; case 2: w = p * 2 - 1; break; case 3: w = Mathf.Abs(p * 4 - 2) - 1; break; default: w = Mathf.Sin(6.2831853f * p); break; }
                    float env = (t < .005f ? t / .005f : 1f) * Mathf.Exp(-t / dur * 4f);
                    d[k] += w * vol * env;
                }
            }
            public void Noise(float dur, float vol, float lp, float delay = 0, System.Random r = null)
            {
                r = r ?? new System.Random(3); int s0 = (int)(delay * SR), n = (int)(dur * SR); float y = 0; float a = Mathf.Clamp01(6.2831853f * lp / SR);
                for (int k = 0; k < n && s0 + k < d.Length; k++)
                {
                    float t = (float)k / SR; float x = (float)(r.NextDouble() * 2 - 1); y += a * (x - y);
                    d[s0 + k] += y * vol * Mathf.Exp(-t / dur * 5f) * 2f;
                }
            }
            public void Sweep(float f0, float f1, float dur, float vol, float q, float att = .012f, System.Random r = null)
            {
                r = r ?? new System.Random(5); int n = (int)(dur * SR); float lo = 0, bp = 0;
                for (int k = 0; k < n && k < d.Length; k++)
                {
                    float t = (float)k / SR; float f = f0 * Mathf.Pow(Mathf.Max(60, f1) / f0, t / dur);
                    float F = 2 * Mathf.Sin(Mathf.PI * Mathf.Min(f, 12000) / SR); float x = (float)(r.NextDouble() * 2 - 1);
                    float hi = x - lo - bp / q; bp += F * hi; lo += F * bp;
                    float env = (t < att ? t / att : 1f) * Mathf.Exp(-t / dur * 5f);
                    d[k] += bp * vol * env * 1.6f;
                }
            }
            public AudioClip Make(string name)
            {
                float mx = 0; for (int i = 0; i < d.Length; i++) mx = Mathf.Max(mx, Mathf.Abs(d[i]));
                if (mx > .95f) for (int i = 0; i < d.Length; i++) d[i] *= .95f / mx;
                var c = AudioClip.Create(name, d.Length, 1, SR, false); c.SetData(d, 0); return c;
            }
        }

        void Add(string name, float sec, Action<Buf> f) { var b = new Buf(sec); f(b); _clips[name] = b.Make(name); }

        void Build()
        {
            Add("ting", .2f, b => b.Ping(new[] { 3800f, 5700f }, new[] { .08f, .04f }, .12f));
            Add("shatter", .5f, b => { b.Noise(.06f, .16f, 7500); b.Ping(new[] { 2600f, 4100f, 6200f, 8000f }, new[] { .1f, .08f, .06f, .04f }, .3f); b.Ping(new[] { 3300f, 5100f }, new[] { .07f, .05f }, .35f, .05f); });
            Add("clash", .3f, b => { b.Noise(.025f, .12f, 6500); b.Ping(new[] { 2300f, 3900f, 5600f }, new[] { .11f, .07f, .05f }, .19f); });
            Add("parry", .7f, b => { b.Noise(.03f, .16f, 7000); b.Ping(new[] { 3100f, 5200f, 7400f }, new[] { .12f, .08f, .05f }, .22f); b.Ping(new[] { 3500f, 5900f, 8300f }, new[] { .1f, .07f, .04f }, .26f, .07f); b.Ping(new[] { 6200f, 6270f }, new[] { .025f, .025f }, .55f, .02f); b.Tone(1500, .35f, 0, .08f, 700); });
            Add("jade", .6f, b => b.Ping(new[] { 1760f, 3520f, 5274f }, new[] { .12f, .045f, .02f }, .5f));
            Add("qi", .4f, b => { b.Tone(95, .28f, 0, .28f, -50); b.Noise(.14f, .1f, 150); });
            Add("hit", .15f, b => b.Tone(260, .09f, 1, .05f, -140));
            Add("hurt", .4f, b => { b.Tone(120, .3f, 2, .15f, -70); b.Noise(.15f, .18f, 400); });
            Add("swish", .2f, b => { b.Noise(.14f, .12f, 1800); b.Tone(900, .1f, 0, .04f, 700); });
            Add("xiu", .25f, b => { b.Sweep(3500, 900, .16f, .22f, 9); b.Tone(3500, .15f, 0, .035f, -2600); });
            Add("pass", .35f, b => b.Sweep(2400, 700, .26f, .11f, 5, .05f));
            Add("slash", .2f, b => { b.Sweep(1400, 3200, .12f, .2f, 3.5f); b.Tone(500, .1f, 3, .04f, 900); });
            Add("blink", .3f, b => { b.Noise(.18f, .12f, 1000); b.Tone(500, .15f, 0, .06f, 900); });
            Add("wave", .6f, b => { b.Tone(300, .5f, 2, .1f, 1000); b.Noise(.25f, .15f, 1500); });
            Add("cue", .2f, b => { b.Tone(1320, .12f, 0, .09f); b.Tone(1980, .12f, 0, .06f); });
            Add("stun", .6f, b => { b.Tone(700, .5f, 0, .14f, -400); b.Tone(350, .5f, 3, .1f, -200); });
        }

        // ---------------- 配音 ----------------
        public void PlayVoice(string who, string text)
        {
            if (VoiceVol <= 0f || string.IsNullOrEmpty(text)) return;
            StartCoroutine(VoiceRoutine(Voice.Hash(who, text)));
        }
        public void StopVoice() { if (_voice != null) _voice.Stop(); }

        IEnumerator VoiceRoutine(string hash)
        {
            AudioClip clip;
            if (!_voiceCache.TryGetValue(hash, out clip))
            {
                string path = System.IO.Path.Combine(Application.streamingAssetsPath, "Audio/" + hash + ".mp3");
                string url = path.Contains("://") ? path : "file:///" + path.Replace('\\', '/');
                using (var req = UnityWebRequestMultimedia.GetAudioClip(url, AudioType.MPEG))
                {
                    yield return req.SendWebRequest();
                    if (req.result != UnityWebRequest.Result.Success) yield break;
                    clip = DownloadHandlerAudioClip.GetContent(req);
                }
                if (clip == null) yield break;
                if (_voiceCache.Count > 60) _voiceCache.Clear();
                _voiceCache[hash] = clip;
            }
            _voice.Stop(); _voice.clip = clip; _voice.volume = VoiceVol; _voice.Play();
        }
    }

    /// <summary>五声音阶(宫商角徵羽)程序化 BGM: 缓慢的拨弦 + 低音长垫。运行在音频线程。</summary>
    public class BgmGen : MonoBehaviour
    {
        public float Volume = .16f; public volatile bool Enabled = true;
        static readonly float[] Pent = { 0, 2, 4, 7, 9 };
        double _t; double _nextNote; int _seed = 12345; float _fade;
        readonly float[] _freq = new float[6], _env = new float[6], _ph = new float[6];
        double _padPh, _padPh2; int _root = 0; double _nextBar;

        float Rand() { _seed = _seed * 1103515245 + 12345; return ((_seed >> 8) & 0xFFFF) / 65536f; }

        void OnAudioFilterRead(float[] data, int channels)
        {
            double dt = 1.0 / 44100.0;
            for (int i = 0; i < data.Length; i += channels)
            {
                _fade += ((Enabled ? 1f : 0f) - _fade) * .0004f;
                _t += dt;
                if (_t >= _nextBar) { _nextBar = _t + 6.0; _root = (int)(Rand() * 3) * 2 - 5; }
                if (_t >= _nextNote)
                {
                    _nextNote = _t + 0.45 + Rand() * 0.9;
                    int v = (int)(Rand() * _freq.Length);
                    int deg = (int)(Rand() * 10); int oct = deg / 5; int semi = (int)Pent[deg % 5] + _root + 12 * oct;
                    _freq[v] = 261.63f * Mathf.Pow(2f, semi / 12f); _env[v] = 1f;
                }
                float s = 0;
                for (int v = 0; v < _freq.Length; v++)
                {
                    if (_env[v] < .0005f) continue;
                    _ph[v] += _freq[v] * (float)dt; if (_ph[v] > 1) _ph[v] -= 1;
                    float w = Mathf.Sin(6.2831853f * _ph[v]) + .35f * Mathf.Sin(12.566371f * _ph[v]) + .12f * Mathf.Sin(18.849556f * _ph[v]);
                    s += w * _env[v] * .22f; _env[v] *= .99992f;
                }
                _padPh += 110.0 * Mathf.Pow(2f, _root / 12f) * dt; _padPh2 += 165.0 * Mathf.Pow(2f, _root / 12f) * dt;
                s += (float)(Math.Sin(_padPh * 6.2831853) + .6 * Math.Sin(_padPh2 * 6.2831853)) * .045f;
                s *= Volume * _fade * 2.2f;
                for (int c = 0; c < channels; c++) data[i + c] += s;
            }
        }
    }
}
