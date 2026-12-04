# -*- coding: utf-8 -*-
"""
声线试听: 用本机 VoiceStudio(ElevenLabs 兼容接口, 默认 http://127.0.0.1:3900)给几个角色各生成几句台词,
并把游戏里现有的 edge-tts 版本一起拷出来做 A/B 对比。不改游戏文件。

用法:
  python Tools/voice_test/try_voices.py                 # 生成到 Tools/voice_test/out/
  python Tools/voice_test/try_voices.py --list          # 只列出 VoiceStudio 里的声音档案
  python Tools/voice_test/try_voices.py --engine indextts2   # 指定引擎(model_id), 默认用 App 当前引擎
环境变量: VOICESTUDIO_URL(默认 http://127.0.0.1:3900), OMNIVOICE_API_KEY(有才发)

声音档案匹配: VoiceStudio 里保存的声音档案, 名字里含角色名(如"林霜")就用它; 没有则用 default 声音。
"""
import json, os, sys, shutil, urllib.request, urllib.error

try: sys.stdout.reconfigure(encoding="utf-8")
except Exception: pass

HERE = os.path.dirname(os.path.abspath(__file__))
ROOT = os.path.dirname(os.path.dirname(HERE))
OLD_AUDIO = os.path.join(ROOT, "UnityProject", "Assets", "StreamingAssets", "Audio")
OUT = os.path.join(HERE, "out")
BASE = os.environ.get("VOICESTUDIO_URL", "http://127.0.0.1:3900").rstrip("/") + "/elevenlabs"
KEY = os.environ.get("OMNIVOICE_API_KEY")

# 角色 -> 试听台词(取自游戏剧本)
LINES = {
    "林霜": ["你的剑我看过。稳，且肯听劝。同我去，别问为何。",
             "妖丹被夺了——追！别让他出谷！",
             "魇雾真人不会就此罢手，我已将此事禀报了掌门。你养好伤，再来寻我。"],
    "陆沉": ["师姐，可是魔道中人？",
             "晚辈遵命。"],
    "沈长老": ["陆沉，试剑已过，内门的名册上，从今日起有了你的名字。",
               "山中走走，多听多看。修行不只在剑上。"],
    "魇雾真人": ["青云门的小辈。这片云，如今归本座。",
                 "杀了，药留下！"],
    "明灯禅师": ["一灯能除千年暗，一智能灭万年愚。",
                 "灯……灭了？！"],
    "屠九": ["林霜看见你的脸了。",
             "青云林霜……死在了断云谷。陆沉那小子，怕是要疯。"],
}


def fnv(s):   # 与 Core/Data/StoryData.cs Voice.Hash 一致: FNV-1a over UTF-16 code units of "说话人|台词"
    h = 0x811c9dc5
    b = s.encode("utf-16-le")
    for i in range(0, len(b), 2):
        h ^= b[i] | (b[i + 1] << 8)
        h = (h * 0x01000193) & 0xffffffff
    return "%08x" % h


def req(method, path, body=None):
    data = json.dumps(body, ensure_ascii=False).encode("utf-8") if body is not None else None
    r = urllib.request.Request(BASE + path, data=data, method=method)
    if data is not None: r.add_header("Content-Type", "application/json")
    if KEY: r.add_header("xi-api-key", KEY)
    with urllib.request.urlopen(r, timeout=600) as resp:
        return resp.read()


def voices():
    v = json.loads(req("GET", "/v1/voices"))
    return [(x.get("voice_id"), x.get("name", "")) for x in v.get("voices", [])]


def main():
    try:
        vs = voices()
    except urllib.error.URLError as e:
        print(f"连不上 VoiceStudio ({BASE}): {e}. 先打开 VoiceStudio App。"); return 1
    if "--list" in sys.argv:
        for vid, name in vs: print(vid, name)
        return 0
    model = sys.argv[sys.argv.index("--engine") + 1] if "--engine" in sys.argv else "eleven_multilingual_v2"
    os.makedirs(OUT, exist_ok=True)
    for who, lines in LINES.items():
        vid = next((v for v, n in vs if who in n), "default")
        print(f"== {who}: voice_id={vid}")
        for i, text in enumerate(lines, 1):
            base = os.path.join(OUT, f"{who}_{i}")
            try:
                mp3 = req("POST", f"/v1/text-to-speech/{vid}?output_format=mp3_44100_128",
                          {"text": text, "model_id": model, "language_code": "zh"})
                open(base + "_new.mp3", "wb").write(mp3)
                print(f"   {i}. 新 {len(mp3) // 1024}KB  {text}")
            except urllib.error.HTTPError as e:
                print(f"   {i}. 失败 HTTP {e.code}: {e.read()[:200]!r}")
            old = os.path.join(OLD_AUDIO, fnv(who + "|" + text) + ".mp3")
            if os.path.exists(old): shutil.copyfile(old, base + "_old_edge.mp3")
    print("输出:", OUT)
    return 0


if __name__ == "__main__":
    sys.exit(main())
