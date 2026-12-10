-- Только отдельная учебная база. Данные не удаляются.
IF DB_ID(N'InternetApteka_Kalinina') IS NULL CREATE DATABASE [InternetApteka_Kalinina];
GO
USE [InternetApteka_Kalinina];
GO
IF OBJECT_ID('dbo.Polzovatel') IS NOT NULL THROW 51000, N'Схема уже существует. Повторное создание не требуется.', 1;
CREATE TABLE dbo.[Proizvoditel] (
[Name] nvarchar(250) NOT NULL,
[IsActive] bit NOT NULL,
[Id] int NOT NULL PRIMARY KEY
);
CREATE TABLE dbo.[Kategoriya] (
[Name] nvarchar(250) NOT NULL,
[IsActive] bit NOT NULL,
[Id] int NOT NULL PRIMARY KEY
);
CREATE TABLE dbo.[FormaVypuska] (
[Name] nvarchar(250) NOT NULL,
[IsActive] bit NOT NULL,
[Id] int NOT NULL PRIMARY KEY
);
CREATE TABLE dbo.[Apteka] (
[Address] nvarchar(250) NOT NULL,
[Phone] nvarchar(250) NOT NULL,
[Hours] nvarchar(250) NOT NULL,
[Name] nvarchar(250) NOT NULL,
[IsActive] bit NOT NULL,
[Id] int NOT NULL PRIMARY KEY
);
CREATE TABLE dbo.[Preparat] (
[ManufacturerId] int NOT NULL,
[CategoryId] int NOT NULL,
[FormId] int NOT NULL,
[Ingredient] nvarchar(250) NOT NULL,
[Dosage] nvarchar(250) NOT NULL,
[Description] nvarchar(2000) NOT NULL,
[Prescription] bit NOT NULL,
[Name] nvarchar(250) NOT NULL,
[IsActive] bit NOT NULL,
[Id] int NOT NULL PRIMARY KEY
);
CREATE TABLE dbo.[Seriya] (
[DrugId] int NOT NULL,
[Number] nvarchar(250) NOT NULL,
[ExpiresOn] datetime2 NOT NULL,
[Id] int NOT NULL PRIMARY KEY
);
CREATE TABLE dbo.[Ostatok] (
[PharmacyId] int NOT NULL,
[BatchId] int NOT NULL,
[Price] decimal(12,2) NOT NULL,
[OnHand] int NOT NULL,
[Reserved] int NOT NULL,
[Version] int NOT NULL,
[Id] int NOT NULL PRIMARY KEY
);
CREATE TABLE dbo.[Polzovatel] (
[Login] nvarchar(250) NOT NULL,
[PasswordHash] nvarchar(250) NOT NULL,
[FullName] nvarchar(250) NOT NULL,
[Phone] nvarchar(250) NOT NULL,
[Role] nvarchar(250) NOT NULL,
[PharmacyId] int NULL,
[IsActive] bit NOT NULL,
[Id] int NOT NULL PRIMARY KEY
);
CREATE TABLE dbo.[Zayavka] (
[UserId] int NOT NULL,
[PharmacyId] int NOT NULL,
[Status] nvarchar(250) NOT NULL,
[CreatedAt] datetime2 NOT NULL,
[ExpiresAt] datetime2 NOT NULL,
[OperationKey] nvarchar(250) NOT NULL,
[Fingerprint] nvarchar(250) NOT NULL,
[Id] int NOT NULL PRIMARY KEY
);
CREATE TABLE dbo.[PoziciyaZayavki] (
[ReservationId] int NOT NULL,
[DrugId] int NOT NULL,
[Quantity] int NOT NULL,
[UnitPrice] decimal(12,2) NOT NULL,
[Id] int NOT NULL PRIMARY KEY
);
CREATE TABLE dbo.[Raspredelenie] (
[ItemId] int NOT NULL,
[StockId] int NOT NULL,
[Quantity] int NOT NULL,
[Id] int NOT NULL PRIMARY KEY
);
CREATE TABLE dbo.[Zhurnal] (
[UserId] int NULL,
[Action] nvarchar(2000) NOT NULL,
[CreatedAt] datetime2 NOT NULL,
[Id] int NOT NULL PRIMARY KEY
);
ALTER TABLE dbo.[Preparat] ADD CONSTRAINT FK_Preparat_ManufacturerId FOREIGN KEY([ManufacturerId]) REFERENCES dbo.[Proizvoditel](Id);
ALTER TABLE dbo.[Preparat] ADD CONSTRAINT FK_Preparat_CategoryId FOREIGN KEY([CategoryId]) REFERENCES dbo.[Kategoriya](Id);
ALTER TABLE dbo.[Preparat] ADD CONSTRAINT FK_Preparat_FormId FOREIGN KEY([FormId]) REFERENCES dbo.[FormaVypuska](Id);
ALTER TABLE dbo.[Seriya] ADD CONSTRAINT FK_Seriya_DrugId FOREIGN KEY([DrugId]) REFERENCES dbo.[Preparat](Id);
ALTER TABLE dbo.[Ostatok] ADD CONSTRAINT FK_Ostatok_PharmacyId FOREIGN KEY([PharmacyId]) REFERENCES dbo.[Apteka](Id);
ALTER TABLE dbo.[Ostatok] ADD CONSTRAINT FK_Ostatok_BatchId FOREIGN KEY([BatchId]) REFERENCES dbo.[Seriya](Id);
ALTER TABLE dbo.[Polzovatel] ADD CONSTRAINT FK_Polzovatel_PharmacyId FOREIGN KEY([PharmacyId]) REFERENCES dbo.[Apteka](Id);
ALTER TABLE dbo.[Zayavka] ADD CONSTRAINT FK_Zayavka_UserId FOREIGN KEY([UserId]) REFERENCES dbo.[Polzovatel](Id);
ALTER TABLE dbo.[Zayavka] ADD CONSTRAINT FK_Zayavka_PharmacyId FOREIGN KEY([PharmacyId]) REFERENCES dbo.[Apteka](Id);
ALTER TABLE dbo.[PoziciyaZayavki] ADD CONSTRAINT FK_PoziciyaZayavki_ReservationId FOREIGN KEY([ReservationId]) REFERENCES dbo.[Zayavka](Id);
ALTER TABLE dbo.[PoziciyaZayavki] ADD CONSTRAINT FK_PoziciyaZayavki_DrugId FOREIGN KEY([DrugId]) REFERENCES dbo.[Preparat](Id);
ALTER TABLE dbo.[Raspredelenie] ADD CONSTRAINT FK_Raspredelenie_ItemId FOREIGN KEY([ItemId]) REFERENCES dbo.[PoziciyaZayavki](Id);
ALTER TABLE dbo.[Raspredelenie] ADD CONSTRAINT FK_Raspredelenie_StockId FOREIGN KEY([StockId]) REFERENCES dbo.[Ostatok](Id);
ALTER TABLE dbo.[Zhurnal] ADD CONSTRAINT FK_Zhurnal_UserId FOREIGN KEY([UserId]) REFERENCES dbo.[Polzovatel](Id);
CREATE UNIQUE INDEX UX_Login ON dbo.Polzovatel(Login); CREATE UNIQUE INDEX UX_Stock ON dbo.Ostatok(PharmacyId,BatchId); CREATE UNIQUE INDEX UX_Operation ON dbo.Zayavka(UserId,OperationKey); CREATE UNIQUE INDEX UX_Item ON dbo.PoziciyaZayavki(ReservationId,DrugId); CREATE UNIQUE INDEX UX_Allocation ON dbo.Raspredelenie(ItemId,StockId);
ALTER TABLE dbo.Ostatok ADD CHECK(OnHand>=0 AND Reserved>=0 AND Reserved<=OnHand AND Price>=0); ALTER TABLE dbo.PoziciyaZayavki ADD CHECK(Quantity>0 AND UnitPrice>=0); ALTER TABLE dbo.Raspredelenie ADD CHECK(Quantity>0); ALTER TABLE dbo.Zayavka ADD CHECK(ExpiresAt>CreatedAt); ALTER TABLE dbo.Polzovatel ADD CHECK(Role IN ('Pokupatel','Sotrudnik','Administrator'));
