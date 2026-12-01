IF COL_LENGTH('dbo.ClientProfiles', 'HealthLimitationsStatus') IS NULL
    ALTER TABLE dbo.ClientProfiles ADD HealthLimitationsStatus varchar(10) NULL;
IF COL_LENGTH('dbo.ClientProfiles', 'InjuryDetails') IS NULL
    ALTER TABLE dbo.ClientProfiles ADD InjuryDetails nvarchar(1000) NULL;
IF COL_LENGTH('dbo.ClientProfiles', 'RestrictedMovements') IS NULL
    ALTER TABLE dbo.ClientProfiles ADD RestrictedMovements nvarchar(500) NULL;
IF COL_LENGTH('dbo.ClientProfiles', 'HealthInstructions') IS NULL
    ALTER TABLE dbo.ClientProfiles ADD HealthInstructions nvarchar(500) NULL;
IF COL_LENGTH('dbo.ClientProfiles', 'FoodAllergyStatus') IS NULL
    ALTER TABLE dbo.ClientProfiles ADD FoodAllergyStatus varchar(10) NULL;
IF COL_LENGTH('dbo.ClientProfiles', 'FoodAllergies') IS NULL
    ALTER TABLE dbo.ClientProfiles ADD FoodAllergies nvarchar(500) NULL;
IF COL_LENGTH('dbo.ClientProfiles', 'AvoidedFoods') IS NULL
    ALTER TABLE dbo.ClientProfiles ADD AvoidedFoods nvarchar(500) NULL;
IF COL_LENGTH('dbo.ClientProfiles', 'ProfileRevision') IS NULL
    ALTER TABLE dbo.ClientProfiles ADD ProfileRevision int NOT NULL CONSTRAINT DF_ClientProfiles_ProfileRevision DEFAULT 0;
IF COL_LENGTH('dbo.PlanVersions', 'ProfileRevision') IS NULL
    ALTER TABLE dbo.PlanVersions ADD ProfileRevision int NULL;
IF EXISTS (SELECT 1 FROM sys.check_constraints WHERE parent_object_id = OBJECT_ID('dbo.PlanVersions')
    AND name = 'CK_PlanVersions_Status' AND definition NOT LIKE '%needs_review%')
BEGIN
    ALTER TABLE dbo.PlanVersions DROP CONSTRAINT CK_PlanVersions_Status;
    ALTER TABLE dbo.PlanVersions WITH CHECK ADD CONSTRAINT CK_PlanVersions_Status
        CHECK (Status IN ('draft', 'pending_review', 'needs_review', 'approved', 'rejected'));
END;
