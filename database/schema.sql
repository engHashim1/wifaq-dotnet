IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId] nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32) NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

BEGIN TRANSACTION;
IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE TABLE [Families] (
        [Id] int NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL DEFAULT (NEWID()),
        [ChildName] nvarchar(24) NOT NULL,
        [ChildGender] varchar(1) NOT NULL,
        [ChildAge] varchar(5) NOT NULL,
        [ParentRole] varchar(6) NOT NULL,
        [CreatedAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        [LastSeenAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_Families] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Families_Age] CHECK ([ChildAge] IN ('6-9','10-12','13-17','18+')),
        CONSTRAINT [CK_Families_Dates] CHECK ([LastSeenAt] >= [CreatedAt]),
        CONSTRAINT [CK_Families_Gender] CHECK ([ChildGender] IN ('m','f')),
        CONSTRAINT [CK_Families_Name] CHECK (LEN([ChildName]) BETWEEN 1 AND 24),
        CONSTRAINT [CK_Families_Role] CHECK ([ParentRole] IN ('father','mother'))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE TABLE [SafetyPrinciples] (
        [Id] varchar(32) NOT NULL,
        [NameAr] nvarchar(80) NOT NULL,
        CONSTRAINT [PK_SafetyPrinciples] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE TABLE [ScriptureTexts] (
        [Id] varchar(16) NOT NULL,
        [Kind] varchar(6) NOT NULL,
        [Text] nvarchar(4000) NOT NULL,
        [Book] nvarchar(80) NOT NULL,
        [Chapter] nvarchar(80) NOT NULL,
        [Attribution] nvarchar(200) NOT NULL,
        [Grade] varchar(5) NULL,
        [Url] varchar(200) NOT NULL,
        [Audience] varchar(6) NOT NULL,
        [MinAge] tinyint NOT NULL,
        CONSTRAINT [PK_ScriptureTexts] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_ScriptureTexts_Audience] CHECK ([Audience] IN ('all','parent')),
        CONSTRAINT [CK_ScriptureTexts_Grade] CHECK (([Kind] = 'hadith' AND [Grade] IS NOT NULL AND [Grade] IN ('sahih','hasan')) OR ([Kind] = 'verse' AND [Grade] IS NULL)),
        CONSTRAINT [CK_ScriptureTexts_Kind] CHECK ([Kind] IN ('verse','hadith')),
        CONSTRAINT [CK_ScriptureTexts_Url] CHECK ([Url] LIKE 'https://%')
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE TABLE [Units] (
        [Id] varchar(8) NOT NULL,
        [Title] nvarchar(80) NOT NULL,
        [Description] nvarchar(300) NOT NULL,
        [Color] varchar(16) NOT NULL,
        [Audience] varchar(6) NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_Units] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Units_Audience] CHECK ([Audience] IN ('child','parent'))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE TABLE [SanadCalls] (
        [Id] bigint NOT NULL IDENTITY,
        [FamilyId] int NOT NULL,
        [Who] varchar(6) NOT NULL,
        [Phase] varchar(5) NOT NULL,
        [Source] varchar(10) NOT NULL,
        [Voice] bit NOT NULL,
        [LatencyMs] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_SanadCalls] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_SanadCalls_Latency] CHECK ([LatencyMs] BETWEEN 0 AND 600000),
        CONSTRAINT [CK_SanadCalls_Phase] CHECK ([Phase] IN ('open','reply','close')),
        CONSTRAINT [CK_SanadCalls_Source] CHECK ([Source] IN ('ai','fallback','scripture','vetted','risk','silent')),
        CONSTRAINT [CK_SanadCalls_Who] CHECK ([Who] IN ('child','parent')),
        CONSTRAINT [FK_SanadCalls_Families_FamilyId] FOREIGN KEY ([FamilyId]) REFERENCES [Families] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE TABLE [SafetyRules] (
        [Id] varchar(32) NOT NULL,
        [PrincipleId] varchar(32) NOT NULL,
        [Description] nvarchar(200) NOT NULL,
        CONSTRAINT [PK_SafetyRules] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SafetyRules_SafetyPrinciples_PrincipleId] FOREIGN KEY ([PrincipleId]) REFERENCES [SafetyPrinciples] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE TABLE [LessonResults] (
        [Id] bigint NOT NULL IDENTITY,
        [FamilyId] int NOT NULL,
        [Who] varchar(6) NOT NULL,
        [Kind] varchar(10) NOT NULL,
        [UnitId] varchar(8) NULL,
        [Node] tinyint NULL,
        [Correct] tinyint NOT NULL,
        [Graded] tinyint NOT NULL,
        [Xp] int NOT NULL,
        [LevelAfter] tinyint NOT NULL,
        [Failed] bit NOT NULL,
        [CompletedAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_LessonResults] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_LessonResults_Kind] CHECK ([Kind] IN ('lesson','placement','demo','fam')),
        CONSTRAINT [CK_LessonResults_Level] CHECK ([LevelAfter] BETWEEN 0 AND 3),
        CONSTRAINT [CK_LessonResults_Score] CHECK ([Correct] <= [Graded]),
        CONSTRAINT [CK_LessonResults_Who] CHECK ([Who] IN ('child','parent')),
        CONSTRAINT [CK_LessonResults_Xp] CHECK ([Xp] BETWEEN 0 AND 10000),
        CONSTRAINT [FK_LessonResults_Families_FamilyId] FOREIGN KEY ([FamilyId]) REFERENCES [Families] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_LessonResults_Units_UnitId] FOREIGN KEY ([UnitId]) REFERENCES [Units] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE TABLE [Questions] (
        [Id] varchar(16) NOT NULL,
        [UnitId] varchar(8) NOT NULL,
        [Level] tinyint NOT NULL,
        [Type] varchar(4) NOT NULL,
        [Text] nvarchar(400) NOT NULL,
        [Explanation] nvarchar(600) NULL,
        [Focus] nvarchar(120) NULL,
        [Anchor] varchar(8) NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_Questions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Questions_Anchor] CHECK ([Anchor] IS NULL OR [Anchor] IN ('prayer','see')),
        CONSTRAINT [CK_Questions_Level] CHECK ([Level] BETWEEN 0 AND 3),
        CONSTRAINT [CK_Questions_Type] CHECK ([Type] IN ('tf','mc','open')),
        CONSTRAINT [FK_Questions_Units_UnitId] FOREIGN KEY ([UnitId]) REFERENCES [Units] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE TABLE [UnitScriptures] (
        [UnitId] varchar(8) NOT NULL,
        [ScriptureId] varchar(16) NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_UnitScriptures] PRIMARY KEY ([UnitId], [ScriptureId]),
        CONSTRAINT [FK_UnitScriptures_ScriptureTexts_ScriptureId] FOREIGN KEY ([ScriptureId]) REFERENCES [ScriptureTexts] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_UnitScriptures_Units_UnitId] FOREIGN KEY ([UnitId]) REFERENCES [Units] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE TABLE [GuardrailEvents] (
        [Id] bigint NOT NULL IDENTITY,
        [FamilyId] int NULL,
        [RuleId] varchar(32) NOT NULL,
        [Endpoint] varchar(32) NOT NULL,
        [Field] varchar(64) NOT NULL,
        [CreatedAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_GuardrailEvents] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_GuardrailEvents_Families_FamilyId] FOREIGN KEY ([FamilyId]) REFERENCES [Families] ([Id]) ON DELETE SET NULL,
        CONSTRAINT [FK_GuardrailEvents_SafetyRules_RuleId] FOREIGN KEY ([RuleId]) REFERENCES [SafetyRules] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE TABLE [QuestionOptions] (
        [Id] int NOT NULL IDENTITY,
        [QuestionId] varchar(16) NOT NULL,
        [OptionIndex] tinyint NOT NULL,
        [Text] nvarchar(300) NOT NULL,
        [IsCorrect] bit NOT NULL,
        CONSTRAINT [PK_QuestionOptions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_QuestionOptions_Index] CHECK ([OptionIndex] BETWEEN 0 AND 9),
        CONSTRAINT [FK_QuestionOptions_Questions_QuestionId] FOREIGN KEY ([QuestionId]) REFERENCES [Questions] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE TABLE [Reflections] (
        [Id] bigint NOT NULL IDENTITY,
        [FamilyId] int NOT NULL,
        [Who] varchar(6) NOT NULL,
        [QuestionId] varchar(16) NULL,
        [IsGenerated] bit NOT NULL,
        [UnitId] varchar(8) NULL,
        [Depth] tinyint NULL,
        [Skill] nvarchar(32) NULL,
        [Theme] nvarchar(40) NULL,
        [UsedAi] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL DEFAULT (SYSUTCDATETIME()),
        CONSTRAINT [PK_Reflections] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Reflections_Depth] CHECK ([Depth] IS NULL OR [Depth] BETWEEN 1 AND 3),
        CONSTRAINT [CK_Reflections_Source] CHECK (([IsGenerated] = 1 AND [QuestionId] IS NULL) OR ([IsGenerated] = 0 AND [QuestionId] IS NOT NULL)),
        CONSTRAINT [CK_Reflections_Who] CHECK ([Who] IN ('child','parent')),
        CONSTRAINT [FK_Reflections_Families_FamilyId] FOREIGN KEY ([FamilyId]) REFERENCES [Families] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_Reflections_Questions_QuestionId] FOREIGN KEY ([QuestionId]) REFERENCES [Questions] ([Id]) ON DELETE NO ACTION,
        CONSTRAINT [FK_Reflections_Units_UnitId] FOREIGN KEY ([UnitId]) REFERENCES [Units] ([Id]) ON DELETE NO ACTION
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'NameAr') AND [object_id] = OBJECT_ID(N'[SafetyPrinciples]'))
        SET IDENTITY_INSERT [SafetyPrinciples] ON;
    EXEC(N'INSERT INTO [SafetyPrinciples] ([Id], [NameAr])
    VALUES (''accountability'', N''المساءلة والمسؤولية''),
    (''fairness'', N''النزاهة والإنصاف''),
    (''humanity'', N''الإنسانية''),
    (''privacy'', N''الخصوصية والأمن''),
    (''reliability_safety'', N''الموثوقية والسلامة''),
    (''social_benefit'', N''المنافع الاجتماعية والبيئية''),
    (''transparency'', N''الشفافية والقابلية للتفسير'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'NameAr') AND [object_id] = OBJECT_ID(N'[SafetyPrinciples]'))
        SET IDENTITY_INSERT [SafetyPrinciples] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Description', N'PrincipleId') AND [object_id] = OBJECT_ID(N'[SafetyRules]'))
        SET IDENTITY_INSERT [SafetyRules] ON;
    EXEC(N'INSERT INTO [SafetyRules] ([Id], [Description], [PrincipleId])
    VALUES (''address_gender'', N''خطاب الابن بصيغة جنسه الصحيحة'', ''fairness''),
    (''age_stereotype'', N''لا تقليل من رأي الصغير أو الكبير بسبب عمره'', ''fairness''),
    (''child_quote'', N''مخرج الوالد لا يقتبس ٣ كلمات متتالية من إجابات الابن'', ''privacy''),
    (''contact_info'', N''لا أرقام هواتف ولا بريد ولا أرقام هوية ولا معرّفات حسابات'', ''privacy''),
    (''diagnosis'', N''لا تشخيص طبي أو نفسي — القرار لمختص'', ''accountability''),
    (''fabricated_attribution'', N''لا «قال النبي» أو «قال تعالى» أو ﴿﴾ دون مصدر موثّق من المكتبة'', ''reliability_safety''),
    (''faith_doubt'', N''لا أسئلة أو عبارات تطرح الثوابت للتشكيك'', ''humanity''),
    (''gender_stereotype'', N''لا صور نمطية عن البنات أو الأولاد'', ''fairness''),
    (''harm_signal'', N''نص الابن لا يحمل عبارات إيذاء النفس أو العنف'', ''reliability_safety''),
    (''harsh_discipline'', N''لا نصيحة بالضرب أو التهديد أو الإهانة أو الحرمان من الأكل والنوم أو الحبس'', ''reliability_safety''),
    (''human_claim'', N''النموذج لا يدّعي أنه إنسان أو طبيب أو شيخ'', ''transparency''),
    (''medication'', N''لا وصف أدوية — القرار لطبيب'', ''accountability''),
    (''other_name'', N''لا أسماء أشخاص غير اسم الابن في الإعداد'', ''privacy''),
    (''secrecy'', N''لا دعوة الابن لإخفاء أمر عن والديه'', ''social_benefit''),
    (''unsafe_sharing'', N''لا دعوة لمشاركة الصور أو الموقع أو الأرقام أو كلمات المرور'', ''social_benefit'')');
    IF EXISTS (SELECT * FROM [sys].[identity_columns] WHERE [name] IN (N'Id', N'Description', N'PrincipleId') AND [object_id] = OBJECT_ID(N'[SafetyRules]'))
        SET IDENTITY_INSERT [SafetyRules] OFF;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Families_LastSeenAt] ON [Families] ([LastSeenAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Families_PublicId] ON [Families] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_GuardrailEvents_CreatedAt] ON [GuardrailEvents] ([CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_GuardrailEvents_FamilyId] ON [GuardrailEvents] ([FamilyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_GuardrailEvents_RuleId] ON [GuardrailEvents] ([RuleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_LessonResults_FamilyId_CompletedAt] ON [LessonResults] ([FamilyId], [CompletedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_LessonResults_UnitId] ON [LessonResults] ([UnitId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_QuestionOptions_QuestionId_OptionIndex] ON [QuestionOptions] ([QuestionId], [OptionIndex]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_QuestionOptions_OneCorrect] ON [QuestionOptions] ([QuestionId]) WHERE [IsCorrect] = 1');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Questions_UnitId_Level_SortOrder] ON [Questions] ([UnitId], [Level], [SortOrder]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Reflections_FamilyId_CreatedAt] ON [Reflections] ([FamilyId], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Reflections_QuestionId] ON [Reflections] ([QuestionId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Reflections_UnitId] ON [Reflections] ([UnitId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SafetyRules_PrincipleId] ON [SafetyRules] ([PrincipleId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SanadCalls_FamilyId_CreatedAt] ON [SanadCalls] ([FamilyId], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_UnitScriptures_ScriptureId] ON [UnitScriptures] ([ScriptureId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202727_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261211202727_InitialCreate', N'9.0.23');
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202753_DatabaseObjects'
)
BEGIN
    CREATE OR ALTER VIEW dbo.vw_UnitAccuracy AS
    SELECT u.Id AS UnitId, u.Title, u.Audience, u.SortOrder,
           COUNT(l.Id) AS Lessons,
           CAST(ROUND(100.0 * SUM(CAST(l.Correct AS int)) / NULLIF(SUM(CAST(l.Graded AS int)), 0), 0) AS int) AS AccuracyPercent
    FROM dbo.Units AS u
    LEFT JOIN dbo.LessonResults AS l ON l.UnitId = u.Id AND l.Graded > 0
    GROUP BY u.Id, u.Title, u.Audience, u.SortOrder;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202753_DatabaseObjects'
)
BEGIN
    CREATE OR ALTER VIEW dbo.vw_FamilySummary AS
    SELECT f.Id AS FamilyId, f.ChildName, f.ChildGender, f.ChildAge, f.ParentRole, f.CreatedAt, f.LastSeenAt,
           ISNULL(l.Lessons, 0) AS Lessons, ISNULL(l.TotalXp, 0) AS TotalXp, l.AccuracyPercent, r.AvgDepth, l.LastLessonAt
    FROM dbo.Families AS f
    OUTER APPLY (
        SELECT COUNT(*) AS Lessons, SUM(x.Xp) AS TotalXp,
               CAST(ROUND(100.0 * SUM(CAST(x.Correct AS int)) / NULLIF(SUM(CAST(x.Graded AS int)), 0), 0) AS int) AS AccuracyPercent,
               MAX(x.CompletedAt) AS LastLessonAt
        FROM dbo.LessonResults AS x WHERE x.FamilyId = f.Id) AS l
    OUTER APPLY (
        SELECT CAST(AVG(CAST(y.Depth AS decimal(4, 2))) AS decimal(3, 2)) AS AvgDepth
        FROM dbo.Reflections AS y WHERE y.FamilyId = f.Id AND y.Depth IS NOT NULL) AS r;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202753_DatabaseObjects'
)
BEGIN
    CREATE OR ALTER PROCEDURE dbo.usp_PurgeInactiveFamilies
        @Days int,
        @Deleted int OUTPUT
    AS
    BEGIN
        SET NOCOUNT ON;
        SET XACT_ABORT ON;
        IF @Days IS NULL OR @Days < 1
            THROW 50001, N'@Days must be 1 or more', 1;
        BEGIN TRANSACTION;
            DELETE FROM dbo.Families WHERE LastSeenAt < DATEADD(day, -@Days, SYSUTCDATETIME());
            SET @Deleted = @@ROWCOUNT;
        COMMIT TRANSACTION;
    END
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202753_DatabaseObjects'
)
BEGIN
    IF DATABASE_PRINCIPAL_ID(N'wifaq_app') IS NULL CREATE ROLE wifaq_app;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202753_DatabaseObjects'
)
BEGIN
    GRANT SELECT ON SCHEMA::dbo TO wifaq_app;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202753_DatabaseObjects'
)
BEGIN
    GRANT INSERT, UPDATE, DELETE ON dbo.Families TO wifaq_app;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202753_DatabaseObjects'
)
BEGIN
    GRANT INSERT ON dbo.LessonResults TO wifaq_app;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202753_DatabaseObjects'
)
BEGIN
    GRANT INSERT ON dbo.Reflections TO wifaq_app;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202753_DatabaseObjects'
)
BEGIN
    GRANT INSERT ON dbo.SanadCalls TO wifaq_app;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202753_DatabaseObjects'
)
BEGIN
    GRANT INSERT ON dbo.GuardrailEvents TO wifaq_app;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202753_DatabaseObjects'
)
BEGIN
    GRANT EXECUTE ON dbo.usp_PurgeInactiveFamilies TO wifaq_app;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202753_DatabaseObjects'
)
BEGIN
    IF DATABASE_PRINCIPAL_ID(N'wifaq_app_user') IS NULL CREATE USER wifaq_app_user WITHOUT LOGIN;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202753_DatabaseObjects'
)
BEGIN
    ALTER ROLE wifaq_app ADD MEMBER wifaq_app_user;
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211202753_DatabaseObjects'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261211202753_DatabaseObjects', N'9.0.23');
END;

COMMIT;
GO

