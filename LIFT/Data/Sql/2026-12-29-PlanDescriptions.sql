IF OBJECT_ID(N'dbo.PlanDescriptions', N'U') IS NULL
    CREATE TABLE dbo.PlanDescriptions (
        PlanId int NOT NULL CONSTRAINT PK_PlanDescriptions PRIMARY KEY REFERENCES dbo.SubscriptionPlans(Id),
        Text nvarchar(300) NOT NULL,
        UpdatedAt datetimeoffset NOT NULL,
        UpdatedBy uniqueidentifier NULL REFERENCES dbo.Users(Id)
    );
