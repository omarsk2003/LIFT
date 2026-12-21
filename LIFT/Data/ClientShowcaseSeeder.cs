using System.Data;
using LIFT.Models;
using LIFT.Services;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Data;

// Adds missing showcase content to the existing Premium login; never changes its credentials.
public static class ClientShowcaseSeeder
{
    public static async Task RunAsync(IServiceProvider services, IWebHostEnvironment environment)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LiftDbContext>();
        await SpecialistVideoSchema.EnsureCoachAsync(db, environment);
        await SpecialistVideoSchema.EnsureNutritionAsync(db, environment);
        var now = DateTimeOffset.UtcNow;
        var today = DateOnly.FromDateTime(now.UtcDateTime);
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);
        var client = await db.Users.SingleOrDefaultAsync(x => x.Email == "client@lift.demo" && x.Role == "client" && x.Status == "active")
            ?? throw new InvalidOperationException("Active client@lift.demo account was not found. No account was created.");
        var profile = await db.ClientProfiles.SingleAsync(x => x.UserId == client.Id);
        var premium = await db.SubscriptionPlans.SingleAsync(x => x.Code == "premium");
        var subscription = await db.Subscriptions.SingleOrDefaultAsync(x => x.ClientId == client.Id && x.Status == "active" && x.PlanId == premium.Id)
            ?? throw new InvalidOperationException("client@lift.demo must have an active Premium subscription.");
        var assignments = await db.SpecialistAssignments.Where(x => x.ClientId == client.Id && x.Status == "active" && x.SubscriptionId == subscription.Id).ToListAsync();
        var coach = assignments.SingleOrDefault(x => x.SpecialistRole == "coach")?.SpecialistId
            ?? throw new InvalidOperationException("The client has no active assigned coach.");
        var nutritionist = assignments.SingleOrDefault(x => x.SpecialistRole == "nutritionist")?.SpecialistId
            ?? throw new InvalidOperationException("The client has no active assigned nutritionist.");

        // Fill empty profile fields without replacing choices already made by the client.
        profile.Goal ??= "Build strength and improve daily energy";
        profile.GoalNote ??= "Four balanced gym sessions each week, with steady progress and sustainable meals.";
        profile.BirthDate ??= new DateOnly(1997, 5, 14);
        profile.HeightCm ??= 174;
        profile.StartingWeightKg ??= 79.4m;
        profile.FitnessLevel ??= "Intermediate";
        profile.ActivityLevel ??= "Moderate";
        profile.TrainingLocation ??= "Gym";
        profile.SessionMinutes ??= 50;
        profile.PreferredTrainingTime ??= "Evening";
        profile.SleepHours ??= 7.5m;
        profile.ScheduleNotes ??= "Gym on Sunday, Tuesday, Thursday and Saturday evenings.";
        profile.HealthLimitationsStatus ??= "none";
        profile.FoodHabits ??= "Home-cooked meals on weekdays";
        profile.DietaryPreferences ??= "Balanced, high-protein meals";
        profile.FoodAllergyStatus ??= "none";
        profile.CookingStyle ??= "Simple meal prep";
        profile.Sport ??= "Strength training";
        profile.ProfileCompletedAt ??= now;
        if (!await db.ClientTrainingDays.AnyAsync(x => x.ClientId == client.Id))
            db.ClientTrainingDays.AddRange(new byte[] { 1, 3, 5, 7 }.Select(day => new ClientTrainingDay { ClientId = client.Id, DayOfWeek = day }));

        var workout = await db.PlanVersions.Where(x => x.ClientId == client.Id && x.PlanType == "workout" && x.Status == "approved" && x.PublishedAt != null).OrderByDescending(x => x.VersionNumber).FirstOrDefaultAsync();
        if (workout is null)
        {
            workout = new PlanVersion { Id = Guid.NewGuid(), ClientId = client.Id, PlanType = "workout", VersionNumber = 1,
                Source = "specialist", CreatedBy = coach, ReviewedBy = coach, Status = "approved", Title = "Four-day strength foundation",
                Notes = "Warm up for 5 minutes. Choose a comfortable weight and progress gradually.", ProfileRevision = profile.ProfileRevision,
                CreatedAt = now.AddDays(-12), ApprovedAt = now.AddDays(-11), PublishedAt = now.AddDays(-11) };
            db.PlanVersions.Add(workout);
            var exercises = new (byte Day, string Name, short Sets, string Reps, string Note)[] {
                (1,"Goblet squat",3,"10","Keep the chest lifted and move through a comfortable range."),
                (1,"Dumbbell bench press",3,"10","Control the lowering phase and keep feet grounded."),
                (1,"Seated cable row",3,"12","Pull elbows back without shrugging."),
                (3,"Romanian deadlift",3,"10","Hinge at the hips and keep the back neutral."),
                (3,"Lat pulldown",3,"12","Pull toward the upper chest with controlled tempo."),
                (5,"Split squat",3,"8 each side","Use support for balance if needed."),
                (5,"Shoulder press",3,"10","Avoid arching the lower back."),
                (7,"Incline walk",1,"25 minutes","Keep a pace that still allows conversation.") };
            short order = 0;
            foreach (var e in exercises) db.WorkoutPlanItems.Add(new WorkoutPlanItem { Id = Guid.NewGuid(), PlanVersionId = workout.Id,
                DayOfWeek = e.Day, SortOrder = ++order, ExerciseName = e.Name, Sets = e.Sets, Reps = e.Reps,
                Instructions = e.Note });
        }
        var nutrition = await db.PlanVersions.Where(x => x.ClientId == client.Id && x.PlanType == "nutrition" && x.Status == "approved" && x.PublishedAt != null).OrderByDescending(x => x.VersionNumber).FirstOrDefaultAsync();
        if (nutrition is null)
        {
            nutrition = new PlanVersion { Id = Guid.NewGuid(), ClientId = client.Id, PlanType = "nutrition", VersionNumber = 1,
                Source = "specialist", CreatedBy = nutritionist, ReviewedBy = nutritionist, Status = "approved", Title = "Balanced training-day meals",
                Notes = "A sample plan to support training; adjust portions with your nutritionist.", Calories = 2350,
                ProteinGrams = 160, CarbsGrams = 255, FatGrams = 75, ProfileRevision = profile.ProfileRevision,
                CreatedAt = now.AddDays(-10), ApprovedAt = now.AddDays(-9), PublishedAt = now.AddDays(-9) };
            db.PlanVersions.Add(nutrition);
            var meals = new[] { ("Overnight oats", "Oats, Greek yogurt, berries and chia seeds."),
                ("Chicken rice bowl", "Grilled chicken, rice, roasted vegetables and olive oil."),
                ("Greek yogurt snack", "Greek yogurt with banana and a small handful of nuts."),
                ("Salmon and potatoes", "Baked salmon, potatoes and a green salad.") };
            short order = 0;
            foreach (var meal in meals) db.NutritionPlanMeals.Add(new NutritionPlanMeal { Id = Guid.NewGuid(), PlanVersionId = nutrition.Id,
                SortOrder = ++order, MealName = meal.Item1, Description = meal.Item2 });
        }
        if (!await db.Measurements.AnyAsync(x => x.ClientId == client.Id))
            for (var i = 4; i >= 0; i--) db.Measurements.Add(new ClientMeasurement { Id = Guid.NewGuid(), ClientId = client.Id,
                RecordedAt = now.AddDays(-7 * i), WeightKg = 79.4m - (4 - i) * .3m, BodyFatPercent = 22.5m - (4 - i) * .2m,
                MusclePercent = 38.1m + (4 - i) * .2m });
        if (!await db.ActivityLogs.AnyAsync(x => x.ClientId == client.Id))
        {
            for (var i = 13; i >= 1; i--)
            {
                if (i % 3 == 0) db.ActivityLogs.Add(new ClientActivityLog { Id = Guid.NewGuid(), ClientId = client.Id,
                    ActivityType = "workout", ActivityDate = today.AddDays(-i), Label = "Strength session completed", CompletedAt = now.AddDays(-i) });
                if (i % 2 == 0) db.ActivityLogs.Add(new ClientActivityLog { Id = Guid.NewGuid(), ClientId = client.Id,
                    ActivityType = "meal", ActivityDate = today.AddDays(-i), Label = "Nutrition plan followed", CompletedAt = now.AddDays(-i) });
            }
        }
        foreach (var (specialistId, topic, title, body) in new[] {
            (coach,"training","Weekly training focus","Keep two repetitions in reserve on your first sets. Log how each session feels so we can adjust next week."),
            (nutritionist,"nutrition","Meal prep for busy days","Prepare two lunch portions at once. Add vegetables and keep water nearby during the day.") })
            if (!await db.SpecialistGuidanceNotes.AnyAsync(x => x.ClientId == client.Id && x.SpecialistId == specialistId && x.Title == title))
                db.SpecialistGuidanceNotes.Add(new SpecialistGuidanceNote { Id = Guid.NewGuid(), ClientId = client.Id,
                    SpecialistId = specialistId, Topic = topic, Title = title, Body = body, CreatedAt = now.AddDays(-2) });
        foreach (var (specialistId, role, body) in new[] {
            (coach,"coach","Welcome to your new training block. I added a four-day strength plan and a squat technique video for you."),
            (nutritionist,"nutritionist","Your balanced meal plan is ready. I added a chicken meal prep video to help with weekday lunches.") })
        {
            var thread = await db.Conversations.FirstOrDefaultAsync(x => x.Kind == role && x.Status == "open" &&
                db.ConversationParticipants.Any(p => p.ConversationId == x.Id && p.UserId == client.Id) &&
                db.ConversationParticipants.Any(p => p.ConversationId == x.Id && p.UserId == specialistId));
            if (thread is null)
            {
                thread = new LiftConversation { Id = Guid.NewGuid(), Kind = role, Subject = role == "coach" ? "Workout guidance" : "Nutrition guidance",
                    Status = "open", CreatedAt = now.AddDays(-3) };
                db.Conversations.Add(thread);
                db.ConversationParticipants.AddRange(new ConversationParticipant { ConversationId = thread.Id, UserId = client.Id },
                    new ConversationParticipant { ConversationId = thread.Id, UserId = specialistId });
            }
            if (!await db.Messages.AnyAsync(x => x.ConversationId == thread.Id && x.Body == body))
                db.Messages.Add(new LiftMessage { Id = Guid.NewGuid(), ConversationId = thread.Id, SenderId = specialistId,
                    Body = body, SentAt = now.AddDays(-2) });
        }
        if (!await db.Meetings.AnyAsync(x => x.ClientId == client.Id && x.SpecialistId == coach && x.Topic == "Monthly training check-in"))
            db.Meetings.Add(new LiftMeeting { Id = Guid.NewGuid(), ClientId = client.Id, SpecialistId = coach,
                Topic = "Monthly training check-in", StartsAt = now.AddDays(5), DurationMinutes = 30,
                Status = "pending", CreatedAt = now });
        foreach (var (title, body, url) in new[] {
            ("Workout plan published","Your coach's strength plan is ready.","/Client/Workout"),
            ("Nutrition plan published","Your nutritionist's meal plan is ready.","/Client/Nutrition") })
            if (!await db.Notifications.AnyAsync(x => x.UserId == client.Id && x.Title == title))
                db.Notifications.Add(new LiftNotification { Id = Guid.NewGuid(), UserId = client.Id, Type = "plan_published",
                    Title = title, Body = body, TargetUrl = url, CreatedAt = now.AddDays(-1) });

        if (!await db.CoachVideoGuides.AnyAsync(x => x.CoachId == coach && x.Exercise == "Goblet squat technique"))
        {
            var guide = new CoachVideoGuide { Id = Guid.NewGuid(), CoachId = coach, ShareWithAll = false,
                Exercise = "Goblet squat technique", Steps = "Watch the demonstration, then practice with a light weight.",
                Cues = "Brace the core and keep heels planted.", Mistakes = "Avoid collapsing knees or rushing the descent.",
                FileName = "", ContentType = "youtube", YouTubeUrl = "https://www.youtube.com/embed/rkGCDFN3rho", CreatedAt = now.AddDays(-4) };
            db.CoachVideoGuides.Add(guide);
            db.CoachVideoGuideClients.Add(new CoachVideoGuideClient { GuideId = guide.Id, ClientId = client.Id });
        }
        if (!await db.NutritionVideoGuides.AnyAsync(x => x.NutritionistId == nutritionist && x.ClientId == client.Id && x.MealName == "Chicken meal prep"))
            db.NutritionVideoGuides.Add(new NutritionVideoGuide { Id = Guid.NewGuid(), NutritionistId = nutritionist,
                ClientId = client.Id, MealName = "Chicken meal prep", Instructions = "Use this demonstration for cooking ideas; follow the portions in your personal plan.",
                FileName = "", ContentType = "youtube", YouTubeUrl = "https://www.youtube.com/embed/zURCV71ckRo", CreatedAt = now.AddDays(-4) });

        await db.SaveChangesAsync();
        await tx.CommitAsync();
        Console.WriteLine("Showcase content added to existing client@lift.demo Premium account.");
    }
}
