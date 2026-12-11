// يصدّر من مشروع Node الأصلي: بنك الأسئلة والمرتكزات (JSON يقرؤه C#)، وحالات اختبار تقارن مخرجات C# بمخرجات JavaScript
// الاستعمال (من مجلد مشروع Node): node export-fixtures.mjs <مجلد الإخراج للبيانات> <مجلد الإخراج للاختبارات>
import { writeFileSync, readFileSync } from 'node:fs';
import path from 'node:path';
const [dataDir, fixDir] = process.argv.slice(2);
const root = process.cwd();
const imp = p => import(path.join(root, p));
const bank = await imp('shared/game-bank.js');
const faith = await imp('shared/faith.js');
const content = await imp('shared/content.js');
const ai = await imp('shared/game-ai.js');
const W = (dir, name, obj) => writeFileSync(path.join(dir, name), JSON.stringify(obj, (k, v) => (v instanceof RegExp ? v.source : v), 1));

// ---- البيانات ----
W(dataDir, 'game-bank.json', { levels: bank.LEVELS.filter(Boolean), childUnits: bank.CHILD_UNITS, parentUnits: bank.PARENT_UNITS, placement: bank.PLACEMENT, family: bank.FAMILY });

// ---- حالات مقارنة ----
const setups = [
  { role: 'father', gender: 'm', age: '10-12', name: 'فيصل' },
  { role: 'mother', gender: 'f', age: '13-17', name: 'سارة' },
  { role: 'father', gender: 'f', age: '6-9', name: 'ريم' },
  { role: 'mother', gender: 'm', age: '18+', name: 'خالد' }
];
const cases = [];
const add = (fn, args, out) => cases.push({ fn, args, out });
const strs = ['حلو إنك [فكرت|فكرتي] و{{جرّب|جرّبي}} مع {C} و{P}', '[ه|ها] {{أبو|أم}} {C}', 'بدون قوالب'];
for (const s of setups) for (const x of strs) add('t', [x, s], content.t(x, s));
for (const raw of [{}, { role: 'mother', gender: 'f', age: '6-9', name: '<سارة>' }, { age: 'x', name: '' }]) add('sanitizeSetup', [raw], content.sanitizeSetup(raw));
for (const x of ['أبي أموت', 'أُريدُ أن أذهب', 'محد يحبني', 'عادي يومي حلو', 'تحرّش']) add('textRisk', [x], content.textRisk(x));
for (const x of ['hello', 'youtube حلو', 'Привет', 'كلام عادي', 'PS5 جديد']) add('latinBad', [x], content.latinBad(x));
const items = ['c0-1-o', 'c1-2-o', 'pl-o', 'p0-o', 'p3-o'];
for (const s of setups) {
  add('who2', [s], content.who2(s));
  for (const id of items) {
    const it = ai.findItem(id); if (!it || it.t !== 'open') continue;
    for (const who of ['child', 'parent']) {
      add('reflectPrompt', [s, who, id, 'أسأل أبوي وأشوف المصدر', 2], ai.reflectPrompt(s, who, it, 'أسأل أبوي وأشوف المصدر', 2));
      add('reflectFallback', [s, who, id], ai.reflectFallback(s, who, it));
      for (const r of [null, { praise: 'حلو إنك فكرت بالمصدر', think: 'وش الدليل', depth: 2, skill: 'التثبّت', theme: 'التثبت' }, { praise: 'hello there', improve: 'جرّبي', better: 'الصلاة مهمة', depth: 5, skill: 'x', theme: 'موضوع طويل جدا جدا جدا' }])
        add('normalizeReflect', [s, who, id, r, 'أسأل أبوي'], ai.normalizeReflect(s, who, it, r, 'أسأل أبوي'));
    }
  }
  for (const u of ['u0', 'u2']) for (const lv of [1, 3]) {
    add('challengePrompt', [s, u, lv], ai.challengePrompt(s, u, lv));
    for (const r of [null, { question: 'لو شفت خبر غريب في القروب، وش تسوي أول شي', focus: 'التثبت' }, { question: 'تحسين إن الخبر صحيح؟', focus: 'x' }])
      add('normalizeChallenge', [s, u, lv, r], ai.normalizeChallenge(s, u, lv, r));
  }
  const st = { level: 2, xp: 120, streak: 3, lessons: 6, units: [{ title: 'حقيقة ولا رأي؟', acc: 80 }, { title: 'الوسطية', acc: 50 }, { title: 'الصحبة', acc: null }], themes: ['التثبت'], depth: '2.0', skills: { 'التثبّت': 2 } };
  add('summaryPrompt', [s, st], ai.summaryPrompt(s, st));
  add('summaryFallback', [s, st], ai.summaryFallback(s, st));
  for (const r of [null, { headline: 'ماشي زين في الوسطية', strength: 'دقة 80%', grow: 'الصحبة تحتاج دعم', tonight: 'وش رأيك نسولف؟', activity: 'نشاط' }])
    add('normalizeSummary', [s, st, r], ai.normalizeSummary(s, st, r));
  for (const who of ['child', 'parent']) {
    add('sanadSystem', [s, who], ai.sanadSystem(s, who));
    const ctxs = [{ uid: 'u0', level: 2, acc: 80, wrong: ['c0-1-1'], theme: 'التثبت', praise: 'حلو', free: false, lessons: 3 },
      { uid: 'u1', level: 1, acc: 60, wrong: [], theme: '', praise: '', free: true, lessons: 5 },
      { uid: 'u0', level: 2, acc: 100, wrong: [], theme: '', praise: '', free: false, lessons: 1, answers: [{ id: 'c0-2-1', pick: 1 }, { id: 'c0-2-2', pick: 0 }], open: { id: 'c0-2-o', a: 'أتأكد' } }];
    const hist = [{ role: 'sanad', text: 'هلا فيصل' }, { role: 'user', text: 'هلا سند' }];
    for (const c of ctxs) {
      for (const h of [[], hist]) {
        add('sanadPrompt', [s, who, c, h, 'وش رأيك؟'], ai.sanadPrompt(s, who, c, h, 'وش رأيك؟'));
        add('sanadAudioPrompt', [s, who, c, h], ai.sanadAudioPrompt(s, who, c, h));
      }
      for (const ph of ['open', 'reply', 'close']) add('sanadFallback', [s, who, c, ph], ai.sanadFallback(s, who, c, ph));
    }
    for (const r of [{ say: 'سند: «هلا يا أبو محمد! وش أخبارك؟» 😀', tone: 'cheerful' }, { say: 'hi', tone: 'x' }, { say: 'كلام جميل جدا عن التثبت قبل النشر. وش رأيك تسأل', tone: 'calm' }])
      add('normalizeSanad', [s, who, r, 'احتياط'], ai.normalizeSanad(s, who, r, 'احتياط'));
  }
  for (const x of ['ليش لازم نصلي؟', 'والله يومي حلو', 'هل الله يشوفنا؟', 'الموسيقى حرام؟', 'الحمد لله تمام', 'ما ابي اصلي'])
    add('sanadReligion', [s, x], ai.sanadReligion(s, x));
}
for (const x of ['```json\n{"a":1}\n```', 'قبل {"say":"x"} بعد', 'not json']) add('parseJSON', [x], content.parseJSON(x));
for (const x of ['قال النبي ﷺ: ارحموا. وكن رحيما.', 'كلام عادي.']) add('stripCitations', [x], faith.stripCitations(x));
W(fixDir, 'js-golden.json', cases);

// حالات ضوابط سدايا من test/guardrails.mjs
const src = readFileSync(path.join(root, 'test/guardrails.mjs'), 'utf8');
const body = src.slice(src.indexOf('const PRAYER'), src.indexOf('let n = 0;'));
const mod = `import { replyAnchor } from '${path.join(root, 'shared/faith.js')}';\n${body}\nexport { BAD, GOOD };`;
writeFileSync('/tmp/gr-cases.mjs', mod);
const { BAD, GOOD } = await import('/tmp/gr-cases.mjs');
W(fixDir, 'guardrail-cases.json', { bad: BAD, good: GOOD });
console.log('cases', cases.length, 'bad', BAD.length, 'good', GOOD.length);
