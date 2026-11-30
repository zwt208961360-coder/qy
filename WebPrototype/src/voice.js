// AI 配音播放: 按 hash(说话人|台词) 查找 audio/<hash>.mp3, 用 HTMLAudioElement(file:// 下可用)
(function () {
  const QY = (window.QY = window.QY || {});
  function hash(s) { s = String(s); let h = 0x811c9dc5; for (let i = 0; i < s.length; i++) { h ^= s.charCodeAt(i); h = Math.imul(h, 0x01000193) >>> 0; } return h.toString(16).padStart(8, '0'); }
  const V = (QY.voice = { enabled: true, volume: 0.9, cur: null, hash });
  V.stop = function () {
    try { window.speechSynthesis && window.speechSynthesis.cancel(); } catch (e) {}
    const a = V.cur; V.cur = null;
    if (a) { try { a.pause(); a.removeAttribute('src'); a.load(); } catch (e) {} }
  };
  V.setEnabled = function (b) { V.enabled = !!b; if (!V.enabled) V.stop(); };
  const FEMALE = ['林霜', '师姐', '值守师姐', '药圃弟子'];
  function pickVoice(who) {
    const vs = (window.speechSynthesis && speechSynthesis.getVoices() || []).filter(v => /^zh/i.test(v.lang)); if (!vs.length) return null;
    const f = FEMALE.includes(who), fem = /Xiaoxiao|Xiaoyi|Huihui|Yaoyao|Hanhan|Female|女/i, mal = /Yunxi|Yunjian|Yunyang|Kangkang|Male|男/i;
    return vs.find(v => /Natural|Online/i.test(v.name) && (f ? fem : mal).test(v.name)) || vs.find(v => (f ? fem : mal).test(v.name)) || vs[0];
  }
  function speak(who, text) {
    try {
      if (!window.speechSynthesis || !V.enabled) return; speechSynthesis.cancel();
      const u = new SpeechSynthesisUtterance(String(text).replace(/[（(][^）)]*[）)]/g, '')); u.lang = 'zh-CN'; u.volume = Math.min(1, V.volume);
      const v = pickVoice(who); if (v) u.voice = v; u.rate = 0.95; u.pitch = (who === '魇雾真人' || who === '鬼手') ? 0.8 : 1;
      speechSynthesis.speak(u);
    } catch (e) {}
  }
  V.speak = speak;
  try { window.speechSynthesis && speechSynthesis.getVoices(); } catch (e) {}
  V.play = function (who, text) {
    if (!V.enabled || text == null) return null;
    V.stop();
    let a;
    try {
      a = new Audio('audio/' + hash((who || '') + '|' + text) + '.mp3');
      a.volume = Math.max(0, Math.min(1, V.volume));
      a.addEventListener('error', function () { if (V.cur === a) { V.cur = null; speak(who, text); } });   // 没有预生成配音(如刚改的台词): 退回系统语音
      a.addEventListener('ended', function () { if (V.cur === a) V.cur = null; });
      V.cur = a;
      const p = a.play();
      if (p && p.catch) p.catch(function () { if (V.cur === a) V.cur = null; });
    } catch (e) { return null; }
    return a;
  };
})();
