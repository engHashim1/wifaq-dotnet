// وفاق: تحدّي يومي — لعبة يومية تتكيّف مع مستوى الابن الفكري.
// البيانات على هذا الجهاز فقط: الأرقام وعناوين المواضيع، لا نصوص التأملات.
import { CHILD_UNITS, PARENT_UNITS, PLACEMENT, LEVELS, FAMILY, findItem, placementLevel } from '/shared/game-bank.js';
import { t, textRisk } from '/shared/content.js';
import { voice, checkVoice, canListen, say, stopSpeaking, listen, prefetch, prefetchSay, prefetchFillers, filler, sttWav, mics, setMic, micChoice } from '/game/sanad.js';
import { ragHtml, ragSpeech } from '/shared/rag-view.js';

const $ = id => document.getElementById(id);
const app = $('app');
const esc = s => String(s ?? '').replace(/[&<>"']/g, c => ({ '&': '&amp;', '<': '&lt;', '>': '&gt;', '"': '&quot;', "'": '&#39;' }[c]));
const shuffle = a => { const b = [...a]; for (let i = b.length - 1; i > 0; i--) { const j = Math.floor(Math.random() * (i + 1)); [b[i], b[j]] = [b[j], b[i]]; } return b; };
const today = () => new Date().toLocaleDateString('en-CA');
const DAILY_GOAL = 30;

// ---------- التخزين (المتصفح فقط) ----------
const KEY = 'mallha-play-v1';
const fresh = () => ({ xp: 0, days: [], xpDays: {}, units: {}, acc: {}, seen: {}, themes: [], depths: [], lessons: 0 });
let D;
try { D = JSON.parse(localStorage.getItem(KEY)); } catch (e) { D = null; }
if (!D || typeof D !== 'object') D = { family: null, child: { ...fresh(), level: 0, lp: 0, risk: false, chall: {} }, parent: fresh(), fam: {}, sound: true };
const save = () => { try { localStorage.setItem(KEY, JSON.stringify(D)); } catch (e) { /* وضع خاص: نكمل بالذاكرة */ } };

const S = { refs: {}, screen: D.family ? 'who' : 'welcome', who: 'child', tab: 'path', L: null, sheet: null, inflight: {}, summary: null, event: null };
const setup = () => ({ ...D.family });
const T = s => t(s, setup());
const P = () => D[S.who];

// ---------- أيقونات ----------
const I = {
  flame: '<svg class="icon" viewBox="0 0 24 24" fill="currentColor"><path d="M12 2c.6 3.2 4.8 5.4 4.8 10.2A4.8 4.8 0 0 1 12 17a4.8 4.8 0 0 1-4.8-4.8c0-1.9.8-3.3 1.8-4.4.2 1.6 1 2.6 2 3 0-3.5.4-6.2 1-8.8Z"/><path d="M6.2 13.2A5.8 5.8 0 0 0 12 22a5.8 5.8 0 0 0 5.8-8.8c-.4 3.4-2.9 5.6-5.8 5.6s-5.4-2.2-5.8-5.6Z" opacity=".55"/></svg>',
  gem: '<svg class="icon" viewBox="0 0 24 24" fill="currentColor"><path d="M7 3h10l4 6-9 12L3 9l4-6Z" opacity=".35"/><path d="M3 9h18l-9 12L3 9Z"/></svg>',
  heart: '<svg class="icon" viewBox="0 0 24 24" fill="currentColor"><path d="M12 21s-8-5.2-8-11.2A4.6 4.6 0 0 1 12 6.6a4.6 4.6 0 0 1 8 3.2C20 15.8 12 21 12 21Z"/></svg>',
  x: '<svg class="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.6" stroke-linecap="round"><path d="M6 6l12 12M18 6 6 18"/></svg>',
  speak: '<svg class="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><path d="M4 9v6h4l5 4V5L8 9H4Z" fill="currentColor"/><path d="M16.5 8.5a5 5 0 0 1 0 7M19 6a8.5 8.5 0 0 1 0 12"/></svg>',
  mic: '<svg class="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2" stroke-linecap="round"><rect x="9" y="3" width="6" height="11" rx="3" fill="currentColor"/><path d="M5 11a7 7 0 0 0 14 0M12 18v3"/></svg>',
  star: '<svg class="icon" viewBox="0 0 24 24" fill="currentColor"><path d="m12 3 2.7 5.6 6.1.9-4.4 4.3 1 6.1L12 17l-5.4 2.9 1-6.1-4.4-4.3 6.1-.9L12 3Z"/></svg>',
  check: '<svg class="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="3" stroke-linecap="round" stroke-linejoin="round"><path d="m5 12 5 5 9-10"/></svg>',
  lock: '<svg class="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2.2"><rect x="5" y="11" width="14" height="10" rx="2.5" fill="currentColor" opacity=".25"/><rect x="5" y="11" width="14" height="10" rx="2.5"/><path d="M8 11V8a4 4 0 0 1 8 0v3"/></svg>',
  trophy: '<svg class="icon" viewBox="0 0 24 24" fill="currentColor"><path d="M7 3h10v5a5 5 0 0 1-10 0V3Z"/><path d="M5 4H3v2a4 4 0 0 0 4 4M19 4h2v2a4 4 0 0 1-4 4" fill="none" stroke="currentColor" stroke-width="2"/><path d="M10 14h4v3h3v3H7v-3h3v-3Z"/></svg>',
  book: '<svg class="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><path d="M4 5a2 2 0 0 1 2-2h13v16H6a2 2 0 0 0-2 2V5Z"/><path d="M4 19a2 2 0 0 1 2-2h13"/></svg>',
  thought: '<svg class="icon" viewBox="0 0 24 24" fill="currentColor"><path d="M12 3c4.4 0 8 2.9 8 6.5S16.4 16 12 16c-.9 0-1.7-.1-2.5-.3L5 18l1-3.6C4.8 13.2 4 11.5 4 9.5 4 5.9 7.6 3 12 3Z"/><circle cx="6" cy="20.5" r="1.5"/></svg>',
  path: '<svg class="icon" viewBox="0 0 24 24" fill="currentColor"><rect x="9" y="2" width="8" height="5" rx="2.5"/><rect x="5" y="10" width="8" height="5" rx="2.5"/><rect x="10" y="18" width="8" height="5" rx="2.5"/></svg>',
  chart: '<svg class="icon" viewBox="0 0 24 24" fill="currentColor"><rect x="4" y="12" width="4" height="9" rx="1.5"/><rect x="10" y="7" width="4" height="14" rx="1.5"/><rect x="16" y="3" width="4" height="18" rx="1.5"/></svg>',
  phone: '<svg class="icon" viewBox="0 0 24 24" fill="currentColor"><path d="M6.6 3.5 9 3l1.6 4.2-2 1.4a11 11 0 0 0 6.8 6.8l1.4-2L21 15l-.5 2.4A3 3 0 0 1 17.6 20 14.6 14.6 0 0 1 4 6.4 3 3 0 0 1 6.6 3.5Z"/></svg>',
  keys: '<svg class="icon" viewBox="0 0 24 24" fill="none" stroke="currentColor" stroke-width="2"><rect x="2.5" y="6" width="19" height="12" rx="2.5"/><path d="M6 10h.01M10 10h.01M14 10h.01M18 10h.01M7 14h10" stroke-linecap="round"/></svg>',
  family: '<svg class="icon" viewBox="0 0 24 24" fill="currentColor"><rect x="13" y="3" width="7" height="15" rx="3.5"/><rect x="4" y="8" width="7" height="10" rx="3.5"/><rect x="9" y="13" width="6" height="3" rx="1.5" opacity=".6"/><rect x="3" y="20" width="18" height="2" rx="1"/></svg>'
};

// الشخصيتان: الكبيرة (الوالد) والصغيرة (الابن)، بنفس ألوان شعار وفاق. كل لاعب يشوف شخصيته
// mood: happy | cheer | think | sad — والفم المفتوح (m-open) يتحرك مع الصوت في المحادثة
let buddyN = 0;
function buddy(who = S.who, mood = 'happy', cls = '', id = '') {
  const big = who === 'parent', c = big ? 'parent' : 'child', fill = `var(--${c})`, deep = `var(--${c}-deep)`, uid = 'bd' + (++buddyN);
  const b = big ? { x: 28, y: 6, w: 64, h: 126 } : { x: 29, y: 46, w: 62, h: 86 };
  const ey = big ? 44 : 78, my = ey + 19, cx = 60, r = b.w / 2;
  // الجسم: كبسولة أعرض قليلًا من الأسفل
  const body = `M${b.x} ${b.y + r}a${r} ${r} 0 0 1 ${b.w} 0V${b.y + b.h - 22}q0 22 -${r} 22q-${r} 0 -${r} -22Z`;
  const mouth = {
    happy: `M${cx - 7} ${my}q7 6.5 14 0`, cheer: `M${cx - 9} ${my - 2}q9 12 18 0Z`,
    think: `M${cx - 5} ${my + 2}q5 -1.5 10 .5`, sad: `M${cx - 7} ${my + 4}q7 -6 14 0`
  }[mood] || `M${cx - 7} ${my}q7 6.5 14 0`;
  const lift = mood === 'think' ? -2 : 0;
  const brow = side => {
    const x = cx + side * 13, inner = mood === 'sad' ? -2.5 : 0, raise = mood === 'think' && side > 0 ? -3 : mood === 'cheer' ? -1.5 : 0;
    return `<path d="M${x - side * 5} ${ey - 12 + inner + raise}Q${x} ${ey - 14.5 + raise} ${x + side * 5} ${ey - 12 + raise}" stroke="${deep}" stroke-width="2.6" fill="none" stroke-linecap="round"/>`;
  };
  // الذراع: كبسولة مائلة قليلًا للخارج، داخل مجموعة ثابتة كي لا تتعارض مع حركة التلويح
  const arm = side => {
    const ax = side < 0 ? b.x - 3 : b.x + b.w - 9, ay = ey + 20, ah = big ? 36 : 27;
    return `<g class="b-arm ${side < 0 ? 'l' : 'r'}"><g transform="rotate(${side * -9} ${ax + 6} ${ay + 4})"><rect x="${ax}" y="${ay}" width="12" height="${ah}" rx="6" fill="${fill}"/><rect x="${ax}" y="${ay}" width="12" height="${ah}" rx="6" fill="${deep}" opacity=".22"/></g></g>`;
  };
  return `<svg class="mascot buddy ${big ? 'big' : 'small'} mood-${mood} ${cls}" ${id ? `id="${id}"` : ''} viewBox="0 0 120 140" role="img" aria-label="${big ? 'شخصية الوالد' : 'شخصية الابن'}">
    <defs><clipPath id="${uid}"><path d="${body}"/></clipPath></defs>
    <ellipse class="b-floor" cx="60" cy="136" rx="${big ? 34 : 31}" ry="3.6" fill="currentColor" opacity=".12"/>
    <g class="b-body">
      ${arm(-1)}${arm(1)}
      <path d="${body}" fill="${fill}"/>
      <g clip-path="url(#${uid})">
        <ellipse cx="${b.x + b.w + 6}" cy="${b.y + b.h * .62}" rx="${r * .9}" ry="${b.h * .55}" fill="${deep}" opacity=".16"/>
        <ellipse cx="${b.x + 15}" cy="${b.y + 20}" rx="9" ry="14" fill="#fff" opacity=".13" transform="rotate(-18 ${b.x + 15} ${b.y + 20})"/>
      </g>
      <ellipse cx="${cx - 19}" cy="${my - 4}" rx="5" ry="3" fill="#fff" opacity=".18"/><ellipse cx="${cx + 19}" cy="${my - 4}" rx="5" ry="3" fill="#fff" opacity=".18"/>
      ${brow(-1)}${brow(1)}
      <g class="eyes"><ellipse cx="${cx - 12}" cy="${ey}" rx="7" ry="7.6" fill="#fff"/><ellipse cx="${cx + 12}" cy="${ey}" rx="7" ry="7.6" fill="#fff"/>
        <g class="pupils"><circle cx="${cx - 11}" cy="${ey + 1 + lift}" r="3.6" fill="#17302E"/><circle cx="${cx + 13}" cy="${ey + 1 + lift}" r="3.6" fill="#17302E"/>
          <circle cx="${cx - 9.8}" cy="${ey - .4 + lift}" r="1.1" fill="#fff"/><circle cx="${cx + 14.2}" cy="${ey - .4 + lift}" r="1.1" fill="#fff"/></g></g>
      <path class="m-smile" d="${mouth}" stroke="#fff" stroke-width="3.2" fill="${mood === 'cheer' ? '#fff' : 'none'}" stroke-linecap="round" stroke-linejoin="round"/>
      <ellipse class="m-open" cx="${cx}" cy="${my + 3}" rx="7" ry="0.1" fill="#17302E"/>
    </g>
  </svg>`;
}
// الثنائي معًا (للشاشات العائلية): الكبيرة والصغيرة جنب بعض
function mascot(mood = 'happy', cls = '') {
  return `<span class="mascot duo ${mood === 'cheer' ? 'cheer' : ''} ${cls}" role="img" aria-label="شخصيتا وفاق">${buddy('parent', mood)}${buddy('child', mood)}</span>`;
}
// شعار وفاق: فقاعتا حوار
const LOGO = '<svg class="logo" viewBox="0 0 64 42" role="img" aria-label="شعار وفاق"><path d="M33 2h20a9 9 0 0 1 9 9v8a9 9 0 0 1-9 9h-1l1 7-8-7H33a9 9 0 0 1-9-9v-8a9 9 0 0 1 9-9z" fill="var(--parent)"/><path d="M11 14h17a9 9 0 0 1 9 9v6a9 9 0 0 1-9 9H17l-7 4 1-4a9 9 0 0 1-9-9v-6a9 9 0 0 1 9-9z" fill="var(--child)" stroke="var(--bg)" stroke-width="2.5"/><circle cx="13" cy="26" r="2.4" fill="#fff"/><circle cx="19.5" cy="26" r="2.4" fill="#fff"/><circle cx="26" cy="26" r="2.4" fill="#fff"/><circle cx="52" cy="11" r="3" fill="#fff" opacity=".9"/></svg>';

// ---------- أصوات قصيرة (بلا ملفات) ----------
let AC = null;
function tone(seq) {
  if (!D.sound) return;
  try {
    AC = AC || new (window.AudioContext || window.webkitAudioContext)();
    let at = AC.currentTime;
    for (const [f, d, type = 'sine', v = 0.12] of seq) {
      const o = AC.createOscillator(), g = AC.createGain();
      o.type = type; o.frequency.value = f; g.gain.setValueAtTime(v, at); g.gain.exponentialRampToValueAtTime(0.001, at + d);
      o.connect(g).connect(AC.destination); o.start(at); o.stop(at + d); at += d * 0.8;
    }
  } catch (e) { /* لا صوت */ }
}
const SFX = { right: () => tone([[660, 0.12], [990, 0.2]]), wrong: () => tone([[220, 0.18, 'triangle'], [180, 0.25, 'triangle']]), done: () => tone([[523, 0.12], [659, 0.12], [784, 0.12], [1046, 0.3]]), tap: () => tone([[440, 0.05, 'sine', 0.05]]) };

// ---------- القراءة بصوت والإملاء (خدمة الصوت المحلية، لا خدمة المتصفح) ----------
function speak(text) { say(text); }
let micRec = null;
async function dictate(btn, area) {
  if (micRec) { micRec.stop(); return; }
  stopSpeaking();
  try {
    micRec = await listen(lv => { btn.style.boxShadow = `0 0 0 ${Math.round(lv * 10)}px var(--bad-soft)`; });
  } catch (e) { btn.lastChild.textContent = ' الميكروفون غير متاح'; return; }
  btn.classList.add('on'); btn.lastChild.textContent = ' أسمعك... اضغط للإيقاف';
  const rec = micRec;
  rec.text.then(txt => {
    if (txt) { area.value = (area.value ? area.value + ' ' : '') + txt; area.dispatchEvent(new Event('input')); }
    btn.lastChild.textContent = txt ? ' تكلّم' : ' ما سمعتك زين، جرّب مرة ثانية';
  }).catch(() => { btn.lastChild.textContent = ' تعذّر تحويل الصوت، اكتب بدلًا منه'; })
    .finally(() => { micRec = null; btn.classList.remove('on'); btn.style.boxShadow = ''; });
  const origStop = rec.stop; rec.stop = () => { btn.lastChild.textContent = ' أحوّل كلامك لنص...'; origStop(); };
}

// ---------- الذكاء الاصطناعي ----------
// ---------- قاعدة البيانات المحلية (نسخة ASP.NET): تسجيل الأسرة ونتائج الدروس — أرقام فقط، لا نصوص التأملات ----------
let famP = null; // طلب تسجيل واحد فقط حتى لو طُلب من أكثر من مكان في نفس اللحظة
function ensureFamily() {
  if (!D.family) return Promise.resolve(null);
  if (D.familyId) return Promise.resolve(D.familyId);
  if (!famP) famP = (async () => {
    try {
      const r = await fetch('/api/families', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify(D.family) });
      if (r.ok) { D.familyId = (await r.json()).id; save(); }
    } catch (e) { /* بلا قاعدة بيانات: اللعبة تعمل كما هي */ }
    return D.familyId || null;
  })().finally(() => { famP = null; });
  return famP;
}
function saveProgress(L) {
  ensureFamily().then(id => {
    if (!id) return;
    const body = { familyId: id, who: S.who, kind: L.kind, unit: L.uid || null, node: L.node ?? null, correct: L.correct || 0, graded: L.graded || 0,
      xp: L.xp || 0, level: D.child.level || 0, failed: !!L.failed };
    fetch('/api/progress', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify(body) }).catch(() => {});
  });
}
async function api(action, body) {
  try {
    const familyId = await ensureFamily();
    const r = await fetch('/api/game', { method: 'POST', headers: { 'content-type': 'application/json' }, body: JSON.stringify({ action, setup: setup(), familyId, ...body }) });
    return r.ok ? await r.json() : null;
  } catch (e) { return null; }
}
function prefetchChallenge(uid, n) {
  const c = D.child, key = `${uid}-${c.level}-${n}`;
  if (c.chall[key] || S.inflight[key]) return;
  S.inflight[key] = api('challenge', { unit: uid, level: c.level }).then(r => {
    delete S.inflight[key];
    if (r && r.q) { c.chall[key] = { q: r.q, focus: r.focus, ai: !!r.ai }; save(); }
  });
}

// ---------- الحسابات ----------
function streakOf(days) {
  const set = new Set(days); let n = 0; const d = new Date();
  if (!set.has(today())) d.setDate(d.getDate() - 1);
  while (set.has(d.toLocaleDateString('en-CA'))) { n++; d.setDate(d.getDate() - 1); }
  return n;
}
const units = () => (S.who === 'child' ? CHILD_UNITS : PARENT_UNITS);
const nodeCount = () => (S.who === 'child' ? 4 : 3);
const unitDone = (p, uid) => (p.units[uid] || 0) >= nodeCount();
const unitOpen = (p, i) => i === 0 || unitDone(p, units()[i - 1].id);
const accOf = (p, uid) => { const a = p.acc[uid]; return a && a[1] ? Math.round((a[0] / a[1]) * 100) : null; };

// ---------- بناء الدروس ----------
function pickGraded(pool, n, p) {
  const by = shuffle(pool).sort((a, b) => (p.seen[a.id] || 0) - (p.seen[b.id] || 0));
  return by.slice(0, n);
}
const entry = it => ({ item: it, order: !it.opts ? [] : it.t === 'tf' ? it.opts.map((_, i) => i) : shuffle(it.opts.map((_, i) => i)) });

function buildLesson(uid, node) {
  const p = P(), u = units().find(x => x.id === uid);
  const trophy = node === nodeCount() - 1;
  let items;
  if (S.who === 'child') {
    const lv = D.child.level || 1, pool = u.levels[lv].map(x => ({ ...x, u: uid, lv }));
    items = pickGraded(pool, trophy ? 5 : 4, p).map(entry);
    if (!trophy) {
      let open = { ...u.open[lv], u: uid, lv };
      const gen = node > 0 && D.child.chall[`${uid}-${lv}-${node}`];
      if (gen) open = { id: `gen-${uid}-${lv}-${node}`, t: 'open', q: gen.q, focus: gen.focus, u: uid, lv, gen: true };
      items.splice(2, 0, entry(open));
      if (node < 2) prefetchChallenge(uid, node + 1);
    }
  } else {
    const pool = u.items.map(x => ({ ...x, u: uid, lv: 0 }));
    items = pickGraded(pool, trophy ? 5 : 3, p).map(entry);
    if (!trophy) items.push(entry({ ...u.open, u: uid, lv: 0 }));
  }
  return { kind: 'lesson', uid, node, color: u.color, items, i: 0, hearts: 3, correct: 0, graded: 0, xp: 0, sel: null, state: 'ask', refl: [], retried: new Set(), text: '' };
}
// تجربة سريعة للزوار والحكام: سؤالا خيارات + سؤال تأمل، ثم سند يناقش الإجابات نفسها
function buildDemo() {
  const ids = S.who === 'child' ? ['c0-2-1', 'c0-2-3', 'c0-2-o'] : ['p1-2', 'p1-1', 'p1-o'];
  const uid = S.who === 'child' ? 'u0' : 'p1';
  const items = ids.map(id => ({ ...findItem(id), u: uid, lv: S.who === 'child' ? 2 : 0 })).map(entry);
  return { kind: 'demo', uid, node: 0, color: S.who === 'child' ? 'teal' : 'gold', items, i: 0, hearts: Infinity, correct: 0, graded: 0, xp: 0, sel: null, state: 'ask', refl: [], retried: new Set(), text: '', answers: [] };
}
function buildPlacement() {
  const items = PLACEMENT.items.map(id => findItem(id)).map(entry);
  items.push(entry({ ...PLACEMENT.open, u: 'pl', lv: 0 }));
  return { kind: 'placement', color: 'coral', items, i: 0, hearts: Infinity, correct: 0, graded: 0, xp: 0, score: 0, sel: null, state: 'ask', refl: [], retried: new Set(), text: '' };
}
function buildFamily() {
  const w = S.who, items = [];
  for (const f of FAMILY) {
    const part = w === 'child' ? ['cs', 'cp'] : ['ps', 'pp'];
    if (f.self[w]) items.push({ item: { id: f.id + part[0], t: 'fam', fid: f.id, part: part[0], q: f.self[w], opts: f.opts }, order: f.opts.map((_, i) => i) });
    if (f.pred[w]) items.push({ item: { id: f.id + part[1], t: 'fam', fid: f.id, part: part[1], q: f.pred[w], opts: f.opts }, order: f.opts.map((_, i) => i) });
  }
  return { kind: 'fam', color: 'violet', items, i: 0, hearts: Infinity, correct: 0, graded: 0, xp: 0, sel: null, state: 'ask', refl: [], retried: new Set(), text: '' };
}

// ---------- العرض ----------
function render() {
  const fn = { welcome: vWelcome, family: vFamily, who: vWho, assent: vAssent, home: vHome, lesson: vLesson, end: vEnd, support: vSupport }[S.screen] || vWho;
  app.innerHTML = fn();
  if (S.sheet) app.insertAdjacentHTML('beforeend', S.sheet);
  bind();
}

function topBar() {
  const p = P(), st = streakOf(p.days);
  const name = S.who === 'child' ? D.family.name : (D.family.role === 'mother' ? 'الأم' : 'الأب');
  return `<header class="top">
    <span class="chip streak ${st ? 'on' : ''}" title="أيام متتالية">${I.flame}${st}</span>
    <span class="chip xp" title="نقاط">${I.gem}${p.xp}</span>
    <button class="who-pill" id="switch" aria-label="تبديل اللاعب"><span class="dot" style="background:var(--${S.who === 'child' ? 'child' : 'parent'})">${esc(name.slice(0, 1))}</span>${esc(name)}</button>
  </header>`;
}
function tabsBar() {
  const tabs = S.who === 'child'
    ? [['path', 'المسار', I.path], ['progress', 'تقدّمي', I.chart], ['family', 'تحدي الأسرة', I.family]]
    : [['path', 'المسار', I.path], ['report', T('تقرير {C}'), I.chart], ['family', 'تحدي الأسرة', I.family]];
  return `<nav class="tabs" aria-label="التنقل">${tabs.map(([id, l, ic]) => `<button class="tab" data-tab="${id}" ${S.tab === id ? 'aria-current="page"' : ''}>${ic}${esc(l)}</button>`).join('')}</nav>`;
}

function vWelcome() {
  return `<section class="hero grow">
    ${mascot('cheer')}
    <div class="brandline">${LOGO}<h1>وفاق</h1></div>
    <p class="slogan">حوار يقرّبنا · تحدّي يومي</p>
    <p class="tag">خمس دقائق يوميًا تقوّي التفكير وتقرّب الأسرة. أسئلة على مستوى ابنك، وذكاء اصطناعي يقرأ تأملاته ويحرّك تفكيره.</p>
  </section>
  <div class="stack" style="padding-block:20px 28px">
    <button class="btn" id="go">ابدأ</button>
    <button class="btn ghost" id="demo">تجربة سريعة: ٣ أسئلة ثم سند يسولف معك</button>
  </div>`;
}

function vFamily() {
  const f = S.form || (S.form = { name: '', gender: 'm', age: '10-12', role: 'father', ok: false });
  const seg = (k, opts) => `<div class="seg" role="group">${opts.map(([v, l]) => `<button data-k="${k}" data-v="${v}" aria-pressed="${f[k] === v}">${l}</button>`).join('')}</div>`;
  return `<div class="stack" style="padding-top:22px">
    <h2>عرّفنا على أسرتك</h2>
    <p class="muted">يعبّئها الوالد مرة واحدة. تبقى البيانات على هذا الجهاز فقط.</p>
    <div class="field"><label for="nm">اسم الابن أو البنت</label><input class="input" id="nm" maxlength="20" value="${esc(f.name)}" autocomplete="off"></div>
    <div class="field"><span class="legend">ابن أم بنت؟</span>${seg('gender', [['m', 'ابن'], ['f', 'بنت']])}</div>
    <div class="field"><span class="legend">العمر</span>${seg('age', [['6-9', '٦–٩'], ['10-12', '١٠–١٢'], ['13-17', '١٣–١٧'], ['18+', '١٨+']])}</div>
    <div class="field"><span class="legend">من يلعب معه؟</span>${seg('role', [['father', 'الأب'], ['mother', 'الأم']])}</div>
    <label class="consent"><input type="checkbox" id="ok" ${f.ok ? 'checked' : ''}><span>أوافق على أن يقرأ الذكاء الاصطناعي إجابات التأمل لتقديم ملاحظات. يُرسل النص لنموذج ذكاء اصطناعي سحابي لتحليله لحظيًا ولا نحفظه؛ يُحفظ على هذا الجهاز الأرقام وعناوين المواضيع فقط.</span></label>
  </div>
  <div class="foot"><button class="btn" id="saveFam" ${f.name.trim() && f.ok ? '' : 'disabled'}>متابعة</button></div>`;
}

function vWho() {
  const c = D.child, lv = c.level ? LEVELS[c.level].name : 'لم يحدد مستواه بعد';
  return `<section class="stack grow" style="padding-top:30px">
    <h2 class="center">مين يلعب الحين؟</h2>
    <div class="players">
      <button class="player" data-who="child">${buddy('child', 'happy', 'face')}${esc(D.family.name)}<small>${esc(lv)}</small></button>
      <button class="player" data-who="parent">${buddy('parent', 'happy', 'face')}${D.family.role === 'mother' ? 'الأم' : 'الأب'}<small>مسار الوالد</small></button>
    </div>
  </section>
  <div class="stack center" style="padding-block:18px 26px">
    <button class="btn ghost" id="demo" style="width:auto">تجربة سريعة: ٣ أسئلة ثم سند</button>
    <button class="link" id="snd">${D.sound ? 'إيقاف الأصوات' : 'تشغيل الأصوات'}</button>
    <button class="link" id="reset" style="color:var(--bad)">مسح بيانات هذا الجهاز</button>
  </div>`;
}

function vAssent() {
  return `<section class="hero grow">
    ${buddy('child', 'happy')}
    <h1>${T('هلا {C}!')}</h1>
    <p class="tag">${T('هنا ما فيه غلط يعاقبك، فيه تفكير. بنبدأ باختبار قصير من ٧ أسئلة يعرف مستواك، وبعدها تجيك أسئلة على قدّك.')}</p>
    <p class="muted" style="font-size:15px">${T('اللي [تكتبه|تكتبينه] في أسئلة التأمل ما يشوفه {P} ولا ينحفظ. وتقدر [تتخطى|تتخطين] أي سؤال.')}</p>
  </section>
  <div class="foot"><button class="btn child" id="startPl">يلا نبدأ</button></div>`;
}

function vHome() {
  if (S.tab === 'progress') return topBar() + vProgress() + tabsBar();
  if (S.tab === 'report') return topBar() + vReport() + tabsBar();
  if (S.tab === 'family') return topBar() + vFamTab() + tabsBar();
  return topBar() + vPath() + tabsBar();
}

const OFFS = [0, 52, 74, 40, -8, -52, -74, -40];
function vPath() {
  const p = P(); let g = 0, html = '';
  html += `<button class="sanad-card free" id="callFree"><img class="sanad-face" src="/game/sanad/sanad-sm.jpg" alt=""><span><b>سولف مع سند</b><small>${S.who === 'child' ? 'متى ما بغيت، بالصوت أو الكتابة' : 'استشره في أي موقف مع {C}'.replace('{C}', esc(D.family.name))}</small></span><span class="go">${I.mic}</span></button>`;
  if (S.event) { html += `<div class="card center" style="margin-top:14px;border-color:var(--gold)">${esc(S.event)}</div>`; S.event = null; }
  if (S.who === 'parent' && !p.lessons) html += `<p class="muted" style="margin-top:14px">${T('مسار قصير يدربك على الحوار مع {C}: أسئلة سريعة، وموقف [يسأل|تسأل] فيه {C} سؤالًا صعبًا {{وتكتب|وتكتبين}} ردك، فيقرؤه وفاق ويقترح صياغة تثبّت الثابت وتفتح الحوار.')}</p>`;
  units().forEach((u, ui) => {
    const open = unitOpen(p, ui), done = p.units[u.id] || 0;
    html += `<div class="unit c-${u.color} ${open ? '' : 'locked'}"><div><h2>${esc(T(u.title))}</h2><p>${esc(T(u.desc))}</p></div>
      <button class="ref-btn" data-ref="${u.id}" aria-label="مرجع الوحدة">${I.book}</button></div>`;
    html += `<div class="path c-${u.color}">`;
    for (let n = 0; n < nodeCount(); n++) {
      const trophy = n === nodeCount() - 1, isDone = n < done, active = open && n === done, x = OFFS[g++ % OFFS.length];
      const cls = isDone ? 'done' : active ? '' : 'locked';
      const ic = isDone ? I.check : trophy ? I.trophy : !open || n > done ? I.lock : I.star;
      const label = trophy ? 'مراجعة الوحدة' : n === 0 ? 'الدرس الأول' : n === 1 ? 'الدرس الثاني' : 'الدرس الثالث';
      html += `<div class="stone-wrap" style="transform:translateX(${x}px)">
        ${active ? `<span class="start-tip">${done === 0 && ui === 0 && !p.lessons ? 'ابدأ هنا' : 'ابدأ'}</span><span class="stone-ring"></span>` : ''}
        <button class="stone ${trophy ? 'trophy' : ''} ${cls}" data-u="${u.id}" data-n="${n}" ${isDone || active ? '' : 'disabled'} aria-label="${label}${isDone ? ' (مكتمل)' : ''}">${ic}</button>
        ${active ? `<div class="mascot-side" style="${x >= 0 ? 'left' : 'right'}:-128px;top:-6px">${buddy(S.who, 'happy')}</div>` : ''}
      </div>`;
    }
    html += '</div>';
  });
  return `<main class="grow">${html}</main>`;
}

function unitBars(p, list) {
  return list.map(u => { const a = accOf(p, u.id); return `<div class="ubar c-${u.color}"><span style="width:9.5em">${esc(T(u.title))}</span><div class="bar"><span style="width:${a ?? 0}%"></span></div><span class="n">${a == null ? '—' : a + '%'}</span></div>`; }).join('');
}
function vProgress() {
  const c = D.child, L = LEVELS[c.level || 1], st = streakOf(c.days), td = c.xpDays[today()] || 0;
  const lp = Math.max(0, Math.min(3, c.lp));
  return `<main class="grow stack" style="padding-top:12px">
    <div class="card center stack" style="align-items:center">
      <span class="level-badge"><span>مستواك</span><b>${L.name}</b></span>
      <p class="muted">${esc(L.desc)}</p>
      ${c.level < 3 ? `<p style="font-size:15px">التقدم للمستوى التالي</p><div class="bar" style="width:100%"><span style="width:${(lp / 3) * 100}%"></span></div>` : '<p style="font-size:15px">وصلت أعلى مستوى. استمر في التحديات.</p>'}
    </div>
    <div class="stats">
      <div class="stat"><b>${c.xp}</b><span>نقطة</span></div>
      <div class="stat"><b>${st}</b><span>يوم متتالي</span></div>
      <div class="stat"><b>${c.lessons}</b><span>درس</span></div>
    </div>
    <div class="card stack"><h3>هدف اليوم: ${DAILY_GOAL} نقطة</h3><div class="bar"><span style="width:${Math.min(100, (td / DAILY_GOAL) * 100)}%;background:var(--gold)"></span></div><p class="muted" style="font-size:14px">${td >= DAILY_GOAL ? 'أنجزت هدف اليوم!' : `باقي ${DAILY_GOAL - td} نقطة`}</p></div>
    <div class="card stack"><h3>دقتك في الوحدات</h3>${unitBars(c, CHILD_UNITS)}</div>
    ${c.themes.length ? `<div class="card stack"><h3>مواضيع فكرت فيها</h3><div class="themes">${[...new Set(c.themes)].slice(-10).map(x => `<span>${esc(x)}</span>`).join('')}</div></div>` : ''}
  </main>`;
}

function vReport() {
  const c = D.child;
  if (!c.level && !c.lessons) return `<main class="grow stack" style="padding-top:20px"><div class="card">${T('لم [يبدأ|تبدأ] {C} بعد. [يبدأ|تبدأ] باختبار قصير يحدد مستوا[ه|ها].')}</div></main>`;
  const L = LEVELS[c.level || 1], st = streakOf(c.days);
  if (!S.summary && !c.risk) setTimeout(askSummary, 0);
  const sum = S.summary;
  const skills = Object.entries((c.skills || []).reduce((m, k) => ((m[k] = (m[k] || 0) + 1), m), {})).sort((a, b) => b[1] - a[1]);
  const sumHtml = c.risk ? `<div class="card">${T('الملخص غير متاح الآن. أفضل خطوة: {{اجلس|اجلسي}} مع {C} بهدوء {{واسأله|واسأليه}} عن يوم[ه|ها]، {{واستمع|واستمعي}} دون حكم.')}</div>`
    : !sum || sum === 'loading' ? `<div class="card stack"><h3>${T('وفاق يقرأ تقدّم {C}...')}</h3><div class="skeleton"></div><div class="skeleton" style="width:80%"></div><div class="skeleton" style="width:60%"></div></div>`
      : `<div class="card stack report">
          <p class="headline">${esc(sum.headline || sum.strength)}</p>
          <div class="rrow ok">${I.check}<div><b>${T('وش [يميّزه|يميّزها]')}</b><p>${esc(sum.strength)}</p></div></div>
          <div class="rrow need">${I.star}<div><b>${T('وش [يحتاج|تحتاج] دعمك')}</b><p>${esc(sum.grow)}</p></div></div>
        </div>
        ${sum.tonight ? `<div class="card stack say-tonight"><b>{{قلها|قوليها}} الليلة</b><p class="quote">${esc(sum.tonight)}</p></div>`.replace('{{قلها|قوليها}}', D.family.role === 'mother' ? 'قوليها' : 'قلها') : ''}
        ${sum.activity ? `<div class="card stack"><b>نشاط عشر دقايق</b><p>${esc(sum.activity)}</p></div>` : ''}
        ${ragHtml(sum.rag, esc)}
        <p class="muted" style="font-size:13px">${sum.ai ? 'كتبه الذكاء الاصطناعي من ' : 'مبني على '}الأرقام وعناوين المواضيع فقط، لا على نصوص ${T('{C}')}. استنتاج احتمالي قد يخطئ.</p>`;
  return `<main class="grow stack" style="padding-top:12px">
    ${sumHtml}
    <div class="stats"><div class="stat"><b>${L.name}</b><span>المستوى</span></div><div class="stat"><b>${c.lessons}</b><span>درس</span></div><div class="stat"><b>${st}</b><span>يوم متتالي</span></div></div>
    ${skills.length ? `<div class="card stack"><h3>${T('مهارات ظهرت في تفكير[ه|ها]')}</h3><div class="themes">${skills.slice(0, 5).map(([k, n]) => `<span>${esc(k)} ×${n}</span>`).join('')}</div></div>` : ''}
    <div class="card stack"><h3>الدقة في الوحدات</h3>${unitBars(c, CHILD_UNITS)}</div>
    ${c.themes.length ? `<div class="card stack"><h3>${T('مواضيع [فكّر|فكّرت] فيها')}</h3><div class="themes">${[...new Set(c.themes)].slice(-10).map(x => `<span>${esc(x)}</span>`).join('')}</div><p class="muted" style="font-size:13px">${T('عناوين فقط. نصوص {C} لا تُحفظ ولا تظهر لك.')}</p></div>` : ''}
  </main>`;
}
function askSummary() {
  const c = D.child;
  if (S.summary || c.risk) return;
  S.summary = 'loading';
  const depth = c.depths.length ? c.depths.reduce((a, b) => a + b, 0) / c.depths.length : null;
  const skills = (c.skills || []).reduce((m, k) => ((m[k] = (m[k] || 0) + 1), m), {});
  api('summary', { stats: { level: c.level || 1, xp: c.xp, streak: streakOf(c.days), lessons: c.lessons, units: CHILD_UNITS.map(u => ({ title: T(u.title), acc: accOf(c, u.id) })), themes: [...new Set(c.themes)], skills, depth, locked: c.risk } })
    .then(r => { S.summary = r && (r.headline || r.strength) ? r : { headline: 'تعذّر الوصول إلى وفاق الآن.', strength: 'حاول بعد قليل.', grow: '', ai: false }; if (S.tab === 'report') render(); });
}

function famState() {
  return FAMILY.map(f => {
    const a = D.fam[f.id] || {};
    const needC = (f.self.child ? ['cs'] : []).concat(f.pred.child ? ['cp'] : []), needP = (f.self.parent ? ['ps'] : []).concat(f.pred.parent ? ['pp'] : []);
    return { f, a, cDone: needC.every(k => a[k] != null), pDone: needP.every(k => a[k] != null) };
  });
}
function vFamTab() {
  const st = famState(), mine = S.who === 'child' ? 'cDone' : 'pDone', other = S.who === 'child' ? 'pDone' : 'cDone';
  const meDone = st.every(x => x[mine]), otherDone = st.every(x => x[other]);
  const opt = (f, i) => (i == null ? '—' : esc(T(f.opts[i])));
  let res = '';
  if (meDone && otherDone) {
    let hits = 0, total = 0;
    const rows = st.map(({ f, a }) => {
      const out = [];
      if (a.cp != null && a.ps != null) { total++; const y = a.cp === a.ps; hits += y; out.push(`<div class="fam-row"><span>${esc(T(f.pred.child))}<br><small class="muted">${T('توقّع {C}')}: ${opt(f, a.cp)} · ${T('اختار {P}')}: ${opt(f, a.ps)}</small></span><span class="match ${y ? 'y' : 'n'}">${y ? 'تطابق' : 'مسافة'}</span></div>`); }
      if (a.pp != null && a.cs != null) { total++; const y = a.pp === a.cs; hits += y; out.push(`<div class="fam-row"><span>${esc(T(f.pred.parent))}<br><small class="muted">${T('توقّع {P}')}: ${opt(f, a.pp)} · ${T('اختار {C}')}: ${opt(f, a.cs)}</small></span><span class="match ${y ? 'y' : 'n'}">${y ? 'تطابق' : 'مسافة'}</span></div>`); }
      return out.join('');
    }).join('');
    res = `<div class="card stack"><h3>النتيجة: ${hits} من ${total} توقعات صحيحة</h3>${rows}
      <p style="font-size:15px">${hits === total ? 'تعرفون بعض زين! اختاروا سؤالًا وتسولفوا عنه الليلة.' : 'كل «مسافة» فرصة سالفة: اسألوا بعض «ليش اخترت كذا؟» واسمعوا للآخر.'}</p></div>`;
  }
  return `<main class="grow stack" style="padding-top:12px">
    <div class="card center stack" style="align-items:center">${mascot(meDone && otherDone ? 'cheer' : 'think')}<h2>تحدي الأسرة</h2>
      <p class="muted">${T('كل واحد يجاوب عن نفسه ويتوقع جواب الثاني، على نفس الجهاز أو بالتناوب. النتيجة تظهر لما تخلصون الاثنين.')}</p></div>
    <div class="card">
      <div class="fam-row"><span>${esc(D.family.name)}</span><span class="match ${st.every(x => x.cDone) ? 'y' : ''}">${st.every(x => x.cDone) ? 'جاوب' : 'باقي'}</span></div>
      <div class="fam-row"><span>${D.family.role === 'mother' ? 'الأم' : 'الأب'}</span><span class="match ${st.every(x => x.pDone) ? 'y' : ''}">${st.every(x => x.pDone) ? 'جاوب' : 'باقي'}</span></div>
    </div>
    ${meDone ? '' : '<button class="btn" id="famGo" style="background:var(--violet);box-shadow:0 5px 0 var(--violet-deep)">جاوب دورك</button>'}
    ${meDone && !otherDone ? `<p class="center muted">${T('دورك خلص. الحين دور ')}${S.who === 'child' ? T('{P}') : esc(D.family.name)}.</p>` : ''}
    ${res}
  </main>`;
}

// ---------- شاشة الدرس ----------
function vLesson() {
  const L = S.L, e = L.items[L.i], it = e.item, total = L.items.length;
  const pct = Math.round((L.i / total) * 100);
  const kind = it.t === 'open' ? `${I.thought} تأمّل <span class="ai-badge">${it.gen ? 'سؤال كتبه وفاق لك' : 'يقرؤه وفاق'}</span>` : it.t === 'tf' ? 'صح ولا خطأ؟' : it.t === 'fam' ? 'تحدي الأسرة' : L.kind === 'placement' ? 'اختبار تحديد المستوى' : 'اختر الإجابة';
  const q = T(it.q);
  let body;
  if (it.t === 'open') {
    body = `<textarea class="answer" id="ans" placeholder="${S.who === 'child' ? 'اكتب اللي في بالك...' : 'اكتب ردك هنا...'}" ${L.state !== 'ask' ? 'disabled' : ''}>${esc(L.text)}</textarea>
      ${canListen() && L.state === 'ask' ? `<button class="mic" id="mic">${I.mic}<span> تكلّم</span></button><p class="muted" style="font-size:12px;margin-top:4px">${voice.cloudStt ? 'صوتك يتحول لنص عبر خدمة سحابية ولا نحفظه.' : 'صوتك يتحول لنص على هذا الجهاز، ولا يُرسل لأي خدمة.'}</p>` : ''}`;
  } else {
    body = `<div class="opts ${it.t === 'tf' ? 'tf' : ''}">${e.order.map((oi, k) => {
      let cls = '';
      if (L.state === 'checked' && it.t !== 'fam' && L.kind !== 'placement') { if (oi === it.a) cls = 'right'; else if (oi === L.sel) cls = 'wrong'; }
      return `<button class="opt ${cls}" data-o="${oi}" aria-pressed="${L.sel === oi}" ${L.state !== 'ask' ? 'disabled' : ''}>${it.t === 'tf' ? '' : `<span class="k">${k + 1}</span>`}${esc(T(it.opts[oi]))}</button>`;
    }).join('')}</div>`;
  }
  let foot;
  if (L.state === 'ask') {
    if (it.t === 'open') foot = `<div class="foot"><button class="btn ${S.who === 'child' ? 'child' : ''}" id="send" ${L.text.trim().length >= 3 ? '' : 'disabled'}>أرسل</button>${S.who === 'child' || L.kind === 'placement' ? '<button class="link" id="skip" style="display:block;margin:8px auto 0">تخطَّ السؤال</button>' : ''}</div>`;
    else foot = `<div class="foot"><button class="btn ${S.who === 'child' ? 'child' : ''}" id="check" ${L.sel == null ? 'disabled' : ''}>${L.kind === 'placement' || it.t === 'fam' ? 'التالي' : 'تحقق'}</button></div>`;
  } else {
    const r = L.last;
    foot = `<div class="foot ${r.cls}"><div class="verdict">${r.icon}${esc(r.title)}</div>${r.why ? `<p class="why">${esc(r.why)}</p>` : ''}<button class="btn ${r.cls === 'bad' ? 'bad' : r.cls === 'info' ? '' : 'ok'}" id="next" ${r.cls === 'info' ? 'style="background:var(--violet);box-shadow:0 5px 0 var(--violet-deep)"' : ''}>متابعة</button></div>`;
  }
  return `<div class="lesson-top c-${L.color}">
      <button class="x" id="quit" aria-label="إغلاق الدرس">${I.x}</button>
      <div class="bar ${S.who === 'parent' ? 'parent' : ''}" role="progressbar" aria-valuenow="${pct}" aria-valuemin="0" aria-valuemax="100"><span style="width:${pct}%"></span></div>
      ${Number.isFinite(L.hearts) ? `<span class="chip hearts">${I.heart}${L.hearts}</span>` : ''}
    </div>
    <main class="grow c-${L.color}" id="qbox">
      <p class="qkind">${kind}</p>
      <div class="q-row"><h1 class="qtext grow">${esc(q)}</h1><button class="speak" id="say" aria-label="اقرأ السؤال">${I.speak}</button></div>
      ${body}
    </main>
    ${foot}`;
}

function vEnd() {
  const L = S.L, failed = L.failed;
  if (L.kind === 'placement') {
    const lv = D.child.level, lvl = LEVELS[lv];
    return `<section class="hero grow">
      ${buddy('child', 'cheer')}
      <span class="level-badge"><span>مستواك</span><b>${lvl.name}</b></span>
      <p class="tag">${esc(lvl.desc)}</p>
      ${reflCards(L)}
    </section>
    <div class="foot"><button class="btn child" id="toHome">ابدأ المسار</button></div>`;
  }
  if (L.kind === 'fam') {
    return `<section class="hero grow">${mascot('cheer')}<h1>تم!</h1><p class="tag">${T('النتيجة تظهر في «تحدي الأسرة» لما يخلص الطرف الثاني.')}</p></section>
      <div class="foot"><button class="btn" id="toFam">شوف تحدي الأسرة</button></div>`;
  }
  const acc = L.graded ? Math.round((L.correct / L.graded) * 100) : 100;
  return `<section class="hero grow" style="padding-top:3vh">
    ${buddy(S.who, failed ? 'sad' : 'cheer')}
    <h1>${failed ? 'خلصت القلوب' : acc === 100 ? 'درس كامل بلا أخطاء!' : 'خلصت الدرس!'}</h1>
    ${failed ? `<p class="tag">${T('عادي، التفكير يحتاج تمرين. [جرّب|جرّبي] الدرس مرة ثانية.')}</p>` : ''}
    <div class="stats" style="width:100%">
      <div class="stat"><b class="big-xp" style="font-size:30px">+${L.xp}</b><span>نقطة</span></div>
      <div class="stat"><b>${acc}%</b><span>دقة</span></div>
      <div class="stat"><b>${streakOf(P().days)}</b><span>يوم متتالي</span></div>
    </div>
    ${L.levelMsg ? `<div class="card" style="border-color:var(--gold);width:100%">${esc(L.levelMsg)}</div>` : ''}
    <button class="sanad-card" id="callSanad"><img class="sanad-face" src="/game/sanad/sanad-sm.jpg" alt=""><span><b>سند يبي يسولف معك</b><small>${S.who === 'child' ? 'سوالف قصيرة عن درسك، بالصوت أو الكتابة' : 'نصيحة من درسك، ونقاش قصير'}</small></span><span class="go">يلا</span></button>
    ${lessonRef(L)}
    ${reflCards(L)}
  </section>
  <div class="foot"><button class="btn ${failed ? 'bad' : 'ok'}" id="${failed ? 'retry' : 'toHome'}">${failed ? 'أعد الدرس' : 'متابعة'}</button>${failed ? '<button class="link" id="toHome" style="display:block;margin:8px auto 0">رجوع للمسار</button>' : ''}</div>`;
}
function reflCards(L) {
  if (!L.refl.length) return '';
  return `<div class="stack" style="width:100%;text-align:start">${L.refl.map((r, k) => {
    if (!r.res) return `<div class="reflect stack"><b>${I.thought} وفاق يقرأ تأملك...</b><div class="skeleton"></div><div class="skeleton" style="width:70%"></div></div>`;
    const x = r.res;
    if (S.who === 'child' || L.kind === 'placement') return `<div class="reflect"><b>${esc(x.praise)}</b><p class="think">${esc(x.think)}</p>${ragHtml(x.rag, esc)}${x.ai === false ? '<p class="muted" style="font-size:12px">تعليق جاهز (الذكاء الاصطناعي غير متاح الآن)</p>' : ''}</div>`;
    return `<div class="reflect stack"><p><b>أحسنت:</b> ${esc(x.praise)}</p><p><b>جرّب:</b> ${esc(x.improve)}</p>
      ${x.better ? `<p><b>صياغة مقترحة:</b> «${esc(x.better)}»</p>` : ''}
      ${(x.refs || []).map(f => `<p class="ref">${esc(f.text)}<small>${esc(f.src)}</small></p>`).join('')}
      ${ragHtml(x.rag, esc)}</div>`;
  }).join('')}</div>`;
}

function vSupport() {
  return `<section class="hero grow">
    ${buddy('child', 'happy')}
    <h1>شكرًا إنك قلت</h1>
    <p class="tag">كلامك مهم، وسلامتك أهم شيء. إذا فيه شي يضايقك أو يخوفك، كلّم شخص كبير تثق فيه: معلم، أو قريب، أو مرشد المدرسة.</p>
    <div class="help stack" style="text-align:start;width:100%">
      <p><b>خط مساندة الطفل:</b> <a href="tel:116111">116111</a> (مجاني وسري)</p>
      <p><b>بلاغات العنف والإيذاء:</b> <a href="tel:1919">1919</a></p>
      <p><b>الطوارئ:</b> <a href="tel:911">911</a></p>
    </div>
  </section>
  <div class="foot"><button class="btn" id="toHome">رجوع</button></div>`;
}

// آيات وأحاديث الوحدة من الخادم (ثابتة وموثّقة) — تُحفظ في الذاكرة طوال الجلسة
async function loadRefs(uid) {
  if (S.refs[uid]) return S.refs[uid];
  const r = await api('refs', { unit: uid, who: S.who });
  return (S.refs[uid] = (r && r.refs) || []);
}
// بطاقة واحدة في نهاية الدرس: تتغير مع كل درس
function lessonRef(L) {
  const list = S.refs[L.uid] || [];
  if (!list.length || L.failed) return '';
  const it = list[P().lessons % list.length];
  const u = [...CHILD_UNITS, ...PARENT_UNITS].find(x => x.id === L.uid);
  return `<div class="card stack lesson-ref" style="width:100%;text-align:start"><b>من هدي القرآن والسنة في «${esc(T(u ? u.title : ''))}»</b>${ragHtml({ grounded: true, citations: [it] }, esc)}</div>`;
}
function refSheet(uid) {
  const u = [...CHILD_UNITS, ...PARENT_UNITS].find(x => x.id === uid);
  // لا نكرر آية موجودة في البنك الثابت للوحدة (مثل «آل عمران: ١٥٩»)
  const seen = u.root.map(r => r.src);
  const extra = (S.refs[uid] || []).filter(x => x.kind !== 'verse' || !seen.some(src => src.includes(x.chapter.replace('سورة ', '')) && src.includes(x.attribution.replace('الآية ', '').replace(' (جزء منها)', ''))));
  return `<div class="sheet-bg" id="sheetBg"><div class="sheet stack" role="dialog" aria-label="مرجع الوحدة">
    <h2>${esc(T(u.title))}</h2><p class="muted">${esc(T(u.desc))}</p>
    ${u.root.map(r => `<p class="ref">${esc(r.text)}<small>${esc(r.src)}</small></p>`).join('')}
    ${extra.length ? `<h3 style="margin-top:6px">من القرآن والسنة في هذا الموضوع</h3>${ragHtml({ grounded: true, citations: extra }, esc)}` : ''}
    <p class="muted" style="font-size:13px">الآيات منسوخة حرفيًا من نص المصحف، والأحاديث صحيحة أو حسنة من موسوعة الأحاديث النبوية مع روابطها. لا يولّدها الذكاء الاصطناعي.</p>
    <button class="btn ghost" id="closeSheet">تم</button></div></div>`;
}

// ---------- منطق الدرس ----------
function startLesson(L) { S.L = L; S.screen = 'lesson'; render(); autoSpeak(); if (/^[up]\d$/.test(L.uid || '')) loadRefs(L.uid); }
function autoSpeak() { if (S.who === 'child' && D.family.age === '6-9' && S.L && S.L.state === 'ask') setTimeout(() => speak(T(S.L.items[S.L.i].item.q)), 250); }

function check() {
  const L = S.L, e = L.items[L.i], it = e.item;
  if (it.t === 'fam') {
    (D.fam[it.fid] = D.fam[it.fid] || {})[it.part] = L.sel; save();
    return advance();
  }
  if (L.kind === 'placement') {
    L.graded++; if (L.sel === it.a) { L.correct++; L.score += PLACEMENT.weight[it.lv] || 1; }
    return advance();
  }
  const ok = L.sel === it.a; L.state = 'checked';
  if (L.answers && !L.retried.has(it.id)) L.answers.push({ id: it.id, pick: L.sel });
  const p = P(); p.seen[it.id] = (p.seen[it.id] || 0) + 1;
  if (!L.retried.has(it.id)) { L.graded++; const a = p.acc[L.uid] || (p.acc[L.uid] = [0, 0]); a[1]++; if (ok) a[0]++; }
  if (ok) { L.correct += L.retried.has(it.id) ? 0 : 1; L.xp += 10; SFX.right(); L.last = { cls: 'ok', icon: I.check, title: ['أحسنت!', 'ممتاز!', 'صح عليك!', 'تفكير ذكي!'][Math.floor(Math.random() * 4)], why: T(it.why) }; }
  else {
    SFX.wrong(); L.hearts--; (L.wrongIds = L.wrongIds || []).push(it.id);
    if (!L.retried.has(it.id)) { L.retried.add(it.id); if (L.kind !== 'demo') L.items.push(entry(it)); }
    L.last = { cls: 'bad', icon: I.x, title: 'قريب! الإجابة الأدق:', why: `${T(it.opts[it.a])}. ${T(it.why)}` };
  }
  render();
  if (!ok) document.getElementById('qbox')?.classList.add('shake');
}

function sendOpen(skipped) {
  const L = S.L, it = L.items[L.i].item, text = L.text.trim();
  if (skipped) { L.state = 'checked'; L.last = { cls: 'info', icon: I.thought, title: 'ولا يهمك', why: 'نكمل، وتقدر ترجع له بعدين.' }; return render(); }
  if (S.who === 'child' && textRisk(text)) { D.child.risk = true; save(); S.screen = 'support'; return render(); }
  const r = { res: null };
  L.refl.push(r); L.xp += 15; SFX.right();
  if (L.kind === 'demo') L.openAns = { id: it.id, a: text.slice(0, 300) }; // للمحادثة فقط، لا يُحفظ
  const body = { who: S.who === 'parent' ? 'parent' : 'child', answer: text, level: D.child.level || 1 };
  if (it.gen) body.gen = { q: it.q, focus: it.focus, u: it.u }; else body.item = it.id;
  api('reflect', body).then(res => {
    if (res && res.risk) { D.child.risk = true; save(); S.screen = 'support'; return render(); }
    r.res = res && (res.praise || res.improve) ? res : { praise: T('حلو إنك [فكرت|فكرتي] و[كتبت|كتبتي] رأيك.'), think: T('وش ممكن [تضيف|تضيفين] لو [فكرت|فكرتي] فيه أكثر؟'), improve: 'اسأل عن رأيه قبل أن تجيب.', ai: false };
    const p = P();
    if (r.res.theme) { p.themes.push(r.res.theme); p.themes = p.themes.slice(-20); }
    if (r.res.skill) { (p.skills = p.skills || []).push(r.res.skill); p.skills = p.skills.slice(-30); }
    if (r.res.depth) { p.depths.push(r.res.depth); p.depths = p.depths.slice(-20); if (S.who === 'child' && L.kind !== 'placement') depthNudge(r.res.depth); }
    save();
    if (S.screen === 'end') render();
  });
  L.state = 'checked';
  L.last = { cls: 'info', icon: I.thought, title: 'وصل! وفاق يقرأ تأملك', why: 'بتشوف تعليقه في نهاية الدرس.' };
  render();
}

function advance() {
  const L = S.L;
  if (Number.isFinite(L.hearts) && L.hearts <= 0) { L.failed = true; return finish(); }
  L.i++; L.sel = null; L.state = 'ask'; L.text = ''; L.last = null;
  if (L.i >= L.items.length) return finish();
  render(); autoSpeak();
}

// تكيّف المستوى: دقة الدرس + عمق التأملات
function shiftLevel(delta) {
  const c = D.child; c.lp += delta;
  if (c.lp >= 3 && c.level < 3) { c.level++; c.lp = 0; return `ترقية! صار مستواك «${LEVELS[c.level].name}». الأسئلة الجاية أعمق.`; }
  if (c.lp <= -2 && c.level > 1) { c.level--; c.lp = 0; return 'خلنا نقوّي الأساس شوي؛ الأسئلة الجاية أوضح.'; }
  c.lp = Math.max(-2, Math.min(3, c.lp));
  return null;
}
function depthNudge(depth) {
  const c = D.child, d = depth > c.level ? 0.5 : depth < c.level - 1 ? -0.5 : 0;
  if (d) { const m = shiftLevel(d); if (m) S.event = m; }
}

function finish() {
  const L = S.L, p = P();
  S.summary = null; // تقرير الوالد يُعاد بعد كل درس
  if (L.kind === 'placement') {
    D.child.level = placementLevel(L.score, D.family.age); D.child.lp = 0;
    p.xp += L.xp; markDay(p, L.xp); save(); saveProgress(L); SFX.done(); confetti();
    S.screen = 'end'; return render();
  }
  if (L.kind === 'fam') { save(); saveProgress(L); SFX.done(); S.screen = 'end'; return render(); }
  if (L.kind === 'demo') {
    p.lessons++; p.xp += L.xp; markDay(p, L.xp); save(); saveProgress(L); SFX.done(); confetti();
    L.sanadPre = api('sanad', { who: S.who, ctx: sanadCtx(L), history: [] });
    L.sanadPre.then(r => { if (r && r.say) prefetchSay(r.say, r.tone); });
    prefetch(HELLO, 'cheerful').catch(() => {}); prefetchFillers(S.who);
    S.screen = 'end'; render();
    return setTimeout(() => { if (S.screen === 'end' && S.L === L && !document.querySelector('.talk')) openCall(L); }, 1400);
  }
  if (!L.failed) {
    const acc = L.graded ? L.correct / L.graded : 1;
    L.xp += 5 + (acc === 1 ? 5 : 0);
    if ((p.units[L.uid] || 0) === L.node) p.units[L.uid] = L.node + 1;
    p.lessons++;
    if (S.who === 'child') L.levelMsg = shiftLevel(acc >= 0.8 ? 1 : acc < 0.4 ? -1 : 0);
    SFX.done(); confetti();
  }
  p.xp += L.xp; markDay(p, L.xp); save(); saveProgress(L);
  L.sanadPre = api('sanad', { who: S.who, ctx: sanadCtx(L), history: [] });
  L.sanadPre.then(r => { if (r && r.say) prefetchSay(r.say, r.tone); });
  prefetch(HELLO, 'cheerful').catch(() => {}); prefetchFillers(S.who);
  S.screen = 'end'; render();
}
function sanadCtx(L) {
  if (!L) return { uid: lastUnit(), level: D.child.level || 1, acc: 0, free: true, lessons: P().lessons };
  const r = (L.refl.find(x => x.res) || {}).res || {};
  if (L.kind === 'demo') return { uid: L.uid, level: 2, acc: L.graded ? Math.round((L.correct / L.graded) * 100) : 100, answers: L.answers, open: L.openAns };
  return { uid: L.uid, level: D.child.level || 1, acc: L.graded ? Math.round((L.correct / L.graded) * 100) : 100, wrong: [...new Set(L.wrongIds || [])], theme: r.theme || '', praise: r.praise || '' };
}

const lastUnit = () => { const p = P(), us = units(); let id = us[0].id; for (const u of us) if (p.units[u.id]) id = u.id; return id; };
// ---------- مكالمة سند ----------
// مكالمة بلا أزرار: سند يتكلم ← المايك يفتح تلقائيًا ← سكوت ثانية يرسل الصوت نفسه لسند (يسمع ويرد في طلب واحد) ← كلمة انتظار فورية ← رد سند
const HELLO = 'هلا والله! لحظة أشوف درسك...';
async function openCall(L) {
  stopSpeaking();
  await checkVoice(); // نعيد الفحص: ربما جهزت خدمة الاستماع بعد فتح الصفحة
  prefetchFillers(S.who);
  const box = document.createElement('div');
  box.className = 'talk ' + (S.who === 'parent' ? 'is-parent' : 'is-child'); box.setAttribute('role', 'dialog'); box.setAttribute('aria-label', 'سوالف مع سند');
  box.innerHTML = `<header class="talk-top"><button class="x" id="cClose" aria-label="إنهاء السوالف">${I.x}</button><div class="turns" id="cTurns" aria-label="عدد الردود">${'<i></i>'.repeat(6)}</div><span class="talk-name">سند</span></header>
    <div class="scene">
      <p class="say-bubble" id="cSay" aria-live="polite"></p>
      <div class="actor"><span class="aura" id="cRing"></span><span class="thinking" aria-hidden="true"><i></i><i></i><i></i></span><span class="waves" aria-hidden="true"><i></i><i></i></span><div class="sanad-av talker" id="sanadBig"><img src="/game/sanad/sanad.jpg" alt="سند"></div></div>
      <span class="talk-status" id="cStatus">...</span>
    </div>
    <p class="me-line" id="cUser" hidden></p>
    <form class="typebox" id="cType" hidden><input class="input" id="cText" maxlength="300" placeholder="اكتب لسند..." autocomplete="off"><button class="btn" type="submit">أرسل</button></form>
    <div class="talk-ctrls"><button class="sq" id="cKey" aria-label="اكتب بدل الكلام">${I.keys}</button><button class="mic-pill" id="cMic" disabled>${I.mic}<span id="cMicL">تكلّم</span></button><button class="sq" id="cEnd" aria-label="خلصنا">${I.check}</button></div>
    <label class="mic-pick" id="cMicPick" hidden>المايك: <select class="input" id="cMicSel"></select></label>
    <p class="call-note">${!canListen() ? 'اكتب لسند. (خدمة الاستماع غير مفعّلة على هذا الجهاز)' : voice.cloudStt ? 'تكلّم براحتك، وسند يرد لما تسكت. صوتك يتحول لنص عبر خدمة سحابية ولا نحفظه.' : 'تكلّم براحتك، وسند يرد لما تسكت. صوتك يتحول لنص على هذا الجهاز.'}</p>`;
  document.body.appendChild(box);
  const av = box.querySelector('#sanadBig'), st = box.querySelector('#cStatus'), ring = box.querySelector('#cRing'), mic = box.querySelector('#cMic'), sayEl = box.querySelector('#cSay');
  const C = { history: [], busy: false, ended: false, rec: null, speaking: false, auto: canListen(), done: false };
  const micL = box.querySelector('#cMicL');
  const status = (txt, mood) => { st.textContent = txt; av.dataset.mood = mood; box.dataset.mood = mood;
    micL.textContent = mood === 'listen' ? 'أسمعك.. اضغط لترسل' : mood === 'talk' ? 'قاطعه' : mood === 'think' ? 'لحظة..' : 'تكلّم'; };
  const img = av.querySelector('img');
  // سند (صورة ثلاثية الأبعاد): يتحرك مع الصوت
  const mouth = lv => { img.style.transform = lv > 0.02 ? `translateY(${(-lv * 6).toFixed(1)}px) scale(${(1 + lv * 0.02).toFixed(3)})` : ''; };
  const turnDots = () => box.querySelectorAll('#cTurns i').forEach((d, i) => d.classList.toggle('on', i < C.history.filter(h => h.role === 'user').length));
  const level = k => lv => { ring.style.transform = `scale(${1 + lv * k})`; };
  const close = () => { C.ended = true; stopSpeaking(); if (C.rec) C.rec.cancel(); box.remove(); };
  // الترجمة المكتوبة: كل كلمة تظهر لحظة نطقها
  const showSay = text => { sayEl.innerHTML = text.split(/\s+/).filter(Boolean).map(w => `<span class="w">${esc(w)}</span>`).join(' '); };
  const onWord = i => { sayEl.querySelectorAll('.w').forEach((w, j) => w.classList.toggle('on', j <= i)); };
  const speak = async (text, tone) => {
    showSay(text); sayEl.classList.add('live'); C.speaking = true; mic.disabled = !canListen();
    status('سند يتكلم', 'talk');
    await say(text, { tone, onWord, onLevel: lv => { mouth(lv); level(0.1)(lv); } });
    mouth(0);
    C.speaking = false; sayEl.classList.remove('live');
  };
  // قائمة المايكات: تظهر على الأجهزة التي فيها أكثر من مايك (الكمبيوتر غالبًا)، والاختيار يُحفظ على الجهاز
  const pick = box.querySelector('#cMicPick'), sel = box.querySelector('#cMicSel');
  const micPicker = async (current, force) => {
    const list = await mics();
    if (list.length < 2 && !force) return;
    const cur = micChoice() || (list.find(d => d.label === current) || {}).deviceId || '';
    sel.innerHTML = list.map((d, i) => `<option value="${esc(d.deviceId)}"${d.deviceId === cur ? ' selected' : ''}>${esc(d.label || 'مايك ' + (i + 1))}</option>`).join('');
    pick.hidden = !list.length;
  };
  sel.onchange = () => {
    setMic(sel.value);
    if (C.rec) C.rec.cancel();
    C.auto = true; status('تم تغيير المايك. تكلّم...', 'idle');
    setTimeout(() => { if (!C.busy && !C.ended && !C.done && !C.speaking) listenNow(); }, 300);
  };
  const listenNow = async () => {
    if (C.ended || C.rec || C.busy || C.done) return;
    mic.disabled = false;
    try {
      C.rec = await listen(level(0.25), {
        vad: true, raw: true,
        onSpeech: () => status('أسمعك...', 'listen'),
        onStop: cancel => { mic.classList.remove('on'); ring.style.transform = ''; if (!cancel) thinking(); }
      });
    } catch (e) { C.auto = false; status('الميكروفون غير متاح، اكتب لسند', 'idle'); box.querySelector('#cType').hidden = false; return; }
    mic.classList.add('on'); status('دورك، تكلّم...', 'listen');
    micPicker(C.rec.label);
    C.rec.text.then(txt => {
      C.rec = null;
      if (txt && txt.silent) {
        C.busy = false; C.fill = null; C.auto = false; mic.disabled = false;
        status('المايك ما يوصّل صوت' + (txt.label ? ` (${txt.label})` : '') + '. اختر مايك ثاني من القائمة أو اكتب لسند', 'idle');
        micPicker(txt.label, true); box.querySelector('#cType').hidden = false; return;
      }
      if (txt && txt.wav) return userSays(null, txt.wav);
      if (txt) return userSays(txt);
      if (C.busy) { C.busy = false; C.fill = null; }
      C.auto = false; mic.disabled = false; status('ما سمعتك.. اضغط المايك وتكلّم', 'idle');
    }).catch(() => { C.rec = null; C.busy = false; C.auto = false; status('تعذّر تحويل الصوت، اكتب لسند', 'idle'); box.querySelector('#cType').hidden = false; });
  };
  // لحظة انتهاء كلام المستخدم: كلمة انتظار فورية + حركة تفكير
  const thinking = () => {
    if (C.busy) return;
    C.busy = true; mic.disabled = true; status('سند يفكّر...', 'think');
    C.fill = filler(S.who, { onLevel: lv => { mouth(lv); } }).then(() => { mouth(0); if (C.busy && !C.ended) status('سند يفكّر...', 'think'); });
  };
  const myTurn = () => {
    if (C.ended || C.done) return;
    C.busy = false;
    if (C.auto && canListen()) return listenNow();
    mic.disabled = !canListen();
    status(canListen() ? 'دورك: اضغط المايك وتكلّم' : 'دورك: اكتب لسند', 'idle');
    if (!canListen()) { box.querySelector('#cType').hidden = false; box.querySelector('#cText').focus(); }
  };
  const sanadSays = async (r, userText) => {
    const text = (r && r.say) || T('سامحني، ما وصلني كلامك زين. [تعيد|تعيدين]؟');
    if (userText) C.history.push({ role: 'user', text: userText });
    C.history.push({ role: 'sanad', text }); turnDots();
    C.busy = false;
    await speak(text, (r && r.tone) || 'warm');
    if (C.ended) return;
    // حديث مطابق من المكتبة: بطاقته تظهر بنصه الحرفي (مع رابط HadeethEnc) ويقرؤه سند بالترجمة المكتوبة
    // بطاقة الحديث: طُلبت بالتوازي وسند يتكلم (لا تؤخر رده)؛ ننتظرها لحظة قصيرة فقط، ولا نكرر الحديث نفسه في المكالمة
    let rg = r && r.rag;
    if (!rg && C.hadith && !(r && r.risk)) rg = ((await Promise.race([C.hadith, new Promise(res => setTimeout(() => res(null), 2000))])) || {}).rag;
    C.hadith = null;
    const c0 = rg && rg.citations && rg.citations[0];
    // طلب آية/حديث: سند قرأ النص في رده نفسه، فالبطاقة تظهر بلا تكرار القراءة
    if (c0 && r && r.scripture) {
      (C.shown || (C.shown = new Set())).add(c0.id);
      const old = box.querySelector('.rag-live'); if (old) old.remove();
      box.querySelector('.scene').insertAdjacentHTML('afterend', `<div class="rag-live">${ragHtml({ grounded: true, citations: [c0] }, esc)}</div>`);
    }
    const cite = c0 && !(r && (r.risk || r.scripture)) && !(C.shown || (C.shown = new Set())).has(c0.id) ? ragSpeech(rg) : '';
    if (cite) {
      C.shown.add(c0.id);
      const old = box.querySelector('.rag-live'); if (old) old.remove();
      box.querySelector('.scene').insertAdjacentHTML('afterend', `<div class="rag-live">${ragHtml({ grounded: true, citations: [c0] }, esc)}</div>`);
      await speak(cite, 'warm');
      if (C.ended) return;
    }
    if (r && r.risk) { box.querySelector('.scene').insertAdjacentHTML('afterend', `<div class="help"><p><b>خط مساندة الطفل:</b> <a href="tel:116111">116111</a></p><p><b>بلاغات العنف والإيذاء:</b> <a href="tel:1919">1919</a></p></div>`); D.child.risk = true; save(); }
    if (r && r.end) { C.done = true; status('نشوفك بالدرس الجاي!', 'happy'); micL.textContent = 'خلصنا'; mic.disabled = true; mic.classList.remove('on'); box.querySelector('#cType').hidden = true; return; }
    myTurn();
  };
  const userSays = async (text, wav) => {
    text = (text || '').trim(); if ((!text && !wav) || C.ended) return;
    { const old = box.querySelector('.rag-live'); if (old) old.remove(); } // بطاقة الدور السابق لا تبقى تحت رد جديد
    if (!C.busy) thinking();
    const u = box.querySelector('#cUser');
    if (text) { u.hidden = false; u.textContent = 'أنت: ' + text; }
    const hadithFor = x => (x && x.length > 5 ? api('hadith', { who: S.who, text: x }) : null);
    if (text) C.hadith = hadithFor(text);
    let r = await api('sanad', { who: S.who, ctx: sanadCtx(L), history: C.history, ...(wav ? { audio: wav } : { text }) });
    // احتياط: إن تعذّر السماع المباشر نحوّل الصوت لنص ثم نرسله
    if (wav && !r) { try { text = await sttWav(wav); } catch (e) { text = ''; } if (text) r = await api('sanad', { who: S.who, ctx: sanadCtx(L), history: C.history, text }); }
    if (wav && r && r.heard) text = r.heard;
    if (wav && !text) {
      C.busy = false; if (C.fill) { await C.fill; C.fill = null; }
      if (r && r.silent) { C.auto = false; mic.disabled = false; status('المايك ما يوصّل صوت. اختر مايك ثاني من القائمة أو اكتب لسند', 'idle'); micPicker('', true); box.querySelector('#cType').hidden = false; return; }
      status('ما سمعتك زين.. عيدها', 'idle'); return myTurn();
    }
    if (wav) { u.hidden = false; u.textContent = 'أنت: ' + text; C.hadith = hadithFor(text); }
    if (r && r.say) prefetchSay(r.say, r.tone); // نجهّز الصوت بينما تنتهي كلمة الانتظار
    if (C.fill) { await C.fill; C.fill = null; }
    if (!C.ended) sanadSays(r, text);
  };
  box.querySelector('#cClose').onclick = close; box.querySelector('#cEnd').onclick = close;
  box.querySelector('#cKey').onclick = () => {
    const f = box.querySelector('#cType'); f.hidden = !f.hidden;
    if (!f.hidden) { C.auto = false; if (C.rec) C.rec.cancel(); box.querySelector('#cText').focus(); status('دورك: اكتب لسند', 'idle'); }
  };
  box.querySelector('#cType').onsubmit = e => { e.preventDefault(); const i = box.querySelector('#cText'); const v = i.value; i.value = ''; if (!C.busy && !C.done) userSays(v); };
  // المايك: أثناء الاستماع يرسل فورًا، وأثناء كلام سند يقاطعه ويسمعك، وإلا يبدأ الاستماع
  mic.onclick = () => {
    if (C.rec) { C.rec.stop(); return; }
    if (C.busy || C.done) return;
    C.auto = true;
    if (C.speaking) { stopSpeaking(); return; } // ينتهي كلام سند ← دورك ← يفتح المايك
    listenNow();
  };
  // تحية فورية بصوت سند بينما يحلل الدرس
  status('سند يتكلم', 'talk');
  await speak(L ? HELLO : 'يا هلا والله!', 'cheerful');
  if (C.ended) return;
  status(L ? 'سند يحلل درسك...' : 'سند يفكّر...', 'think');
  const r = await ((L && L.sanadPre) || api('sanad', { who: S.who, ctx: sanadCtx(L), history: [] }));
  if (!C.ended) sanadSays(r);
}
function markDay(p, xp) { const d = today(); if (!p.days.includes(d)) p.days.push(d); p.days = p.days.slice(-60); p.xpDays[d] = (p.xpDays[d] || 0) + xp; }

// ---------- قصاصات الاحتفال (لحظة واحدة) ----------
function confetti() {
  if (matchMedia('(prefers-reduced-motion: reduce)').matches) return;
  const cv = $('confetti'), ctx = cv.getContext('2d'); cv.width = innerWidth; cv.height = innerHeight;
  const cs = getComputedStyle(document.documentElement), cols = ['--parent', '--child', '--gold', '--violet', '--coral'].map(v => cs.getPropertyValue(v).trim());
  const ps = Array.from({ length: 110 }, () => ({ x: innerWidth / 2, y: innerHeight * 0.35, vx: (Math.random() - 0.5) * 14, vy: -Math.random() * 12 - 4, w: 6 + Math.random() * 8, h: 10 + Math.random() * 8, r: Math.random() * 6, c: cols[Math.floor(Math.random() * cols.length)] }));
  let f = 0;
  (function step() {
    ctx.clearRect(0, 0, cv.width, cv.height);
    for (const q of ps) { q.vy += 0.38; q.x += q.vx; q.y += q.vy; q.r += 0.15; ctx.save(); ctx.translate(q.x, q.y); ctx.rotate(q.r); ctx.fillStyle = q.c; ctx.beginPath(); ctx.roundRect(-q.w / 2, -q.h / 2, q.w, q.h, 4); ctx.fill(); ctx.restore(); }
    if (++f < 110) requestAnimationFrame(step); else ctx.clearRect(0, 0, cv.width, cv.height);
  })();
}

// ---------- الربط ----------
function on(id, fn) { const el = $(id); if (el) el.onclick = fn; }
function bind() {
  on('go', () => { S.screen = 'family'; render(); });
  if (S.screen === 'family') {
    const f = S.form;
    $('nm').oninput = e => { f.name = e.target.value; $('saveFam').disabled = !(f.name.trim() && f.ok); };
    $('ok').onchange = e => { f.ok = e.target.checked; $('saveFam').disabled = !(f.name.trim() && f.ok); };
    app.querySelectorAll('[data-k]').forEach(b => { b.onclick = () => { f[b.dataset.k] = b.dataset.v; SFX.tap(); render(); }; });
    on('saveFam', () => {
      const name = f.name.replace(/[<>{}\[\]«»"|]/g, '').trim().slice(0, 20);
      D.family = { name, gender: f.gender, age: f.age, role: f.role }; delete D.familyId; save(); ensureFamily(); S.screen = 'who'; render();
    });
  }
  app.querySelectorAll('[data-who]').forEach(b => { b.onclick = () => { S.who = b.dataset.who; S.tab = 'path'; S.summary = null; S.screen = S.who === 'child' && !D.child.level ? 'assent' : 'home'; render(); }; });
  on('snd', () => { D.sound = !D.sound; save(); render(); });
  on('reset', () => {
    S.sheet = `<div class="sheet-bg" id="sheetBg"><div class="sheet stack" role="dialog"><h2>مسح كل البيانات؟</h2><p class="muted">يُحذف التقدم والنقاط وتحدي الأسرة من هذا الجهاز. لا يمكن التراجع.</p><button class="btn bad" id="doReset">امسح</button><button class="btn ghost" id="closeSheet">إلغاء</button></div></div>`; render();
  });
  on('doReset', () => { try { localStorage.removeItem(KEY); } catch (e) { /* */ } location.reload(); });
  on('startPl', () => startLesson(buildPlacement()));
  on('switch', () => { S.screen = 'who'; render(); });
  app.querySelectorAll('[data-tab]').forEach(b => { b.onclick = () => { S.tab = b.dataset.tab; SFX.tap(); render(); }; });
  app.querySelectorAll('.stone[data-u]').forEach(b => { b.onclick = () => { if (b.disabled) return; SFX.tap(); startLesson(buildLesson(b.dataset.u, Number(b.dataset.n))); }; });
  app.querySelectorAll('[data-ref]').forEach(b => { b.onclick = async () => { await loadRefs(b.dataset.ref); S.sheet = refSheet(b.dataset.ref); render(); }; });
  on('closeSheet', () => { S.sheet = null; render(); });
  const bg = $('sheetBg'); if (bg) bg.onclick = e => { if (e.target === bg) { S.sheet = null; render(); } };
  on('famGo', () => startLesson(buildFamily()));

  if (S.screen === 'lesson') {
    const L = S.L;
    on('quit', () => {
      S.sheet = `<div class="sheet-bg" id="sheetBg"><div class="sheet stack" role="dialog"><h2>تطلع من الدرس؟</h2><p class="muted">بيضيع تقدمك في هذا الدرس.</p><button class="btn" id="stay">أكمل الدرس</button><button class="btn ghost" id="leave">اطلع</button></div></div>`; render();
    });
    on('stay', () => { S.sheet = null; render(); });
    on('leave', () => { S.sheet = null; S.screen = L.kind === 'placement' ? 'who' : 'home'; render(); });
    on('say', () => speak(T(L.items[L.i].item.q)));
    app.querySelectorAll('.opt').forEach(b => { b.onclick = () => { if (L.state !== 'ask') return; L.sel = Number(b.dataset.o); SFX.tap(); render(); }; });
    on('check', check);
    on('next', advance);
    const ta = $('ans');
    if (ta) { ta.oninput = () => { L.text = ta.value; const s = $('send'); if (s) s.disabled = L.text.trim().length < 3; }; if (L.state === 'ask') ta.focus(); }
    on('mic', () => dictate($('mic'), ta));
    on('send', () => sendOpen(false));
    on('skip', () => sendOpen(true));
  }
  on('toHome', () => { S.screen = S.L && S.L.kind === 'placement' ? 'home' : 'home'; S.tab = 'path'; render(); });
  on('toFam', () => { S.screen = 'home'; S.tab = 'family'; render(); });
  on('retry', () => startLesson(buildLesson(S.L.uid, S.L.node)));
  on('callSanad', () => openCall(S.L));
  on('callFree', () => openCall(null));
  on('demo', () => {
    S.sheet = `<div class="sheet-bg" id="sheetBg"><div class="sheet stack" role="dialog" aria-label="تجربة سريعة">
      <h2>تجربة سريعة</h2><p class="muted">سؤالان اختيار وسؤال تكتب فيه رأيك، وبعدها يسولف معك سند عن إجاباتك.</p>
      ${D.family ? '' : '<div class="field"><label for="dmName">اسمك</label><input class="input" id="dmName" maxlength="20" autocomplete="off" placeholder="مثلًا: فيصل"></div>'}
      <div class="stack" style="gap:10px">${D.family ? `<button class="btn child" data-demo="child">${T('أجرّب كـ{C}')}</button>` : '<button class="btn child" data-demo="m">أجرّب كابن</button><button class="btn child" data-demo="f">أجرّب كبنت</button>'}
        <button class="btn" data-demo="parent">أجرّب كأب</button></div>
      <p class="muted" style="font-size:13px">إجابتك المكتوبة تُرسل للذكاء الاصطناعي لتحليلها لحظيًا ولا تُحفظ.</p>
      <button class="btn ghost" id="closeSheet">إلغاء</button></div></div>`;
    render();
  });
  app.querySelectorAll('[data-demo]').forEach(b => { b.onclick = () => {
    const v = b.dataset.demo, nm = ($('dmName') && $('dmName').value.replace(/[<>{}\[\]«»"|]/g, '').trim().slice(0, 20)) || '';
    if (!D.family) D.family = { name: nm || (v === 'f' ? 'سارة' : 'فيصل'), gender: v === 'f' ? 'f' : 'm', age: '13-17', role: 'father' };
    save(); S.sheet = null; S.who = v === 'parent' ? 'parent' : 'child'; S.tab = 'path';
    startLesson(buildDemo());
  }; });

  // تحميل مسبق لسؤال وفاق التالي، كي لا ينتظر الابن النموذج داخل الدرس
  if (S.screen === 'home' && S.who === 'child' && D.child.level) {
    CHILD_UNITS.forEach((u, i) => { const n = D.child.units[u.id] || 0; if (unitOpen(D.child, i) && n >= 0 && n < 3) prefetchChallenge(u.id, Math.max(1, n === 0 ? 1 : n)); });
  }
}

// لوحة المفاتيح: ١–٤ للاختيار، Enter للتحقق/المتابعة
document.addEventListener('keydown', e => {
  if (S.screen !== 'lesson' || S.sheet) return;
  const L = S.L; if (!L) return;
  if (e.target.tagName === 'TEXTAREA') return;
  const n = Number(e.key); const e2 = L.items[L.i];
  if (L.state === 'ask' && n >= 1 && n <= (e2.order || []).length) { L.sel = e2.order[n - 1]; render(); }
  if (e.key === 'Enter') { const b = $('check') || $('next'); if (b && !b.disabled) b.click(); }
});

checkVoice().then(() => { if (S.screen === 'lesson') render(); });
// إعادة الفحص كل ١٥ ثانية حتى تجهز خدمة الاستماع
const voiceTimer = setInterval(async () => { if (voice.stt === 'ready') return clearInterval(voiceTimer); await checkVoice(); if (voice.stt === 'ready' && S.screen === 'lesson') render(); }, 15000);
render();
