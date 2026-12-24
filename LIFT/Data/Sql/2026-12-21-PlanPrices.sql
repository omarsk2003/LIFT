-- Apply once: only the catalogue price changes. Existing subscriptions and receipts keep their prices.
IF OBJECT_ID(N'dbo.BillingReleaseSettings', N'U') IS NULL
    CREATE TABLE dbo.BillingReleaseSettings (Name nvarchar(100) NOT NULL PRIMARY KEY, AppliedAt datetimeoffset NOT NULL);
IF NOT EXISTS (SELECT 1 FROM dbo.BillingReleaseSettings WHERE Name = N'2026-12-21-plan-prices-45-69.99')
BEGIN
    UPDATE dbo.SubscriptionPlans SET MonthlyPrice = 45.00 WHERE Code IN ('ai_coach', 'ai_nutritionist');
    UPDATE dbo.SubscriptionPlans SET MonthlyPrice = 69.99 WHERE Code = 'premium';
    INSERT INTO dbo.BillingReleaseSettings (Name, AppliedAt) VALUES (N'2026-12-21-plan-prices-45-69.99', SYSDATETIMEOFFSET());
END;
