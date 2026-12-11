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
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    CREATE TABLE [Families] (
        [Id] int NOT NULL IDENTITY,
        [PublicId] uniqueidentifier NOT NULL,
        [ChildName] nvarchar(24) NOT NULL,
        [ChildGender] nvarchar(1) NOT NULL,
        [ChildAge] nvarchar(8) NOT NULL,
        [ParentRole] nvarchar(8) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        [LastSeenAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Families] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Family_Gender] CHECK ([ChildGender] IN ('m','f')),
        CONSTRAINT [CK_Family_Role] CHECK ([ParentRole] IN ('father','mother'))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    CREATE TABLE [ScriptureTexts] (
        [Id] nvarchar(16) NOT NULL,
        [Kind] nvarchar(8) NOT NULL,
        [Text] nvarchar(max) NOT NULL,
        [Book] nvarchar(80) NOT NULL,
        [Chapter] nvarchar(80) NOT NULL,
        [Attribution] nvarchar(200) NOT NULL,
        [Grade] nvarchar(8) NULL,
        [Url] nvarchar(200) NOT NULL,
        [Audience] nvarchar(8) NOT NULL,
        [MinAge] int NOT NULL,
        CONSTRAINT [PK_ScriptureTexts] PRIMARY KEY ([Id])
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    CREATE TABLE [Units] (
        [Id] nvarchar(8) NOT NULL,
        [Title] nvarchar(80) NOT NULL,
        [Description] nvarchar(300) NOT NULL,
        [Color] nvarchar(16) NOT NULL,
        [Audience] nvarchar(8) NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_Units] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Unit_Audience] CHECK ([Audience] IN ('child','parent'))
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    CREATE TABLE [GuardrailEvents] (
        [Id] int NOT NULL IDENTITY,
        [FamilyId] int NULL,
        [Endpoint] nvarchar(32) NOT NULL,
        [PrincipleId] nvarchar(32) NOT NULL,
        [Rule] nvarchar(32) NOT NULL,
        [Field] nvarchar(64) NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_GuardrailEvents] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_GuardrailEvents_Families_FamilyId] FOREIGN KEY ([FamilyId]) REFERENCES [Families] ([Id]) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    CREATE TABLE [Reflections] (
        [Id] int NOT NULL IDENTITY,
        [FamilyId] int NOT NULL,
        [Who] nvarchar(8) NOT NULL,
        [QuestionId] nvarchar(16) NOT NULL,
        [UnitId] nvarchar(8) NULL,
        [Depth] int NULL,
        [Skill] nvarchar(32) NULL,
        [Theme] nvarchar(40) NULL,
        [UsedAi] bit NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_Reflections] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Reflection_Depth] CHECK ([Depth] IS NULL OR [Depth] BETWEEN 1 AND 3),
        CONSTRAINT [FK_Reflections_Families_FamilyId] FOREIGN KEY ([FamilyId]) REFERENCES [Families] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    CREATE TABLE [SanadCalls] (
        [Id] int NOT NULL IDENTITY,
        [FamilyId] int NOT NULL,
        [Who] nvarchar(8) NOT NULL,
        [Phase] nvarchar(8) NOT NULL,
        [Source] nvarchar(12) NOT NULL,
        [Voice] bit NOT NULL,
        [LatencyMs] int NOT NULL,
        [CreatedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_SanadCalls] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_SanadCalls_Families_FamilyId] FOREIGN KEY ([FamilyId]) REFERENCES [Families] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    CREATE TABLE [LessonResults] (
        [Id] int NOT NULL IDENTITY,
        [FamilyId] int NOT NULL,
        [Who] nvarchar(8) NOT NULL,
        [Kind] nvarchar(12) NOT NULL,
        [UnitId] nvarchar(8) NULL,
        [Node] int NULL,
        [Correct] int NOT NULL,
        [Graded] int NOT NULL,
        [Xp] int NOT NULL,
        [LevelAfter] int NOT NULL,
        [Failed] bit NOT NULL,
        [CompletedAt] datetime2 NOT NULL,
        CONSTRAINT [PK_LessonResults] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Lesson_Score] CHECK ([Correct] >= 0 AND [Graded] >= 0 AND [Correct] <= [Graded]),
        CONSTRAINT [FK_LessonResults_Families_FamilyId] FOREIGN KEY ([FamilyId]) REFERENCES [Families] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_LessonResults_Units_UnitId] FOREIGN KEY ([UnitId]) REFERENCES [Units] ([Id]) ON DELETE SET NULL
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    CREATE TABLE [Questions] (
        [Id] nvarchar(16) NOT NULL,
        [UnitId] nvarchar(8) NOT NULL,
        [Level] int NOT NULL,
        [Type] nvarchar(8) NOT NULL,
        [Text] nvarchar(400) NOT NULL,
        [Options] nvarchar(max) NULL,
        [CorrectIndex] int NULL,
        [Explanation] nvarchar(max) NULL,
        [Focus] nvarchar(120) NULL,
        [Anchor] nvarchar(16) NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_Questions] PRIMARY KEY ([Id]),
        CONSTRAINT [CK_Question_Level] CHECK ([Level] BETWEEN 0 AND 3),
        CONSTRAINT [CK_Question_Type] CHECK ([Type] IN ('tf','mc','open')),
        CONSTRAINT [FK_Questions_Units_UnitId] FOREIGN KEY ([UnitId]) REFERENCES [Units] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    CREATE TABLE [UnitScriptures] (
        [UnitId] nvarchar(8) NOT NULL,
        [ScriptureId] nvarchar(16) NOT NULL,
        [SortOrder] int NOT NULL,
        CONSTRAINT [PK_UnitScriptures] PRIMARY KEY ([UnitId], [ScriptureId]),
        CONSTRAINT [FK_UnitScriptures_ScriptureTexts_ScriptureId] FOREIGN KEY ([ScriptureId]) REFERENCES [ScriptureTexts] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_UnitScriptures_Units_UnitId] FOREIGN KEY ([UnitId]) REFERENCES [Units] ([Id]) ON DELETE CASCADE
    );
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_Families_PublicId] ON [Families] ([PublicId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_GuardrailEvents_CreatedAt] ON [GuardrailEvents] ([CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_GuardrailEvents_FamilyId] ON [GuardrailEvents] ([FamilyId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_LessonResults_FamilyId_CompletedAt] ON [LessonResults] ([FamilyId], [CompletedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_LessonResults_UnitId] ON [LessonResults] ([UnitId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Questions_UnitId_Level_SortOrder] ON [Questions] ([UnitId], [Level], [SortOrder]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Reflections_FamilyId_CreatedAt] ON [Reflections] ([FamilyId], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_SanadCalls_FamilyId_CreatedAt] ON [SanadCalls] ([FamilyId], [CreatedAt]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_UnitScriptures_ScriptureId] ON [UnitScriptures] ([ScriptureId]);
END;

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261211195222_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261211195222_InitialCreate', N'9.0.23');
END;

COMMIT;
GO

