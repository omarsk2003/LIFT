-- Removes everything client-demo-data.sql added.
-- Every row carries an id starting with DE3A2026, so other records are left alone.
SET NOCOUNT ON; SET XACT_ABORT ON;
DECLARE @Client uniqueidentifier='09f587a0-575f-4897-be11-e464f5c710c7';
BEGIN TRANSACTION;
DELETE dbo.ActivityLogs WHERE ClientId=@Client AND CONVERT(char(36),Id) LIKE 'DE3A2026-000[12]-4000-8000-%';
DELETE dbo.ClientFoodEntries WHERE ClientId=@Client AND CONVERT(char(36),Id) LIKE 'DE3A2026-0001-4000-8000-%';
DELETE dbo.ClientWorkoutEntries WHERE ClientId=@Client AND CONVERT(char(36),Id) LIKE 'DE3A2026-0003-4000-8000-%';
DELETE dbo.Measurements WHERE ClientId=@Client AND CONVERT(char(36),Id) LIKE 'DE3A2026-0004-4000-8000-%';
DELETE dbo.SpecialistGuidanceNotes WHERE ClientId=@Client AND CONVERT(char(36),Id) LIKE 'DE3A2026-0005-4000-8000-%';
DELETE dbo.CoachVideoGuideClients WHERE CONVERT(char(36),GuideId) LIKE 'DE3A2026-0006-4000-8000-%';
DELETE dbo.CoachVideoGuides WHERE CONVERT(char(36),Id) LIKE 'DE3A2026-0006-4000-8000-%';
DELETE dbo.NutritionVideoGuides WHERE ClientId=@Client AND CONVERT(char(36),Id) LIKE 'DE3A2026-0007-4000-8000-%';
-- Copies made by sharing a demo meal video with other clients.
DELETE dbo.NutritionVideoGuides WHERE Instructions=N'اتبع الفيديو لطريقة التحضير، والكميات خليها حسب خطتك.' AND NutritionistId IN (SELECT Id FROM dbo.Users WHERE Email='nutritionist@lift.demo');
UPDATE p SET Bio=N'Demo specialist for local development.' FROM dbo.SpecialistProfiles p JOIN dbo.Users u ON u.Id=p.UserId WHERE u.Email='coach@lift.demo' AND p.Bio LIKE N'I help beginners build strength safely%';
UPDATE p SET Bio=NULL FROM dbo.SpecialistProfiles p JOIN dbo.Users u ON u.Id=p.UserId WHERE u.Email='nutritionist@lift.demo' AND p.Bio LIKE N'I plan simple, balanced home-cooked meals%';
COMMIT;
