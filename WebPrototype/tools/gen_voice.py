# -*- coding: utf-8 -*-
"""Generate AI voice mp3 (edge-tts) for game lines. Incremental; --force to regenerate all.
usage: python tools/gen_voice.py [--force] [--list] [--only 说话人]"""
import re, json, os, sys, asyncio
try: sys.stdout.reconfigure(encoding="utf-8")
except Exception: pass
ROOT = os.path.dirname(os.path.dirname(os.path.abspath(__file__)))
AUDIO = os.path.join(ROOT, 'audio')

def fnv(s):
    h = 0x811c9dc5
    b = s.encode('utf-16-le')
    for i in range(0, len(b), 2):
        h ^= b[i] | (b[i + 1] << 8)
        h = (h * 0x01000193) & 0xffffffff
    return '%08x' % h

# who -> (voice, rate, pitch)
VOICES = {
    '': ('zh-CN-YunyangNeural', '-5%', '+0Hz'),
    '沈长老': ('zh-CN-YunyangNeural', '-12%', '-18Hz'),
    '陆沉': ('zh-CN-YunxiNeural', '+0%', '+0Hz'),
    '赵凌': ('zh-CN-YunjianNeural', '+0%', '+0Hz'),
    '林霜': ('zh-CN-XiaoxiaoNeural', '+3%', '+0Hz'),
    '魇雾真人': ('zh-CN-YunjianNeural', '-10%', '-25Hz'),
    '血影': ('zh-CN-YunyangNeural', '-15%', '-28Hz'),
    '鬼手': ('zh-CN-YunxiNeural', '+8%', '-12Hz'),
    # npcs.json (开放世界 NPC)
    '守门弟子': ('zh-CN-YunjianNeural', '+0%', '-6Hz'),
    '扫阶老仆': ('zh-CN-YunyangNeural', '-18%', '-22Hz'),
    '传功长老': ('zh-CN-YunyangNeural', '-14%', '-12Hz'),
    '抄经小师弟': ('zh-CN-YunxiaNeural', '+4%', '+4Hz'),
    '值守师姐': ('zh-CN-XiaoxiaoNeural', '-6%', '-6Hz'),
    '打坐师兄': ('zh-CN-YunxiNeural', '-10%', '-10Hz'),
    '药圃弟子': ('zh-CN-XiaoyiNeural', '+0%', '+2Hz'),
    '老药农': ('zh-CN-YunjianNeural', '-18%', '-26Hz'),
    '切磋弟子': ('zh-CN-YunjianNeural', '+8%', '+6Hz'),
    '云舟执事': ('zh-CN-YunyangNeural', '+0%', '-4Hz'),
    '巡山弟子': ('zh-CN-YunxiNeural', '+4%', '-4Hz'),
    '引路小师妹': ('zh-CN-XiaoyiNeural', '+6%', '+6Hz'),
    '观碑游士': ('zh-CN-YunxiNeural', '-4%', '+0Hz'),
    '守阁女修': ('zh-CN-XiaoxiaoNeural', '-4%', '-2Hz'),
    '养鱼杂役': ('zh-CN-YunjianNeural', '+4%', '+6Hz'),
    '炼丹学徒': ('zh-CN-YunxiaNeural', '+2%', '+2Hz'),
    '守剑童子': ('zh-CN-YunxiaNeural', '+8%', '+10Hz'),
    '观战老修': ('zh-CN-YunyangNeural', '-18%', '-24Hz'),
    '撑舟女修': ('zh-CN-XiaoyiNeural', '+0%', '-2Hz'),
    '守灯老人': ('zh-CN-YunyangNeural', '-20%', '-28Hz'),
}
DEFAULT = ('zh-CN-YunyangNeural', '+0%', '+0Hz')

def unesc(s):
    def f(m):
        c = m.group(1)
        if c[0] == 'u' and len(c) == 5: return chr(int(c[1:], 16))
        return {'n': ' ', 't': ' '}.get(c, c)
    return re.sub(r"\\(u[0-9a-fA-F]{4}|.)", f, s)

STR = r"""(?:'((?:[^'\\n]|\.)*)'|"((?:[^"\\n]|\.)*)")"""
def collect():
    items = []
    g = open(os.path.join(ROOT, 'src', 'game.js'), encoding='utf8').read()
    i = g.find('const STORY')
    j = g.find('\n];', i)
    story = g[i:j]
    pair = re.compile(r"\[\s*" + STR + r"\s*,\s*" + STR + r"\s*\]")
    for m in pair.finditer(story):
        items.append((unesc(m.group(1) if m.group(1) is not None else m.group(2)), unesc(m.group(3) if m.group(3) is not None else m.group(4))))
    bk = re.compile(r"\bbark\(\s*" + STR + r"\s*,\s*" + STR + r"\s*[,)]")
    for m in bk.finditer(g):
        items.append((unesc(m.group(1) if m.group(1) is not None else m.group(2)), unesc(m.group(3) if m.group(3) is not None else m.group(4))))
    # 其它源码里的 bark 调用(模板字符串不支持, 仅字面量)
    for fn in os.listdir(os.path.join(ROOT, 'src')):
        if fn.endswith('.js') and fn != 'game.js':
            t = open(os.path.join(ROOT, 'src', fn), encoding='utf8').read()
            for m in bk.finditer(t):
                items.append((unesc(m.group(1) if m.group(1) is not None else m.group(2)), unesc(m.group(3) if m.group(3) is not None else m.group(4))))
    for fn in ('story1_lines.json', 'story2_lines.json'):
        p = os.path.join(ROOT, 'src', fn)
        if not os.path.exists(p): continue
        d = json.load(open(p, encoding='utf8'))
        for k, v in d.items():
            if k == 'barks':
                for arr in v.values():
                    for w, t in arr: items.append((w, t))
            else:
                for w, t in v: items.append((w, t))
    p = os.path.join(ROOT, 'src', 'npcs.json')
    if os.path.exists(p):
        d = json.load(open(p, encoding='utf8'))
        for loc in d.get('locations', {}).values():
            eb = loc.get('enter_bark')
            if eb: items.append((eb[0], eb[1]))
            for n in loc.get('npcs', []):
                for t in n.get('talk', []):
                    for w, x in t['lines']: items.append((w, x))
                for w, x in n.get('after', []): items.append((w, x))
                b = n.get('bark')
                if b: items.append((n['name'], b) if isinstance(b, str) else tuple(b))
        for k in ('lin_shuang_call', 'elder_after_exam', 'ch2_epilogue'):
            for w, x in d.get(k, []): items.append((w, x))
    seen, out = set(), []
    for w, t in items:
        if (w, t) not in seen: seen.add((w, t)); out.append((w, t))
    return out

def tts_text(t):
    t = re.sub(r'[（(][^）)]*[）)]', '', t)      # 去掉括号动作/操作提示
    t = t.replace('——', '，').replace('—', '，').replace('……', '，').replace('…', '，')
    t = re.sub(r'^[，、\s]+', '', t)
    t = re.sub(r'[，、]{2,}', '，', t)
    return t.strip()

async def one(sem, who, text, path, stats):
    import edge_tts
    v, r, p = VOICES.get(who, DEFAULT)
    tx = tts_text(text)
    if not re.search(r'[\u4e00-\u9fffA-Za-z0-9]', tx):
        stats['skip'].append((who, text)); return
    async with sem:
        for a in range(3):
            try:
                tmp = path + '.tmp'
                await edge_tts.Communicate(tx, v, rate=r, pitch=p).save(tmp)
                if os.path.getsize(tmp) < 500: raise RuntimeError('empty audio')
                os.replace(tmp, path); stats['ok'] += 1; return
            except Exception as e:
                err = e; await asyncio.sleep(1.5 * (a + 1))
        stats['fail'].append((who, text, repr(err)))

async def main():
    force = '--force' in sys.argv
    items = collect()
    if '--list' in sys.argv:
        for w, t in items: print(fnv(w + '|' + t), w, t)
        print(len(items)); return
    os.makedirs(AUDIO, exist_ok=True)
    keep = {fnv(w + '|' + t) + '.mp3' for w, t in items}
    # 孤儿 mp3(不再对应任何台词)总是被清理; --no-prune 可保留
    orphan = [] if '--no-prune' in sys.argv else [f for f in os.listdir(AUDIO) if f.endswith('.mp3') and f not in keep]
    for f in orphan: os.remove(os.path.join(AUDIO, f))
    print('删除孤儿 mp3:', len(orphan))
    stats = {'ok': 0, 'fail': [], 'skip': []}
    sem = asyncio.Semaphore(4); tasks = []; have = 0
    for w, t in items:
        path = os.path.join(AUDIO, fnv(w + '|' + t) + '.mp3')
        if os.path.exists(path) and not force: have += 1; continue
        tasks.append(one(sem, w, t, path, stats))
    await asyncio.gather(*tasks)
    mp3 = [f for f in os.listdir(AUDIO) if f.endswith('.mp3')]
    size = sum(os.path.getsize(os.path.join(AUDIO, f)) for f in mp3)
    print(f'台词 {len(items)} 条; 已有跳过 {have}; 新生成 {stats["ok"]}; 无可读文字跳过 {len(stats["skip"])}; 失败 {len(stats["fail"])}')
    print(f'audio/ 共 {len(mp3)} 个 mp3, {size/1024:.0f} KB (约 {size/6000:.0f} 秒 @48kbps)')
    for s in stats['skip']: print('SKIP', s)
    for f in stats['fail']: print('FAIL', f)

if __name__ == '__main__':
    if '--hash' in sys.argv: print(fnv(sys.argv[sys.argv.index('--hash') + 1]))
    else: asyncio.run(main())
