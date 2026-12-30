-- Sample stories that used to be written into the home page. They start hidden; an admin chooses which to show.
IF OBJECT_ID(N'dbo.ExampleStories', N'U') IS NULL
BEGIN
    CREATE TABLE dbo.ExampleStories (
        Id uniqueidentifier NOT NULL CONSTRAINT PK_ExampleStories PRIMARY KEY,
        Name nvarchar(120) NOT NULL,
        Support nvarchar(80) NOT NULL,
        Title nvarchar(200) NOT NULL,
        Body nvarchar(1200) NOT NULL,
        ImageUrl nvarchar(300) NOT NULL,
        IsPublished bit NOT NULL DEFAULT 0,
        ReviewedAt datetimeoffset NULL,
        ReviewedBy uniqueidentifier NULL REFERENCES dbo.Users(Id)
    );
    INSERT dbo.ExampleStories (Id, Name, Support, Title, Body, ImageUrl, IsPublished) VALUES
        (NEWID(), N'Jordan Lee', N'AI + Coach', N'I finally found a training rhythm that fits my week.', N'The short sessions helped me stay consistent around work. My coach''s exercise guidance made each workout easier to follow.', N'/Public/LandingPage/assets/real-life-progress.jpg', 0),
        (NEWID(), N'Maya Brooks', N'AI + Nutritionist', N'Food planning became something I could actually keep up.', N'The meal preparation videos gave me practical ideas for busy evenings. I could ask my nutritionist about ingredients that fit my routine.', N'/Public/LandingPage/assets/real-life-nutrition.jpg', 0),
        (NEWID(), N'Alex Morgan', N'Premium', N'Seeing my progress together kept me moving forward.', N'Having training and nutrition support in one place helped me keep a steady routine and see how small changes added up.', N'/Public/LandingPage/assets/real-life-time.jpg', 0);
END;
