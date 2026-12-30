IF OBJECT_ID(N'dbo.BillingInvoices', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BillingInvoices (
        Id uniqueidentifier NOT NULL CONSTRAINT PK_BillingInvoices PRIMARY KEY,
        PaymentId uniqueidentifier NOT NULL CONSTRAINT UQ_BillingInvoices_Payment UNIQUE,
        ClientId uniqueidentifier NOT NULL,
        Number nvarchar(80) NOT NULL CONSTRAINT UQ_BillingInvoices_Number UNIQUE,
        ClientName nvarchar(200) NOT NULL,
        ClientEmail nvarchar(320) NOT NULL,
        PlanName nvarchar(200) NOT NULL,
        Provider nvarchar(40) NOT NULL,
        TransactionReference nvarchar(200) NOT NULL,
        Amount decimal(10,3) NOT NULL,
        Currency nvarchar(3) NOT NULL,
        IsSandbox bit NOT NULL,
        IssuedAt datetimeoffset NOT NULL,
        CONSTRAINT FK_BillingInvoices_Payment FOREIGN KEY (PaymentId) REFERENCES dbo.Payments(Id),
        CONSTRAINT FK_BillingInvoices_Client FOREIGN KEY (ClientId) REFERENCES dbo.Users(Id)
    );
    CREATE INDEX IX_BillingInvoices_ClientId ON dbo.BillingInvoices(ClientId, IssuedAt);
END;
IF OBJECT_ID(N'dbo.SpecialistEarnings', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SpecialistEarnings (
        Id uniqueidentifier NOT NULL CONSTRAINT PK_SpecialistEarnings PRIMARY KEY,
        InvoiceId uniqueidentifier NOT NULL,
        SpecialistId uniqueidentifier NOT NULL,
        SpecialistRole nvarchar(20) NOT NULL,
        SharePercent decimal(5,2) NOT NULL,
        Amount decimal(10,3) NOT NULL,
        Currency nvarchar(3) NOT NULL,
        EarnedAt datetimeoffset NOT NULL,
        CONSTRAINT FK_SpecialistEarnings_Invoice FOREIGN KEY (InvoiceId) REFERENCES dbo.BillingInvoices(Id),
        CONSTRAINT FK_SpecialistEarnings_Specialist FOREIGN KEY (SpecialistId) REFERENCES dbo.Users(Id),
        CONSTRAINT UQ_SpecialistEarnings_InvoiceRole UNIQUE (InvoiceId, SpecialistRole)
    );
    CREATE INDEX IX_SpecialistEarnings_Specialist ON dbo.SpecialistEarnings(SpecialistId, EarnedAt);
END;
IF OBJECT_ID(N'dbo.BillingInvoicePdfs', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BillingInvoicePdfs (
        InvoiceId uniqueidentifier NOT NULL CONSTRAINT PK_BillingInvoicePdfs PRIMARY KEY,
        Content varbinary(max) NOT NULL,
        CreatedAt datetimeoffset NOT NULL,
        CONSTRAINT FK_BillingInvoicePdfs_Invoice FOREIGN KEY (InvoiceId) REFERENCES dbo.BillingInvoices(Id)
    );
END;
IF OBJECT_ID(N'dbo.BillingEmails', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.BillingEmails (
        Id uniqueidentifier NOT NULL CONSTRAINT PK_BillingEmails PRIMARY KEY,
        ClientId uniqueidentifier NOT NULL,
        InvoiceId uniqueidentifier NULL,
        Recipient nvarchar(320) NOT NULL,
        Subject nvarchar(200) NOT NULL,
        Body nvarchar(max) NOT NULL,
        CreatedAt datetimeoffset NOT NULL,
        NextAttemptAt datetimeoffset NOT NULL,
        SentAt datetimeoffset NULL,
        Attempts int NOT NULL,
        LastError nvarchar(100) NULL,
        CONSTRAINT FK_BillingEmails_Invoice FOREIGN KEY (InvoiceId) REFERENCES dbo.BillingInvoices(Id)
    );
    CREATE INDEX IX_BillingEmails_NextAttemptAt ON dbo.BillingEmails(SentAt, NextAttemptAt);
    CREATE UNIQUE INDEX UX_BillingEmails_Invoice ON dbo.BillingEmails(InvoiceId) WHERE InvoiceId IS NOT NULL;
END;
IF COL_LENGTH(N'dbo.BillingEmails', N'PdfAttached') IS NULL
    ALTER TABLE dbo.BillingEmails ADD PdfAttached bit NOT NULL CONSTRAINT DF_BillingEmails_PdfAttached DEFAULT 0;
IF OBJECT_ID(N'dbo.SubscriptionCancellations', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.SubscriptionCancellations (
        SubscriptionId uniqueidentifier NOT NULL PRIMARY KEY REFERENCES dbo.Subscriptions(Id),
        ClientId uniqueidentifier NOT NULL REFERENCES dbo.Users(Id),
        Reason nvarchar(1000) NOT NULL,
        CancelledAt datetimeoffset NOT NULL
    );
END;
