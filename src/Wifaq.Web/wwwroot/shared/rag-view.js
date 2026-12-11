// عرض استشهادات المكتبة في الواجهة (الاستبيان واللعبة). النص يأتي من الخادم حرفيًا من المكتبة الموثّقة.
export const GENERAL_LABEL = 'نصيحة عامة — لا تستند إلى مصدر من المكتبة';
const GRADE = { sahih: 'صحيح', hasan: 'حسن' };
const KIND = { verse: 'آية', hadith: 'حديث', story: 'قصة', guidance: 'من الكتاب' };
const AR = n => String(n).replace(/\d/g, d => '٠١٢٣٤٥٦٧٨٩'[d]);
const SHORT = 260;

const link = (c, esc) => (c.url ? `<a class="rag-link" href="${esc(c.url)}" target="_blank" rel="noopener">افتح المصدر ↗</a>` : '');
const where = (c, esc) => [c.book, c.chapter, c.attribution, c.page ? 'ص ' + AR(c.page) : ''].filter(Boolean).map(esc).join(' · ');

// rg: { grounded, citations:[{text, book, page, kind, grade, url}], sources:[{book, chapter, page, kind, url}] }
// أو null (المكتبة متوقفة ← لا شيء)
export function ragHtml(rg, esc) {
  if (!rg) return '';
  const cites = rg.citations || [], srcs = rg.sources || [];
  if (!cites.length && !srcs.length) return `<p class="rag-note">${GENERAL_LABEL}</p>`;
  const quoted = cites.map(c => {
    const grade = GRADE[c.grade] ? `<span class="tag ok">${GRADE[c.grade]}</span>` : '';
    const text = c.text.length > SHORT
      ? `<details><summary><blockquote>${esc(c.text.slice(0, SHORT))}…</blockquote></summary><blockquote>${esc(c.text)}</blockquote></details>`
      : `<blockquote>${esc(c.text)}</blockquote>`;
    return `<figure class="ref rag-ref">${text}<figcaption>${esc(KIND[c.kind] || '')} · ${where(c, esc)} ${grade} ${link(c, esc)}</figcaption></figure>`;
  });
  // بالمعنى: النص لم يجتز التحقق للاقتباس الحرفي، فيُعرض موضعه ورابطه فقط
  const refs = srcs.map(c => `<figure class="ref rag-ref rag-src"><figcaption><b>مستند إلى ${esc(KIND[c.kind] === 'من الكتاب' ? 'كتاب' : (KIND[c.kind] || 'كتاب'))}:</b> ${where(c, esc)} ${link(c, esc)}</figcaption></figure>`);
  return `<div class="rag">${quoted.join('')}${refs.join('')}</div>`;
}

// نص الاستشهاد للقراءة بالصوت (سند) — للمقاطع الموثّقة حرفيًا فقط
export const ragSpeech = rg => (rg && rg.citations && rg.citations[0] ? rg.citations[0].text.slice(0, 300) : '');
