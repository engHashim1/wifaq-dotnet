// «سند»: الشخصية التفاعلية في وفاق — صوت سعودي + ترجمة مكتوبة كلمة بكلمة + مكالمة بلا أزرار.
// الصوت: النطق عبر /api/voice/tts (ElevenLabs إن ضُبط، وإلا خدمة الصوت المحلية)، والاستماع عبر /api/voice/stt.
// إن لم تعمل خدمة الصوت: نطق المتصفح احتياطًا، والكتابة بدل الكلام.

export const voice = { tts: null, stt: null, cloudStt: false, checked: false };
export async function checkVoice() {
  try {
    const j = await (await fetch('/api/voice/health')).json();
    voice.tts = j.tts !== 'off' ? 'try' : 'off'; voice.stt = j.stt; voice.cloudStt = !!(j.cloud && j.cloud.stt && j.cloud.stt !== 'local');
  } catch (e) { voice.tts = 'off'; voice.stt = 'off'; }
  voice.checked = true; return voice;
}
export const canListen = () => !!(navigator.mediaDevices && window.MediaRecorder && window.isSecureContext) && voice.stt === 'ready';

// ---------- النطق ----------
let AC = null, current = null, gen = 0;
const clips = new Map(); // text|tone → Promise<{url, words}>
function ctx() { AC = AC || new (window.AudioContext || window.webkitAudioContext)(); if (AC.state === 'suspended') AC.resume(); return AC; }
export function stopSpeaking() {
  gen++;
  try { if (current) { const a = current; current = null; a.pause(); a.dispatchEvent(new Event('ended')); } speechSynthesis.cancel(); } catch (e) { /* */ }
}
// يجلب صوت الجملة وتوقيت كلماتها مسبقًا (لا يشغّله)
export function prefetch(text, tone = 'warm') {
  if (!text || voice.tts === 'off') return Promise.resolve(null);
  const k = tone + '|' + text;
  if (!clips.has(k)) {
    clips.set(k, (async () => {
      const r = await fetch('/api/voice/tts', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ text, tone, align: true }) });
      if (!r.ok) throw new Error('tts ' + r.status);
      if (/json/.test(r.headers.get('content-type') || '')) {
        const j = await r.json(), bin = atob(j.audio), u8 = new Uint8Array(bin.length);
        for (let i = 0; i < bin.length; i++) u8[i] = bin.charCodeAt(i);
        return { url: URL.createObjectURL(new Blob([u8], { type: j.type || 'audio/mpeg' })), words: j.words };
      }
      return { url: URL.createObjectURL(await r.blob()), words: null };
    })().catch(e => { clips.delete(k); throw e; }));
  }
  return clips.get(k);
}
// يتكلم سند ويعيد وعدًا ينتهي بانتهاء الكلام. onLevel(0..1) لحركة الصورة، onWord(i) للترجمة المكتوبة
// الجمل تُولَّد بالتوازي وتُشغَّل بالترتيب: يبدأ سند يتكلم بعد تجهيز أول جملة فقط
export function sentences(text) {
  const out = [];
  for (const p of text.split(/(?<=[^.][.!؟?])\s+/).map(x => x.trim()).filter(Boolean)) {
    // الجمل القصيرة جدًا تُدمج مع التالية كي لا يتقطع الكلام
    if (out.length && out[out.length - 1].split(/\s+/).length < 4) out[out.length - 1] += ' ' + p; else out.push(p);
  }
  return out.length ? out : [text];
}
export function prefetchSay(text, tone = 'warm') { return sentences(text).map(p => prefetch(p, tone).catch(() => null)); }
export async function say(text, { tone = 'warm', onLevel = () => {}, onWord = () => {} } = {}) {
  stopSpeaking();
  const my = gen;
  if (voice.tts !== 'off') {
    try {
      const parts = sentences(text), clips = parts.map(p => prefetch(p, tone));
      let off = 0;
      for (let i = 0; i < parts.length; i++) {
        const clip = await clips[i];
        if (my !== gen) return;
        voice.tts = 'ok';
        const n = parts[i].split(/\s+/).filter(Boolean).length, lastPart = i === parts.length - 1;
        await play(clip, parts[i], onLevel, j => onWord(j === Infinity ? (lastPart ? Infinity : off + n - 1) : off + j));
        off += n;
        if (my !== gen) return;
      }
      return;
    } catch (e) { voice.tts = voice.tts === 'ok' ? 'ok' : 'off'; if (my !== gen) return; }
  }
  return browserSay(text, onLevel, onWord);
}
// توقيت تقديري للكلمات حسب طولها (حين لا يعطينا مزوّد الصوت توقيتًا دقيقًا)
function estimate(text, dur) {
  const w = text.split(/\s+/).filter(Boolean), tot = w.reduce((s, x) => s + x.length + 1, 0) || 1;
  let acc = 0; return w.map(x => { const st = (acc / tot) * dur; acc += x.length + 1; return [st, (acc / tot) * dur]; });
}
// الجوال (خصوصًا الآيفون): يمنع تشغيل الصوت إن لم يبدأ من لمسة، ويكتم مسار Web Audio المعلّق أو مع زر الصامت.
// الحل: عنصر صوت واحد يُفتح بأول لمسة ثم نغيّر مصدره، وعلى الجوال يُشغَّل مباشرة بلا AudioContext.
const MOBILE = /iPhone|iPad|iPod|Android/i.test(navigator.userAgent) || (navigator.maxTouchPoints > 1 && /Mac/.test(navigator.platform));
const SILENT = 'data:audio/wav;base64,UklGRmQGAABXQVZFZm10IBAAAAABAAEAQB8AAIA+AAACABAAZGF0YUAGAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAAA';
let EL = null;
function el() { if (!EL) { EL = new Audio(); EL.setAttribute('playsinline', ''); EL.preload = 'auto'; } return EL; }
export function unlockAudio() {
  const a = el(); if (a.dataset.ok) return;
  a.dataset.ok = '1'; a.src = SILENT;
  a.play().then(() => a.pause()).catch(() => { delete a.dataset.ok; });
  if (!MOBILE) try { ctx(); } catch (e) { /* */ }
}
['pointerdown', 'touchend', 'click', 'keydown'].forEach(ev => document.addEventListener(ev, unlockAudio, { capture: true, passive: true }));
let routed = false, an0 = null;
function play(clip, text, onLevel, onWord) {
  return new Promise(resolve => {
    const a = el(); current = a;
    a.src = clip.url;
    let iv = 0, an = null, buf = null, words = clip.words, last = -1;
    // التحليل الصوتي (لحركة الصورة) على الكمبيوتر فقط، وبشرط أن يكون السياق شغّالًا؛ وإلا حركة تقديرية
    if (!MOBILE) try { const c = ctx(); if (routed || c.state === 'running') { if (!routed) { const src = c.createMediaElementSource(a); an0 = c.createAnalyser(); an0.fftSize = 512; src.connect(an0); an0.connect(c.destination); routed = true; } an = an0; buf = new Uint8Array(an.fftSize); } } catch (e) { an = null; }
    const tick = () => {
      if (an) { an.getByteTimeDomainData(buf); let s = 0; for (const v of buf) { const x = (v - 128) / 128; s += x * x; } onLevel(Math.min(1, Math.sqrt(s / buf.length) * 5)); }
      else onLevel(0.3 + 0.3 * Math.sin(performance.now() / 70));
      if (!words && isFinite(a.duration) && a.duration > 0) words = estimate(text, a.duration);
      if (words) { const t = a.currentTime + 0.05; let i = last; while (i + 1 < words.length && words[i + 1][0] <= t) i++; if (i !== last) { last = i; onWord(i); } }
    };
    let done = false;
    const end = () => { if (done) return; done = true; clearInterval(iv); a.removeEventListener('ended', end); a.removeEventListener('error', end); onLevel(0); onWord(Infinity); if (current === a) current = null; resolve(); };
    a.addEventListener('ended', end); a.addEventListener('error', end);
    // مؤقت لا إطار رسم: يستمر حتى لو كانت الصفحة في الخلفية
    a.play().then(() => { iv = setInterval(tick, 40); }).catch(end);
  });
}
function browserSay(text, onLevel, onWord) {
  return new Promise(resolve => {
    try {
      const u = new SpeechSynthesisUtterance(text); u.lang = 'ar-SA'; u.rate = 0.95;
      const v = speechSynthesis.getVoices().find(x => /^ar/i.test(x.lang)); if (v) u.voice = v;
      const starts = []; let p = 0; for (const w of text.split(/(\s+)/)) { if (w.trim()) starts.push(p); p += w.length; }
      let raf = 0; const tick = () => { onLevel(0.25 + 0.35 * Math.abs(Math.sin(performance.now() / 90))); raf = requestAnimationFrame(tick); };
      u.onboundary = e => { let i = 0; while (i + 1 < starts.length && starts[i + 1] <= e.charIndex) i++; onWord(i); };
      u.onstart = () => { raf = requestAnimationFrame(tick); };
      u.onend = u.onerror = () => { cancelAnimationFrame(raf); onLevel(0); onWord(Infinity); resolve(); };
      speechSynthesis.speak(u);
      setTimeout(() => { if (!speechSynthesis.speaking) { onLevel(0); onWord(Infinity); resolve(); } }, 15000);
    } catch (e) { resolve(); }
  });
}

// ---------- كلمات انتظار قصيرة (تُجهَّز مسبقًا وتُقال فور انتهاء كلام المستخدم) ----------
const FILLERS = {
  child: ['امم.. خلني أفكر', 'أها.. فهمت عليك', 'طيب طيب..', 'حلو.. لحظة'],
  parent: ['امم.. خلني أفكر فيها', 'أها.. فاهم عليك', 'طيب..', 'كلام مهم.. لحظة']
};
let lastFiller = -1;
export function prefetchFillers(who) { (FILLERS[who] || FILLERS.child).forEach(f => prefetch(f, 'curious').catch(() => {})); }
export function filler(who, opts) {
  const list = FILLERS[who] || FILLERS.child;
  let i = Math.floor(Math.random() * list.length); if (i === lastFiller) i = (i + 1) % list.length; lastFiller = i;
  return say(list[i], { tone: 'curious', ...opts });
}

// تحويل التسجيل إلى WAV أحادي 16kHz (صيغة تقبلها النماذج السحابية، وحجمه صغير)
async function toWav(blob) {
  const raw = await ctx().decodeAudioData(await blob.arrayBuffer());
  const rate = 16000, len = Math.max(1, Math.ceil(raw.duration * rate));
  const off = new OfflineAudioContext(1, len, rate);
  const src = off.createBufferSource(); src.buffer = raw; src.connect(off.destination); src.start();
  const pcm = (await off.startRendering()).getChannelData(0);
  // رفع مستوى الصوت المنخفض (مايك الجوال البعيد) قبل الإرسال. المرجع «شبه الذروة» (٩٩٫٥٪ من العينات) لا الذروة،
  // كي لا تمنع نقرة على الشاشة أو طقّة واحدة رفع صوت الكلام؛ وما يتجاوز يُقصّ بنعومة. بحد أقصى ٢٠ ضعفًا.
  const step = Math.max(1, Math.floor(pcm.length / 20000)), sample = [];
  for (let i = 0; i < pcm.length; i += step) sample.push(Math.abs(pcm[i]));
  sample.sort((a, b) => a - b);
  const ref = sample[Math.floor(sample.length * 0.995)] || 0;
  const gain = ref > 0.0005 ? Math.min(20, 0.7 / ref) : 1;
  if (gain > 1.05) for (let i = 0; i < pcm.length; i++) pcm[i] = Math.tanh(pcm[i] * gain);
  const out = new DataView(new ArrayBuffer(44 + pcm.length * 2));
  const str = (o, t) => { for (let i = 0; i < t.length; i++) out.setUint8(o + i, t.charCodeAt(i)); };
  str(0, 'RIFF'); out.setUint32(4, 36 + pcm.length * 2, true); str(8, 'WAVE'); str(12, 'fmt ');
  out.setUint32(16, 16, true); out.setUint16(20, 1, true); out.setUint16(22, 1, true); out.setUint32(24, rate, true);
  out.setUint32(28, rate * 2, true); out.setUint16(32, 2, true); out.setUint16(34, 16, true); str(36, 'data'); out.setUint32(40, pcm.length * 2, true);
  for (let i = 0; i < pcm.length; i++) out.setInt16(44 + i * 2, Math.max(-1, Math.min(1, pcm[i])) * 0x7fff, true);
  return new Blob([out], { type: 'audio/wav' });
}

// ---------- اختيار المايك ----------
// على الكمبيوتر غالبًا عدة «مايكات» وهمية (Steam Streaming، SteelSeries Sonar، Stereo Mix...) وبعضها يرسل صمتًا تامًا.
// نحفظ اختيار المستخدم، وإن كان الافتراضي مايكًا وهميًا ننتقل تلقائيًا لمايك حقيقي.
const MIC_KEY = 'wifaq.mic';
const VIRTUAL_MIC = /steam streaming|virtual|stereo mix|cable output|voicemeeter|vb-audio|what u hear/i;
export const micChoice = () => { try { return localStorage.getItem(MIC_KEY) || ''; } catch { return ''; } };
export function setMic(id) { try { if (id) localStorage.setItem(MIC_KEY, id); else localStorage.removeItem(MIC_KEY); } catch { /* */ } }
export async function mics() {
  try { return (await navigator.mediaDevices.enumerateDevices()).filter(d => d.kind === 'audioinput' && d.deviceId && !['default', 'communications'].includes(d.deviceId)); }
  catch { return []; }
}
const MIC_OPTS = { echoCancellation: true, noiseSuppression: true, autoGainControl: true };
async function openMic() {
  const id = micChoice();
  let stream = null;
  if (id) { try { stream = await navigator.mediaDevices.getUserMedia({ audio: { ...MIC_OPTS, deviceId: { exact: id } } }); } catch (e) { if (e && e.name === 'NotAllowedError') throw e; setMic(''); } }
  if (!stream) stream = await navigator.mediaDevices.getUserMedia({ audio: MIC_OPTS });
  if (!id && VIRTUAL_MIC.test((stream.getAudioTracks()[0] || {}).label || '')) {
    const real = (await mics()).find(d => d.label && !VIRTUAL_MIC.test(d.label));
    if (real) {
      try { const s2 = await navigator.mediaDevices.getUserMedia({ audio: { ...MIC_OPTS, deviceId: { exact: real.deviceId } } }); stream.getTracks().forEach(t => t.stop()); stream = s2; }
      catch { /* نبقى على الافتراضي */ }
    }
  }
  return stream;
}

// ---------- الاستماع ----------
const b64 = blob => new Promise((res, rej) => { const fr = new FileReader(); fr.onload = () => res(String(fr.result).split(',')[1]); fr.onerror = rej; fr.readAsDataURL(blob); });
// تحويل تسجيل خام لنص عبر خدمة الاستماع (احتياط)
export async function sttWav(b64wav) {
  const bin = atob(b64wav), u8 = new Uint8Array(bin.length); for (let i = 0; i < bin.length; i++) u8[i] = bin.charCodeAt(i);
  const r = await fetch('/api/voice/stt', { method: 'POST', headers: { 'content-type': 'audio/wav' }, body: u8 });
  const j = await r.json(); if (!r.ok) throw new Error(j.error || 'stt'); return (j.text || '').trim();
}
// raw: يعيد {wav: base64} بدل النص. vad: يوقف التسجيل تلقائيًا بعد سكوت silenceMs من بداية الكلام، ويلغيه إن لم يتكلم خلال noSpeechMs (النص = '').
// يعيد { stop(), text: Promise<string> }. onStop يُستدعى لحظة انتهاء التسجيل (قبل تحويله لنص).
export async function listen(onLevel = () => {}, { vad = false, raw = false, silenceMs = 1500, noSpeechMs = 8000, maxMs = vad ? 25000 : 12000, onStop = () => {}, onSpeech = () => {} } = {}) {
  const stream = await openMic();
  const label = (stream.getAudioTracks()[0] || {}).label || '';
  const mime = ['audio/webm;codecs=opus', 'audio/webm', 'audio/ogg;codecs=opus', 'audio/mp4'].find(m => MediaRecorder.isTypeSupported(m)) || '';
  const rec = new MediaRecorder(stream, mime ? { mimeType: mime } : undefined);
  const chunks = []; rec.ondataavailable = e => { if (e.data.size) chunks.push(e.data); };
  let raf = 0, an = null, buf = null;
  try { const c = ctx(); const src = c.createMediaStreamSource(stream); an = c.createAnalyser(); an.fftSize = 1024; buf = new Uint8Array(an.fftSize); src.connect(an); } catch (e) { an = null; }
  const t0 = performance.now(); let floor = 0, nFloor = 0, spoke = false, loudMs = 0, quietSince = 0, prev = t0, cancelled = false, maxRms = 0, everRms = 0, deadMic = false;
  const finish = cancel => { if (rec.state !== 'recording') return; cancelled = cancel; clearInterval(raf); onStop(cancel); rec.stop(); };
  const tick = () => {
    const now = performance.now(), dt = now - prev; prev = now;
    if (an) {
      an.getByteTimeDomainData(buf); let s = 0; for (const v of buf) { const x = (v - 128) / 128; s += x * x; }
      const rms = Math.sqrt(s / buf.length); onLevel(Math.min(1, rms * 6));
      if (rms > everRms) everRms = rms;
      if (vad) {
        if (now - t0 < 350) { floor += rms; nFloor++; }
        else {
          // حد الكلام فوق ضجيج الغرفة (أخفض من قبل: مايك الجوال وصوت الطفل غالبًا منخفضان)
          const nf = floor / Math.max(1, nFloor), thr = Math.max(0.012, Math.min(0.05, nf * 2.2));
          if (rms > maxRms) maxRms = rms;
          if (rms > thr) { loudMs += dt; quietSince = 0; if (!spoke && loudMs > 150) { spoke = true; onSpeech(); } }
          else if (spoke) { quietSince = quietSince || now; if (now - quietSince > silenceMs) return finish(false); }
          // لم يُلتقط كلام واضح: إن وُجد أي صوت فوق الضجيج نرسله (المفرّغ يقرر) بدل رميه بصمت، وإلا نلغي
          if (!spoke && now - t0 > noSpeechMs) { deadMic = everRms < 0.001; return finish(deadMic || !(maxRms > Math.max(0.008, nf * 1.6))); }
        }
      }
    }
  };
  raf = setInterval(tick, 40);
  const text = new Promise((resolve, reject) => {
    rec.onstop = async () => {
      clearInterval(raf); clearTimeout(timer); onLevel(0); stream.getTracks().forEach(t => t.stop());
      // صمت رقمي تام طوال التسجيل = المايك المختار لا يوصل صوتًا (مايك وهمي أو مكتوم): لا نرسل شيئًا، ونبلّغ الواجهة
      if (deadMic || (!cancelled && an && everRms < 0.001)) return resolve(raw ? { silent: true, label } : '');
      if (cancelled) return resolve('');
      try {
        let blob = new Blob(chunks, { type: rec.mimeType || 'audio/webm' });
        let wav = null; try { wav = await toWav(blob); blob = wav; } catch (e) { /* نرسل التسجيل الأصلي؛ الخدمة المحلية تفهمه */ }
        if (raw && wav) return resolve({ wav: await b64(wav) }); // الصوت نفسه لسند (يسمع ويرد في طلب واحد)
        const r = await fetch('/api/voice/stt', { method: 'POST', headers: { 'content-type': blob.type }, body: blob });
        const j = await r.json(); if (!r.ok) throw new Error(j.error || 'stt'); resolve((j.text || '').trim());
      } catch (e) { reject(e); }
    };
  });
  rec.start();
  const timer = setTimeout(() => finish(false), maxMs);
  return { stop: () => finish(false), cancel: () => finish(true), text, label };
}

// ---------- الشخصية ----------
// صورة سند ثلاثية الأبعاد: تتنفس وقت الهدوء، تتحرك مع الصوت وقت الكلام، وتميل وتظهر نقاط التفكير وقت التفكير
export function avatar3D(id = 'sanad3d') {
  return `<div class="avatar3d" id="${id}"><img class="a-img" src="/game/sanad/sanad.jpg" alt="سند"><div class="a-dots"><i></i><i></i><i></i></div></div>`;
}
export function avatarMood(el, mood) { if (el) el.dataset.mood = mood; }
export async function avatarSay(el, text, { tone, onLevel = () => {}, onWord } = {}) {
  const img = el.querySelector('.a-img');
  avatarMood(el, 'talk');
  await say(text, { tone, onWord, onLevel: lv => { img.style.transform = `translateY(${(-lv * 4).toFixed(1)}px) scale(${(1 + lv * 0.015).toFixed(3)})`; onLevel(lv); } });
  img.style.transform = ''; avatarMood(el, 'idle');
}
