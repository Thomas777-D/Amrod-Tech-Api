-- =============================================================================
-- SADC Order Management System — Idempotent Migration Script
-- Generated from: dotnet ef migrations script --idempotent
-- Safe to run multiple times. Uses __EFMigrationsHistory to skip applied steps.
-- =============================================================================

-- EF migrations history table (created if not exists)
IF OBJECT_ID(N'[__EFMigrationsHistory]') IS NULL
BEGIN
    CREATE TABLE [__EFMigrationsHistory] (
        [MigrationId]    nvarchar(150) NOT NULL,
        [ProductVersion] nvarchar(32)  NOT NULL,
        CONSTRAINT [PK___EFMigrationsHistory] PRIMARY KEY ([MigrationId])
    );
END;
GO

-- =============================================================================
-- Migration: 20240101000000_InitialCreate
-- =============================================================================
IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = N'20240101000000_InitialCreate')
BEGIN

    -- Customers
    CREATE TABLE [Customers] (
        [Id]          uniqueidentifier NOT NULL,
        [Name]        nvarchar(200)    NOT NULL,
        [Email]       nvarchar(320)    NOT NULL,
        [CountryCode] nvarchar(2)      NOT NULL,
        [CreatedAt]   datetime2        NOT NULL,
        CONSTRAINT [PK_Customers] PRIMARY KEY ([Id])
    );

    CREATE UNIQUE INDEX [IX_Customers_Email]       ON [Customers] ([Email]);
    CREATE        INDEX [IX_Customers_CountryCode] ON [Customers] ([CountryCode]);

    -- IdempotencyRecords
    CREATE TABLE [IdempotencyRecords] (
        [Id]              uniqueidentifier NOT NULL,
        [IdempotencyKey]  nvarchar(128)    NOT NULL,
        [OperationType]   nvarchar(100)    NOT NULL,
        [ResponsePayload] nvarchar(max)    NOT NULL,
        [HttpStatusCode]  int              NOT NULL,
        [CreatedAt]       datetime2        NOT NULL,
        CONSTRAINT [PK_IdempotencyRecords] PRIMARY KEY ([Id])
    );

    CREATE UNIQUE INDEX [IX_IdempotencyRecords_Key_Operation]
        ON [IdempotencyRecords] ([IdempotencyKey], [OperationType]);

    -- Orders
    CREATE TABLE [Orders] (
        [Id]           uniqueidentifier NOT NULL,
        [CustomerId]   uniqueidentifier NOT NULL,
        [Status]       nvarchar(20)     NOT NULL,
        [CurrencyCode] nvarchar(3)      NOT NULL,
        [TotalAmount]  decimal(18,2)    NOT NULL,
        [CreatedAt]    datetime2        NOT NULL,
        [RowVersion]   rowversion       NOT NULL,   -- optimistic concurrency
        CONSTRAINT [PK_Orders] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Orders_Customers_CustomerId]
            FOREIGN KEY ([CustomerId]) REFERENCES [Customers] ([Id])
            ON DELETE NO ACTION    -- Restrict: audit-friendly, no cascade
    );

    CREATE INDEX [IX_Orders_CustomerId_Status_CreatedAt]
        ON [Orders] ([CustomerId], [Status], [CreatedAt]);

    CREATE INDEX [IX_Orders_CurrencyCode_Status]
        ON [Orders] ([CurrencyCode], [Status]);

    -- OrderLineItems
    CREATE TABLE [OrderLineItems] (
        [Id]         uniqueidentifier NOT NULL,
        [OrderId]    uniqueidentifier NOT NULL,
        [ProductSku] nvarchar(100)    NOT NULL,
        [Quantity]   int              NOT NULL,
        [UnitPrice]  decimal(18,2)    NOT NULL,
        CONSTRAINT [PK_OrderLineItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_OrderLineItems_Orders_OrderId]
            FOREIGN KEY ([OrderId]) REFERENCES [Orders] ([Id])
            ON DELETE CASCADE
    );

    CREATE INDEX [IX_OrderLineItems_OrderId] ON [OrderLineItems] ([OrderId]);

    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20240101000000_InitialCreate', N'8.0.0');

END;
GO

-- =============================================================================
-- Migration: 20240101000002_AddOutbox
-- =============================================================================
IF NOT EXISTS (SELECT 1 FROM [__EFMigrationsHistory] WHERE [MigrationId] = N'20240101000002_AddOutbox')
BEGIN

    CREATE TABLE [OutboxMessages] (
        [Id]             uniqueidentifier NOT NULL,
        [AggregateType]  nvarchar(100)    NOT NULL,
        [AggregateId]    uniqueidentifier NOT NULL,
        [Type]           nvarchar(100)    NOT NULL,
        [Payload]        nvarchar(max)    NOT NULL,
        [OccurredAtUtc]  datetime2        NOT NULL,
        [ProcessedAtUtc] datetime2        NULL,
        [Version]        int              NOT NULL DEFAULT 1,
        [RetryCount]     int              NOT NULL DEFAULT 0,
        [IsDead]         bit              NOT NULL DEFAULT 0,
        CONSTRAINT [PK_OutboxMessages] PRIMARY KEY ([Id])
    );

    -- Filtered index: only unprocessed non-dead rows — stays tiny and fast
    -- QUOTED_IDENTIFIER must be ON for filtered indexes in SQL Server
    SET QUOTED_IDENTIFIER ON;
    CREATE INDEX [IX_OutboxMessages_Unprocessed]
        ON [OutboxMessages] ([OccurredAtUtc])
        WHERE [ProcessedAtUtc] IS NULL AND [IsDead] = 0;

    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20240101000002_AddOutbox', N'8.0.0');

END;
GO

-- =============================================================================
-- Verification query — run after applying to confirm all tables exist
-- =============================================================================
/*
SELECT TABLE_NAME
FROM   INFORMATION_SCHEMA.TABLES
WHERE  TABLE_TYPE = 'BASE TABLE'
ORDER  BY TABLE_NAME;

-- Expected output:
--   Customers
--   IdempotencyRecords
--   OrderLineItems
--   Orders
--   OutboxMessages
--   __EFMigrationsHistory
*/
