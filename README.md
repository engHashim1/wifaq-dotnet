# وِفاق — ASP.NET Core (C#) + SQL Server

لعبة يومية للحوار الأسري: أسئلة تفكير على مستوى الابن، وذكاء اصطناعي يقرأ تأملاته، وشخصية «سند» تسولف معه بصوت سعودي،
مع ضوابط أخلاقيات الذكاء الاصطناعي (سدايا) على كل مخرج.
هذا المستودع هو نسخة مشروع مقرر **برمجة ٢**: الخادم كله بلغة C#، والبيانات في **قاعدة SQL Server محلية**.

> النسخة المنشورة للجمهور (Node.js) على https://wifaq-app.com — حصلت على المركز الأول في «سفراء الوسطية ٩».

<p align="center"><img src="docs/screenshots/admin-dashboard.png" width="900" alt="لوحة الإدارة"></p>

---

## المحتويات
1. [التشغيل](#التشغيل)
2. [قاعدة البيانات](#قاعدة-البيانات)
   - [المخطط (ERD)](#المخطط-erd)
   - [قرارات التصميم](#قرارات-التصميم)
   - [سلامة البيانات على مستوى القاعدة](#سلامة-البيانات-على-مستوى-القاعدة)
   - [العروض والإجراء المخزّن](#العروض-والإجراء-المخزن)
   - [الأمان](#الأمان)
   - [النسخ الاحتياطي والاستعلامات](#النسخ-الاحتياطي-والاستعلامات)
3. [لوحة الإدارة (صور)](#لوحة-الإدارة)
4. [الاختبارات](#الاختبارات)
5. [بنية الكود](#بنية-الكود)

---

## التشغيل

| المتطلب | ملاحظة |
|---|---|
| .NET SDK 9 | `dotnet --version` |
| SQL Server LocalDB | يأتي مع Visual Studio 2022 (*Data storage and processing*). للتحقق: `sqllocaldb info` |
| مفتاح OpenRouter و ElevenLabs | اختياريان. بدونهما تعمل اللعبة بردود احتياطية ثابتة وبلا صوت |

```powershell
copy .env.example src\Wifaq.Web\.env        # المفاتيح هنا فقط — الملف مستثنى من Git
dotnet run --project src\Wifaq.Web           # أو افتح Wifaq.sln واضغط F5
```

- اللعبة: http://localhost:3000
- لوحة الإدارة: http://localhost:3000/admin (من الجهاز نفسه فقط)

عند أول تشغيل تُنشأ قاعدة `WifaqDb` على `(localdb)\MSSQLLocalDB` بالترحيلات (Migrations)، وتُبذر بالمحتوى.
لملء لوحة الإدارة ببيانات **وهمية** للعرض:

```powershell
dotnet run --project src\Wifaq.Web -- --seed-demo
```

سلسلة الاتصال في `src/Wifaq.Web/appsettings.json` أو متغير البيئة `ConnectionStrings__Wifaq`.

---

## قاعدة البيانات

**12 جدولًا (+ سجل الترحيلات) · 13 مفتاحًا أجنبيًا · 26 قيد CHECK · 17 فهرسًا فريدًا · عرضان · إجراء مخزّن · دور بأقل صلاحيات**
(الأرقام كما تقرؤها صفحة `/admin/database` من فهارس النظام `sys.*` مباشرة).

المخطط كاملًا بلغة SQL: [`database/schema.sql`](database/schema.sql) — مولَّد من الترحيلات في
[`src/Wifaq.Web/Data/Migrations`](src/Wifaq.Web/Data/Migrations) (`InitialCreate` للجداول، و`DatabaseObjects` للعروض والإجراء والصلاحيات).

### المخطط (ERD)

```mermaid
erDiagram
    Units ||--o{ Questions : "يحتوي"
    Questions ||--o{ QuestionOptions : "خياراته"
    Units ||--o{ UnitScriptures : ""
    ScriptureTexts ||--o{ UnitScriptures : ""
    SafetyPrinciples ||--o{ SafetyRules : "يتبعها"
    Families ||--o{ LessonResults : "CASCADE"
    Families ||--o{ Reflections : "CASCADE"
    Families ||--o{ SanadCalls : "CASCADE"
    Families |o--o{ GuardrailEvents : "SET NULL"
    SafetyRules ||--o{ GuardrailEvents : "RESTRICT"
    Units |o--o{ LessonResults : "RESTRICT"
    Units |o--o{ Reflections : "RESTRICT"
    Questions |o--o{ Reflections : "RESTRICT"

    Families {
        int Id PK
        uniqueidentifier PublicId UK "NEWID()"
        nvarchar24 ChildName "CHECK LEN 1-24"
        varchar1 ChildGender "CHECK m|f"
        varchar5 ChildAge "CHECK 6-9|10-12|13-17|18+"
        varchar6 ParentRole "CHECK father|mother"
        datetime2 CreatedAt "SYSUTCDATETIME()"
        datetime2 LastSeenAt "CHECK >= CreatedAt"
    }
    Units {
        varchar8 Id PK
        nvarchar80 Title
        varchar6 Audience "CHECK child|parent"
        int SortOrder
    }
    Questions {
        varchar16 Id PK
        varchar8 UnitId FK
        tinyint Level "CHECK 0-3"
        varchar4 Type "CHECK tf|mc|open"
        nvarchar400 Text
        varchar8 Anchor "CHECK prayer|see"
    }
    QuestionOptions {
        int Id PK
        varchar16 QuestionId FK
        tinyint OptionIndex "UNIQUE with QuestionId"
        nvarchar300 Text
        bit IsCorrect "UNIQUE filtered: one per question"
    }
    ScriptureTexts {
        varchar16 Id PK
        varchar6 Kind "CHECK verse|hadith"
        nvarchar4000 Text
        varchar5 Grade "hadith: sahih|hasan, verse: NULL"
        varchar200 Url "CHECK https"
    }
    UnitScriptures {
        varchar8 UnitId PK,FK
        varchar16 ScriptureId PK,FK
    }
    SafetyPrinciples {
        varchar32 Id PK
        nvarchar80 NameAr
    }
    SafetyRules {
        varchar32 Id PK
        varchar32 PrincipleId FK
        nvarchar200 Description
    }
    LessonResults {
        bigint Id PK
        int FamilyId FK
        varchar8 UnitId FK
        varchar10 Kind "CHECK"
        tinyint Correct "CHECK <= Graded"
        tinyint Graded
        int Xp "CHECK 0-10000"
        tinyint LevelAfter "CHECK 0-3"
    }
    Reflections {
        bigint Id PK
        int FamilyId FK
        varchar16 QuestionId FK "NULL if generated"
        bit IsGenerated "CHECK xor QuestionId"
        tinyint Depth "CHECK 1-3"
        nvarchar32 Skill
        nvarchar40 Theme
    }
    SanadCalls {
        bigint Id PK
        int FamilyId FK
        varchar5 Phase "CHECK open|reply|close"
        varchar10 Source "CHECK"
        int LatencyMs "CHECK 0-600000"
    }
    GuardrailEvents {
        bigint Id PK
        int FamilyId FK "NULL"
        varchar32 RuleId FK
        varchar32 Endpoint
        varchar64 Field
    }
```

### قرارات التصميم

| القرار | السبب |
|---|---|
| **الصيغة الطبيعية الثالثة (3NF)** | خيارات الأسئلة في جدول مستقل `QuestionOptions` لا نصًا مفصولًا في عمود واحد. المبدأ لا يُكرَّر في سجل المخالفات، بل يُستنتج من القاعدة `SafetyRules → SafetyPrinciples` |
| **ثلاث طبقات بيانات** | المحتوى (للقراءة وقت التشغيل)، والمرجعيات (مبادئ سدايا: بيانات مرجعية داخل الترحيل نفسه `HasData`)، وبيانات الاستخدام (تُكتب أثناء اللعب) |
| **الرموز `varchar` والنصوص `nvarchar`** | الرموز الثابتة (`u0`، `child`، `sahih`) أصغر وأسرع في الفهارس. العربية في `nvarchar` |
| **أصغر نوع يكفي** | `tinyint` للمستويات والدرجات، و`bigint` لجداول الأحداث التي تكبر |
| **مفتاحان للأسرة** | `Id` داخلي للعلاقات، و`PublicId` (GUID فريد) هو الوحيد الذي يراه المتصفح، فلا يمكن تخمين أسرة أخرى بتغيير رقم |
| **الوقت من الخادم** | `SYSUTCDATETIME()` بالتوقيت العالمي كقيمة افتراضية، لا من جهاز العميل |
| **الحذف محسوب لكل علاقة** | `CASCADE` من الأسرة لبياناتها، و`SET NULL` لسجل التدقيق (يبقى بلا هوية)، و`RESTRICT` للمحتوى المستخدم |
| **البذر في معاملة واحدة** | إما أن يُضاف المحتوى كاملًا (9 وحدات، 97 سؤالًا، 225 خيارًا، 32 نصًا) أو لا شيء |
| **إصلاح ذاتي** | إن وُجد ملف `.mdf` غير مسجّل في LocalDB يُعاد ربطه (`ATTACH`) بدل الفشل أو فقدان البيانات |

### سلامة البيانات على مستوى القاعدة

الكود يتحقق من المدخلات، والقاعدة تتحقق **مرة ثانية بنفسها**. لو كتب أحد مباشرة بـ SQL متجاوزًا التطبيق، سترفض القاعدة البيانات الخاطئة:

| القاعدة | كيف تُفرض |
|---|---|
| قيم محددة فقط (الجنس، الفئة العمرية، نوع السؤال، نوع الدرس، مصدر رد سند…) | `CHECK … IN (…)` |
| لا يزيد الصحيح عن المصحح، ولا العمق عن ١–٣، ولا النقاط عن 10000 | `CHECK` بين الأعمدة والنطاقات |
| إجابة صحيحة **واحدة على الأكثر** لكل سؤال | فهرس فريد مُرشَّح `UX_QuestionOptions_OneCorrect … WHERE IsCorrect = 1` |
| الحديث صحيح أو حسن فقط، والآية بلا درجة | `CK_ScriptureTexts_Grade` مع `IS NOT NULL` صريحة* |
| روابط المصادر آمنة | `CHECK ([Url] LIKE 'https://%')` |
| التأمل إما على سؤال من البنك أو على سؤال مولَّد، لا الاثنان ولا لا شيء | `CK_Reflections_Source` |
| لا نتيجة لوحدة أو سؤال غير موجود، ولا حدث لقاعدة سدايا غير معرّفة | مفاتيح أجنبية |
| آخر نشاط لا يسبق التسجيل | `CK_Families_Dates` |

\* درس من الاختبارات: في SQL تعطي مقارنة `NULL` النتيجة `UNKNOWN`، وقيد `CHECK` **يقبل** `UNKNOWN`.
لذلك قيد الدرجة كان يقبل حديثًا بلا درجة حتى أضيف `IS NOT NULL`. كشفه اختبار `CheckConstraintsRejectInvalidValues`.

### العروض والإجراء المخزّن

```sql
-- الدقة لكل وحدة: التجميع داخل SQL Server لا في الذاكرة
CREATE OR ALTER VIEW dbo.vw_UnitAccuracy AS
SELECT u.Id AS UnitId, u.Title, u.Audience, u.SortOrder, COUNT(l.Id) AS Lessons,
       CAST(ROUND(100.0 * SUM(CAST(l.Correct AS int)) / NULLIF(SUM(CAST(l.Graded AS int)), 0), 0) AS int) AS AccuracyPercent
FROM dbo.Units AS u
LEFT JOIN dbo.LessonResults AS l ON l.UnitId = u.Id AND l.Graded > 0
GROUP BY u.Id, u.Title, u.Audience, u.SortOrder;
```

- `vw_FamilySummary`: ملخص كل أسرة (عدد الدروس، النقاط، الدقة، متوسط العمق، آخر درس) بـ `OUTER APPLY`. تستعمله صفحتا الإحصاءات والأسر.
- `usp_PurgeInactiveFamilies @Days, @Deleted OUTPUT`: **سياسة الاحتفاظ بالبيانات**. يحذف الأسر غير النشطة داخل معاملة (`XACT_ABORT`)، ويرفض المدد غير الصالحة بـ `THROW`. يُنفَّذ من زر في صفحة الأسر.

### الأمان

| الطبقة | الإجراء |
|---|---|
| **أقل الصلاحيات** | دور `wifaq_app`: قراءة الكل، وكتابة بيانات الاستخدام فقط. نتائج الدروس وسجل التدقيق **للإضافة فقط** (لا `UPDATE` ولا `DELETE`)، والمحتوى والمرجعيات لا تُعدَّل، **ولا أي صلاحية DDL**. الاختبار `AppRoleHasLeastPrivilege` يثبت الرفض بـ `EXECUTE AS USER` |
| **حقن SQL** | كل الاستعلامات عبر EF Core بمعاملات (Parameters)، والاستعلامات الخام بـ `SqlParameter`. الاختبار `SqlInjectionIsStoredAsPlainText` يرسل `x'); DROP TABLE Families;--` فيُخزَّن نصًا عاديًا |
| **الخصوصية بالتصميم** | لا يُخزَّن أي نص كتبه الابن أو قاله، ولا محادثات سند، ولا بريد ولا رقم ولا كلمة مرور. فقط أرقام وعناوين مواضيع |
| **حق الحذف** | حذف الأسرة يحذف كل بياناتها (`CASCADE`)، ويبقى سجل التدقيق بلا هوية (`SET NULL`) |
| **سجل تدقيق** | `GuardrailEvents` يسجل القاعدة والحقل فقط لكل مخرج منعته ضوابط سدايا، بلا نص |
| **الأسرار** | مفاتيح API في `.env` المستثنى من Git، وفُحص تاريخ المستودع كاملًا: لا مفاتيح |
| **التطبيق** | لوحة الإدارة من `localhost` فقط، ونماذج الحذف محمية بـ Anti-Forgery Token، وحد للطلبات لكل عنوان IP، وترويسات أمان وسياسة محتوى (CSP) |
| **سلامة التخزين** | قيود القاعدة تمنع القيم الخاطئة حتى لو تجاوز أحد التطبيق |

### النسخ الاحتياطي والاستعلامات

```powershell
# نسخة احتياطية
sqlcmd -S "(localdb)\MSSQLLocalDB" -Q "BACKUP DATABASE WifaqDb TO DISK = N'%USERPROFILE%\WifaqDb.bak' WITH INIT, CHECKSUM"
# استعادة
sqlcmd -S "(localdb)\MSSQLLocalDB" -Q "RESTORE DATABASE WifaqDb FROM DISK = N'%USERPROFILE%\WifaqDb.bak' WITH REPLACE"
```

```sql
-- أضعف وحدة لكل أسرة
SELECT f.ChildName, u.Title, CAST(100.0 * SUM(l.Correct) / SUM(l.Graded) AS int) AS AccuracyPercent
FROM dbo.LessonResults l
JOIN dbo.Families f ON f.Id = l.FamilyId
JOIN dbo.Units u ON u.Id = l.UnitId
GROUP BY f.ChildName, u.Title
ORDER BY AccuracyPercent;

-- أكثر قواعد سدايا منعًا لمخرجات النموذج
SELECT p.NameAr AS Principle, r.Id AS RuleId, COUNT(*) AS Blocked
FROM dbo.GuardrailEvents e JOIN dbo.SafetyRules r ON r.Id = e.RuleId JOIN dbo.SafetyPrinciples p ON p.Id = r.PrincipleId
GROUP BY p.NameAr, r.Id ORDER BY Blocked DESC;
```

---

## لوحة الإدارة

صفحات Razor على `/admin` (من الجهاز نفسه فقط). الصور ببيانات وهمية من `--seed-demo`.

| | |
|---|---|
| **الإحصاءات** — من العرض `vw_UnitAccuracy` | **الأسر** — من العرض `vw_FamilySummary`، مع زر سياسة الاحتفاظ |
| <img src="docs/screenshots/admin-dashboard.png" alt="الإحصاءات"> | <img src="docs/screenshots/admin-families.png" alt="الأسر"> |
| **أسرة واحدة** — دروسها وتأملاتها (بلا نص الإجابة) وحق الحذف | **وحدة** — أسئلتها وخياراتها (الصحيح بالأخضر) والنصوص الموثّقة |
| <img src="docs/screenshots/admin-family.png" alt="أسرة"> | <img src="docs/screenshots/admin-unit.png" alt="وحدة"> |
| **ضوابط سدايا** — الجداول المرجعية وسجل التدقيق | **المحتوى** — الوحدات وعدد أسئلتها ونصوصها |
| <img src="docs/screenshots/admin-safety.png" alt="ضوابط سدايا"> | <img src="docs/screenshots/admin-units.png" alt="المحتوى"> |

**قاعدة البيانات**: الجداول والقيود والفهارس والعروض وصلاحيات الدور والترحيلات، مقروءة من `sys.*` مباشرة:

<p align="center"><img src="docs/screenshots/admin-database.png" width="900" alt="قاعدة البيانات"></p>

<p align="center"><img src="docs/screenshots/game-home.png" width="300" alt="اللعبة"><br>واجهة اللعبة</p>

---

## الاختبارات

```powershell
dotnet test      # 651 اختبارًا — تحتاج LocalDB، وتنشئ قاعدة WifaqDb_Test مؤقتة وتحذفها
```

| المجموعة | العدد | ماذا تثبت |
|---|---|---|
| `DatabaseTests` | 10 | القيود ترفض القيم الخاطئة، إجابة صحيحة واحدة لكل سؤال، المفاتيح الأجنبية، الحذف المتتالي، القيم الافتراضية والفريدة، العروض، الإجراء المخزّن، **صلاحيات الدور**، **مقاومة حقن SQL**، الترحيلات مطبّقة كاملة |
| `ApiTests` | 7 | الموقع كاملًا في الذاكرة: الحماية من الأذى، الرد الديني الثابت، الحفظ في SQL Server، صفحات الإدارة |
| `GoldenTests` | 538 | كل دالة نُقلت من JavaScript تعطي **المخرج نفسه حرفيًا** في C# |
| `GuardrailTests` | 85 | ضوابط سدايا تمنع الحالات العدائية وتمرّر السليمة |
| `ServiceTests` | 11 | بنك الأسئلة، الآيات والأحاديث، المكتبة، الصوت، تنظيف المدخلات |

---

## بنية الكود

```
src/Wifaq.Web
├── Program.cs              الإعداد: حقن التبعيات، ترويسات الأمان، الترحيلات والبذر
├── Data/
│   ├── WifaqDbContext.cs   النموذج: المفاتيح والقيود والفهارس والعروض (Fluent API)
│   ├── Entities/           الكيانات
│   ├── Migrations/         InitialCreate + DatabaseObjects (عروض، إجراء، صلاحيات)
│   ├── DatabaseSetup.cs    الترحيل + إعادة الربط الذاتية
│   ├── DbSeeder.cs         بذر المحتوى في معاملة واحدة
│   └── DemoData.cs         بيانات وهمية للعرض (--seed-demo)
├── Controllers/            Game و Families و Voice و Status (واجهات API)، و Admin (صفحات Razor)
├── Core/ Ai/ Knowledge/ Safety/   منطق اللعبة والذكاء الاصطناعي والمكتبة الموثّقة وضوابط سدايا
├── Views/Admin/            صفحات لوحة الإدارة
└── wwwroot/                الواجهة (HTML + JavaScript)
database/schema.sql         المخطط كاملًا بلغة SQL (مولَّد من الترحيلات)
tests/Wifaq.Tests           xUnit
```
