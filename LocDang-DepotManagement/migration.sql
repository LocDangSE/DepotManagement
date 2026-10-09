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
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE TABLE [Blocks] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(20) NOT NULL,
        [Type] nvarchar(10) NOT NULL,
        [OddBayCount] int NOT NULL,
        [RowCount] int NOT NULL,
        [MaxTier] int NOT NULL,
        [IsVirtual] bit NOT NULL,
        [VirtualCapacity] int NULL,
        [VirtualContainerIds] nvarchar(max) NOT NULL,
        CONSTRAINT [PK_Blocks] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE TABLE [LineOperators] (
        [Id] uniqueidentifier NOT NULL,
        [Code] nvarchar(10) NOT NULL,
        [Name] nvarchar(200) NOT NULL,
        [IsActive] bit NOT NULL,
        CONSTRAINT [PK_LineOperators] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE TABLE [YardSlots] (
        [Id] uniqueidentifier NOT NULL,
        [Position_BlockCode] nvarchar(20) NOT NULL,
        [Position_Bay] int NOT NULL,
        [Position_Row] int NOT NULL,
        [Position_Tier] int NOT NULL,
        [Position_IsVirtual] bit NOT NULL,
        [IsOccupied] bit NOT NULL,
        [ContainerId] uniqueidentifier NULL,
        [OccupiedSize] nvarchar(10) NULL,
        [BlockId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_YardSlots] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_YardSlots_Blocks_BlockId] FOREIGN KEY ([BlockId]) REFERENCES [Blocks] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE TABLE [Containers] (
        [Id] uniqueidentifier NOT NULL,
        [ContainerNumber] nvarchar(11) NOT NULL,
        [Type] nvarchar(20) NOT NULL,
        [IsoCode] nvarchar(4) NOT NULL,
        [Size] nvarchar(10) NOT NULL,
        [MaxWeightKg] decimal(10,3) NOT NULL,
        [TareWeightKg] decimal(10,3) NOT NULL,
        [DateOfManufacture] date NOT NULL,
        [OwnerId] uniqueidentifier NOT NULL,
        [Condition] nvarchar(20) NOT NULL,
        CONSTRAINT [PK_Containers] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_Containers_LineOperators_OwnerId] FOREIGN KEY ([OwnerId]) REFERENCES [LineOperators] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE TABLE [DeliveryOrders] (
        [Id] uniqueidentifier NOT NULL,
        [Customer_TaxCode] nvarchar(20) NOT NULL,
        [Customer_Name] nvarchar(200) NOT NULL,
        [OrderNumber] nvarchar(50) NOT NULL,
        [LineOperatorId] uniqueidentifier NOT NULL,
        [ExpiryDate] date NOT NULL,
        [ExportVessel] nvarchar(100) NOT NULL,
        [ExportVoyage] nvarchar(50) NOT NULL,
        CONSTRAINT [PK_DeliveryOrders] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DeliveryOrders_LineOperators_LineOperatorId] FOREIGN KEY ([LineOperatorId]) REFERENCES [LineOperators] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE TABLE [ContainerStays] (
        [Id] uniqueidentifier NOT NULL,
        [LineOperatorId] uniqueidentifier NOT NULL,
        [Grade] nvarchar(5) NOT NULL,
        [Condition] nvarchar(20) NOT NULL,
        [Inbound_Kind] nvarchar(15) NOT NULL,
        [Inbound_Reference] nvarchar(100) NOT NULL,
        [Inbound_OccurredOn] datetimeoffset NOT NULL,
        [Outbound_Kind] nvarchar(15) NULL,
        [Outbound_Reference] nvarchar(100) NULL,
        [Outbound_OccurredOn] datetimeoffset NULL,
        [CurrentPosition_BlockCode] nvarchar(20) NULL,
        [CurrentPosition_Bay] int NULL,
        [CurrentPosition_Row] int NULL,
        [CurrentPosition_Tier] int NULL,
        [CurrentPosition_IsVirtual] bit NULL,
        [Status] nvarchar(15) NOT NULL,
        [ContainerId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_ContainerStays] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ContainerStays_Containers_ContainerId] FOREIGN KEY ([ContainerId]) REFERENCES [Containers] ([Id]) ON DELETE CASCADE,
        CONSTRAINT [FK_ContainerStays_LineOperators_LineOperatorId] FOREIGN KEY ([LineOperatorId]) REFERENCES [LineOperators] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE TABLE [DeliveryOrderItems] (
        [Id] uniqueidentifier NOT NULL,
        [ContainerType] nvarchar(20) NOT NULL,
        [ContainerSize] nvarchar(10) NOT NULL,
        [Quantity] int NOT NULL,
        [ReleasedQuantity] int NOT NULL,
        [DeliveryOrderId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_DeliveryOrderItems] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_DeliveryOrderItems_DeliveryOrders_DeliveryOrderId] FOREIGN KEY ([DeliveryOrderId]) REFERENCES [DeliveryOrders] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE TABLE [ContainerStayPositionHistory] (
        [Id] int NOT NULL IDENTITY,
        [BlockCode] nvarchar(20) NOT NULL,
        [Bay] int NOT NULL,
        [Row] int NOT NULL,
        [Tier] int NOT NULL,
        [IsVirtual] bit NOT NULL,
        [ContainerStayId] uniqueidentifier NOT NULL,
        CONSTRAINT [PK_ContainerStayPositionHistory] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_ContainerStayPositionHistory_ContainerStays_ContainerStayId] FOREIGN KEY ([ContainerStayId]) REFERENCES [ContainerStays] ([Id]) ON DELETE CASCADE
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Blocks_Code] ON [Blocks] ([Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_Containers_OwnerId] ON [Containers] ([OwnerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Containers_Number] ON [Containers] ([ContainerNumber]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ContainerStayPositionHistory_ContainerStayId] ON [ContainerStayPositionHistory] ([ContainerStayId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [IX_ContainerStays_ContainerId] ON [ContainerStays] ([ContainerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_ContainerStays_LineOperatorId] ON [ContainerStays] ([LineOperatorId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_DeliveryOrderItems_OrderTypeSize] ON [DeliveryOrderItems] ([DeliveryOrderId], [ContainerType], [ContainerSize]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_DeliveryOrders_LineOperatorId] ON [DeliveryOrders] ([LineOperatorId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_DeliveryOrders_OrderNumber] ON [DeliveryOrders] ([OrderNumber]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE UNIQUE INDEX [UX_LineOperators_Code] ON [LineOperators] ([Code]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    CREATE INDEX [IX_YardSlots_BlockId] ON [YardSlots] ([BlockId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261005062301_InitialCreate'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261005062301_InitialCreate', N'8.0.10');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007074004_AddUserAndAuditLog'
)
BEGIN
    ALTER TABLE [YardSlots] ADD [ReservedForMovementId] uniqueidentifier NULL;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007074004_AddUserAndAuditLog'
)
BEGIN
    ALTER TABLE [DeliveryOrders] ADD [Status] int NOT NULL DEFAULT 1;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007074004_AddUserAndAuditLog'
)
BEGIN
    CREATE TABLE [ContainerMovements] (
        [Id] uniqueidentifier NOT NULL,
        [ContainerId] uniqueidentifier NOT NULL,
        [Status] nvarchar(20) NOT NULL,
        [Source_BlockCode] nvarchar(20) NOT NULL,
        [Source_Bay] int NOT NULL,
        [Source_Row] int NOT NULL,
        [Source_Tier] int NOT NULL,
        [Source_IsVirtual] bit NOT NULL,
        [Target_BlockCode] nvarchar(20) NOT NULL,
        [Target_Bay] int NOT NULL,
        [Target_Row] int NOT NULL,
        [Target_Tier] int NOT NULL,
        [Target_IsVirtual] bit NOT NULL,
        [CreatedAt] datetimeoffset NOT NULL,
        [CompletedAt] datetimeoffset NULL,
        CONSTRAINT [PK_ContainerMovements] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007074004_AddUserAndAuditLog'
)
BEGIN
    CREATE TABLE [Users] (
        [Id] uniqueidentifier NOT NULL,
        [Username] nvarchar(100) NOT NULL,
        [PasswordHash] nvarchar(500) NOT NULL,
        [FullName] nvarchar(200) NOT NULL,
        [Email] nvarchar(200) NOT NULL,
        [IsActive] bit NOT NULL,
        [Role] nvarchar(20) NOT NULL,
        [LastLoginAt] datetimeoffset NULL,
        CONSTRAINT [PK_Users] PRIMARY KEY ([Id])
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007074004_AddUserAndAuditLog'
)
BEGIN
    CREATE TABLE [AuditLogs] (
        [Id] uniqueidentifier NOT NULL,
        [UserId] uniqueidentifier NULL,
        [Username] nvarchar(100) NOT NULL,
        [Action] nvarchar(30) NOT NULL,
        [EntityName] nvarchar(100) NOT NULL,
        [EntityId] nvarchar(100) NULL,
        [Description] nvarchar(500) NOT NULL,
        [OldValues] nvarchar(max) NULL,
        [NewValues] nvarchar(max) NULL,
        [IpAddress] nvarchar(50) NULL,
        [OccurredAt] datetimeoffset NOT NULL,
        CONSTRAINT [PK_AuditLogs] PRIMARY KEY ([Id]),
        CONSTRAINT [FK_AuditLogs_Users_UserId] FOREIGN KEY ([UserId]) REFERENCES [Users] ([Id]) ON DELETE NO ACTION
    );
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007074004_AddUserAndAuditLog'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_OccurredAt_User_Action_Entity] ON [AuditLogs] ([OccurredAt], [UserId], [Action], [EntityName]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007074004_AddUserAndAuditLog'
)
BEGIN
    CREATE INDEX [IX_AuditLogs_UserId] ON [AuditLogs] ([UserId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007074004_AddUserAndAuditLog'
)
BEGIN
    CREATE UNIQUE INDEX [UX_Users_Username] ON [Users] ([Username]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007074004_AddUserAndAuditLog'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261007074004_AddUserAndAuditLog', N'8.0.10');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007074511_AddContainerMovementForeignKey'
)
BEGIN
    CREATE INDEX [IX_ContainerMovements_ContainerId] ON [ContainerMovements] ([ContainerId]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007074511_AddContainerMovementForeignKey'
)
BEGIN
    ALTER TABLE [ContainerMovements] ADD CONSTRAINT [FK_ContainerMovements_Containers_ContainerId] FOREIGN KEY ([ContainerId]) REFERENCES [Containers] ([Id]) ON DELETE NO ACTION;
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007074511_AddContainerMovementForeignKey'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261007074511_AddContainerMovementForeignKey', N'8.0.10');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007074757_AddContainerStayHistory'
)
BEGIN
    DROP INDEX [IX_ContainerStays_ContainerId] ON [ContainerStays];
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007074757_AddContainerStayHistory'
)
BEGIN
    EXEC(N'CREATE UNIQUE INDEX [UX_ContainerStays_OneOpenStay] ON [ContainerStays] ([ContainerId]) WHERE [Status] <> N''Released''');
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261007074757_AddContainerStayHistory'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261007074757_AddContainerStayHistory', N'8.0.10');
END;
GO

COMMIT;
GO

BEGIN TRANSACTION;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008045720_AddUniquePhysicalYardSlotPosition'
)
BEGIN
    CREATE UNIQUE INDEX [UX_YardSlots_BlockPosition] ON [YardSlots] ([Position_BlockCode], [Position_Bay], [Position_Row], [Position_Tier]);
END;
GO

IF NOT EXISTS (
    SELECT * FROM [__EFMigrationsHistory]
    WHERE [MigrationId] = N'20261008045720_AddUniquePhysicalYardSlotPosition'
)
BEGIN
    INSERT INTO [__EFMigrationsHistory] ([MigrationId], [ProductVersion])
    VALUES (N'20261008045720_AddUniquePhysicalYardSlotPosition', N'8.0.10');
END;
GO

COMMIT;
GO

