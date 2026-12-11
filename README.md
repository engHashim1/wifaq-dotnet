# وِفاق — نسخة ASP.NET Core (C#) مع قاعدة بيانات SQL Server

لعبة يومية للحوار الأسري: أسئلة تفكير على مستوى الابن، وذكاء اصطناعي يقرأ تأملاته، وشخصية «سند» تسولف معه بصوت سعودي —
مع ضوابط أخلاقيات الذكاء الاصطناعي (سدايا) على كل مخرج. هذه نسخة مشروع مقرر **برمجة ٢** محوّلة من نسخة Node.js، وتعمل **محليًا** على الجهاز.

## المتطلبات

| الأداة | ملاحظة |
|---|---|
| .NET SDK 9 | `dotnet --version` |
| SQL Server LocalDB | يأتي مع Visual Studio (حزمة *Data storage and processing*). للتحقق: `sqllocaldb info` |
| مفتاح OpenRouter (اختياري) | بدونه تعمل اللعبة بردود احتياطية ثابتة |
| مفتاح ElevenLabs (اختياري) | لصوت سند؛ بدونه يُستخدم نطق المتصفح |

## التشغيل

```powershell
copy .env.example src\Wifaq.Web\.env     # ثم ضع المفاتيح فيه (لا يُرفع إلى GitHub)
dotnet run --project src\Wifaq.Web
```

ثم افتح:
- اللعبة: http://localhost:3000
- لوحة الإدارة: http://localhost:3000/admin (من الجهاز نفسه فقط)

عند أول تشغيل تُنشأ قاعدة البيانات `WifaqDb` على `(localdb)\MSSQLLocalDB` تلقائيًا، وتُبذر بالوحدات والأسئلة والآيات والأحاديث.
لتغيير الخادم: `src/Wifaq.Web/appsettings.json` أو متغير البيئة `ConnectionStrings__Wifaq`.
مخطط القاعدة كاملًا بلغة SQL في `database/schema.sql`، والترحيلات في `src/Wifaq.Web/Data/Migrations`.

أو من Visual Studio: افتح `Wifaq.sln` واضغط F5.

## الاختبارات

```powershell
dotnet test
```

| مجموعة | ماذا تثبت |
|---|---|
| `GoldenTests` (538 حالة) | كل دالة نُقلت من JavaScript تعطي **المخرج نفسه حرفيًا** في C# (الطلبات، الردود الاحتياطية، بوابات الجودة، سند) |
| `GuardrailTests` (79 حالة) | ضوابط سدايا تمنع الحالات العدائية وتمرّر السليمة (نفس حالات المشروع الأصلي) |
| `ServiceTests` | بنك الأسئلة، الآيات والأحاديث، المكتبة، الصوت، تنظيف المدخلات |
| `ApiTests` | الموقع كاملًا في الذاكرة + قاعدة اختبار منفصلة `WifaqDb_Test` (تُحذف بعد الاختبار) |

المخرجات المتوقعة في `tests/Wifaq.Tests/Fixtures` صُدّرت من نسخة Node.js بالأداة `tools/export-fixtures.mjs`.

## البنية

```
src/Wifaq.Web
├── Program.cs                 الإعداد: الخدمات (DI)، ترويسات الأمان، قاعدة البيانات
├── Core/                      النموذج والقواعد: Setup، GameBank، ContentRules، Faith، Js (محاكاة سلوك JavaScript)
├── Ai/                        GameAi (الطلبات وبوابات الجودة وسند)، LlmClient (OpenRouter)، VoiceService (ElevenLabs)
├── Knowledge/                 KnowledgeBase (RAG)، RagPrompt، UnitRefs (آيات وأحاديث الوحدات)، Scripture
├── Safety/                    Guardrails (ضوابط سدايا)، Guard
├── Data/                      WifaqDbContext، Entities، DbSeeder، Seed/ (بنك الأسئلة)، Kb/ (المكتبة الموثّقة)
├── Controllers/               Game، Families، Voice، Status (واجهات API)، Admin (صفحات Razor)
├── Views/                     صفحات لوحة الإدارة
└── wwwroot/                   الواجهة (HTML + JavaScript) كما هي، مع ربطها بقاعدة البيانات
```

## قاعدة البيانات

```mermaid
erDiagram
    Families ||--o{ LessonResults : "دروس"
    Families ||--o{ Reflections : "تأملات"
    Families ||--o{ SanadCalls : "مكالمات"
    Families |o--o{ GuardrailEvents : "مخالفات"
    Units ||--o{ Questions : "أسئلة"
    Units ||--o{ UnitScriptures : ""
    ScriptureTexts ||--o{ UnitScriptures : ""
    Units |o--o{ LessonResults : ""
```

| الجدول | المحتوى |
|---|---|
| `Families` | الأسرة: اسم الابن، جنسه، عمره، الأب/الأم (بلا بريد ولا رقم ولا كلمة مرور) |
| `Units`, `Questions` | بنك الأسئلة (٨ وحدات، ٩٦ سؤالًا) |
| `ScriptureTexts`, `UnitScriptures` | آيات بنصها من المصحف وأحاديث صحيحة/حسنة من HadeethEnc، وربطها بالوحدات (متعدد-لمتعدد) |
| `LessonResults` | نتيجة كل درس: الصحيح من المصحح، النقاط، المستوى بعده |
| `Reflections` | قراءة الذكاء الاصطناعي للتأمل: العمق والمهارة والموضوع — **نص الإجابة لا يُحفظ** |
| `SanadCalls` | مصدر رد سند وزمنه — **نص المحادثة لا يُحفظ** |
| `GuardrailEvents` | المبدأ والقاعدة والحقل لكل مخرج منعته ضوابط سدايا — **لا نص** |

قيود `CHECK` على القيم المسموحة، وحذف متتالٍ (Cascade) عند حذف الأسرة (حق الحذف من لوحة الإدارة).

## ما تغيّر عن نسخة Node.js

- الخادم كله C# (ASP.NET Core 9)، والواجهة كما هي (JavaScript في المتصفح).
- قاعدة بيانات SQL Server محلية بدل التخزين في المتصفح فقط، ولوحة إدارة Razor.
- مزوّد النموذج OpenRouter فقط (أُزيل Ollama/Gemini/Anthropic غير المستخدمة).
- المكتبة: الأحاديث المنقّحة ومبادئ سدايا والمصحف فقط (نصوص الكتب الممسوحة لم تكن تُعرض للمستخدم فأُزيلت).
- إصلاح: سؤال التأمل المولّد صار يمر فعلًا بضوابط سدايا (كان المفتاح المفحوص في الأصل غير موجود).
- أُزيل عدّاد Cloudflare (خاص بالموقع المنشور).

النسخة المنشورة (Node.js) على https://wifaq-app.com لم تُمس.
