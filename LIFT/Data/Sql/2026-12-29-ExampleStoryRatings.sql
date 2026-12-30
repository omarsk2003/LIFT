-- Ratings for the example stories, and five more examples. New examples start hidden.
IF COL_LENGTH(N'dbo.ExampleStories', N'Rating') IS NULL
BEGIN
    ALTER TABLE dbo.ExampleStories ADD Rating tinyint NOT NULL CONSTRAINT DF_ExampleStories_Rating DEFAULT 5 CHECK (Rating BETWEEN 1 AND 5);
    EXEC(N'
    UPDATE dbo.ExampleStories SET Rating = 4 WHERE Name = N''Maya Brooks'';
    INSERT dbo.ExampleStories (Id, Name, Support, Title, Body, ImageUrl, IsPublished, Rating) VALUES
        (NEWID(), N''Sam Rivera'', N''AI + Coach'', N''The short videos made every exercise clear.'', N''I train at home, so seeing the movement before I start helped a lot. My coach adjusted two exercises that did not suit my shoulder.'', N'''', 0, 5),
        (NEWID(), N''Noor Aziz'', N''AI + Nutritionist'', N''I can eat with my family and still follow my plan.'', N''The plan works with the food we already cook at home. I log my meals in the chat and my nutritionist sees them.'', N'''', 0, 5),
        (NEWID(), N''Chris Taylor'', N''Free'', N''A simple way to start keeping track.'', N''I began by logging workouts and meals only. I would like more free AI replies, but the calendar is easy to use.'', N'''', 0, 3),
        (NEWID(), N''Layla Hassan'', N''Premium'', N''One place for training, food and questions.'', N''I no longer switch between apps. The weekly report shows me what I did and what I missed.'', N'''', 0, 5),
        (NEWID(), N''Ben Carter'', N''AI + Coach'', N''Good support, and it fits around my shifts.'', N''My work days change every week, and moving a session is simple. Booking a meeting took me a little time to find.'', N'''', 0, 4);');
END;
