using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public sealed class ClientService(LiftDbContext db, TimeProvider clock) : IClientService
{
    private async Task<(string? Code, string? Name)> ActivePlan(Guid id)
    {
        var result = await (from sub in db.Subscriptions.AsNoTracking()
            join plan in db.SubscriptionPlans.AsNoTracking() on sub.PlanId equals plan.Id
            where sub.ClientId == id && sub.Status == "active"
            select new { plan.Code, plan.Name }).SingleOrDefaultAsync();
        return (result?.Code, result?.Name);
    }

    public async Task<ClientDashboardVm> GetDashboardAsync(Guid id)
    {
        var user = await db.Users.AsNoTracking().SingleAsync(x => x.Id == id && x.Role == "client");
        var profile = await db.ClientProfiles.AsNoTracking().SingleAsync(x => x.UserId == id);
        var measurements = await db.Measurements.AsNoTracking().Where(x => x.ClientId == id)
            .OrderByDescending(x => x.RecordedAt).Take(8).ToListAsync();
        var today = ClientLocalDate.From(clock.GetUtcNow());
        var weekStart = today.AddDays(-6);
        var activity = await db.ActivityLogs.AsNoTracking().Where(x => x.ClientId == id &&
            x.ActivityDate >= weekStart && x.ActivityDate <= today && (x.ActivityType == "workout" || x.ActivityType == "meal"))
            .GroupBy(x => x.ActivityDate)
            .Select(g => new { Date = g.Key, Workouts = g.Count(x => x.ActivityType == "workout"), Meals = g.Count(x => x.ActivityType == "meal") })
            .ToListAsync();
        var food = await db.ClientFoodEntries.AsNoTracking().Where(x => x.ClientId == id && x.Day >= weekStart && x.Day <= today &&
            !db.ActivityLogs.Any(a => a.ClientId == id && a.Id == x.Id)).GroupBy(x => x.Day)
            .Select(g => new { Date = g.Key, Count = g.Count() }).ToListAsync();
        var workouts = await db.ClientWorkoutEntries.AsNoTracking().Where(x => x.ClientId == id && x.Day >= weekStart && x.Day <= today &&
            !db.ActivityLogs.Any(a => a.ClientId == id && a.Id == x.Id))
            .GroupBy(x => x.Day).Select(g => new { Date = g.Key, Count = g.Count() }).ToListAsync();
        return new ClientDashboardVm { Name = user.FullName,
            ActivityCount = await db.ActivityLogs.CountAsync(x => x.ClientId == id) +
                await db.ClientWorkoutEntries.CountAsync(x => x.ClientId == id && !db.ActivityLogs.Any(a => a.ClientId == id && a.Id == x.Id)) +
                await db.ClientFoodEntries.CountAsync(x => x.ClientId == id && !db.ActivityLogs.Any(a => a.ClientId == id && a.Id == x.Id)),
            LatestWeightKg = measurements.FirstOrDefault()?.WeightKg,
            RecentMeasurements = measurements.OrderBy(x => x.RecordedAt).ToList(),
            RecentDays = Enumerable.Range(0, 7).Select(offset => {
                var date = weekStart.AddDays(offset);
                var totals = activity.FirstOrDefault(x => x.Date == date);
                return new ClientDashboardDayVm(date, (totals?.Workouts ?? 0) + (workouts.FirstOrDefault(x => x.Date == date)?.Count ?? 0),
                    (totals?.Meals ?? 0) + (food.FirstOrDefault(x => x.Date == date)?.Count ?? 0));
            }).ToList(),
            UnreadNotifications = await db.Notifications.CountAsync(x => x.UserId == id && x.ReadAt == null),
            ProfileComplete = profile.ProfileCompletedAt != null };
    }

    public async Task<ClientProfileVm> GetProfileAsync(Guid id)
    {
        var user = await db.Users.AsNoTracking().SingleAsync(x => x.Id == id && x.Role == "client");
        var p = await db.ClientProfiles.AsNoTracking().SingleAsync(x => x.UserId == id);
        var days = await db.ClientTrainingDays.AsNoTracking().Where(x => x.ClientId == id)
            .OrderBy(x => x.DayOfWeek).Select(x => x.DayOfWeek).ToListAsync();
        return new ClientProfileVm { Email = user.Email, ProfileRevision = p.ProfileRevision, Form = new ClientProfileForm {
            FullName = user.FullName, Phone = user.Phone, Goal = p.Goal, GoalNote = p.GoalNote,
            BirthDate = p.BirthDate, HeightCm = p.HeightCm, StartingWeightKg = p.StartingWeightKg,
            FitnessLevel = p.FitnessLevel, ActivityLevel = p.ActivityLevel,
            TrainingLocation = p.TrainingLocation, SessionMinutes = p.SessionMinutes,
            PreferredTrainingTime = p.PreferredTrainingTime, SleepHours = p.SleepHours,
            ScheduleNotes = p.ScheduleNotes, HealthNotes = p.HealthNotes,
            HealthLimitationsStatus = p.HealthLimitationsStatus ?? "none",
            InjuryDetails = p.InjuryDetails, RestrictedMovements = p.RestrictedMovements,
            HealthInstructions = p.HealthInstructions,
            FoodHabits = p.FoodHabits, DietaryPreferences = p.DietaryPreferences,
            FoodAllergyStatus = p.FoodAllergyStatus ?? "none", FoodAllergies = p.FoodAllergies,
            AvoidedFoods = p.AvoidedFoods,
            CookingStyle = p.CookingStyle, Sport = p.Sport, TrainingDays = days } };
    }

    public async Task SaveProfileAsync(Guid id, ClientProfileForm form)
    {
        var days = form.TrainingDays.Distinct().ToArray();
        if (days.Any(x => x is < 1 or > 7)) throw new ArgumentException("Invalid training day.");
        await using var tx = await db.Database.BeginTransactionAsync();
        var user = await db.Users.SingleAsync(x => x.Id == id && x.Role == "client");
        var p = await db.ClientProfiles.SingleAsync(x => x.UserId == id);
        static string? Clean(string? value) => string.IsNullOrWhiteSpace(value) ? null : value.Trim();
        var injuryDetails = form.HealthLimitationsStatus == "has" ? Clean(form.InjuryDetails) : null;
        var restrictedMovements = form.HealthLimitationsStatus == "has" ? Clean(form.RestrictedMovements) : null;
        var healthInstructions = form.HealthLimitationsStatus == "has" ? Clean(form.HealthInstructions) : null;
        var foodAllergies = form.FoodAllergyStatus == "has" ? Clean(form.FoodAllergies) : null;
        var oldDays = await db.ClientTrainingDays.Where(x => x.ClientId == id).ToListAsync();
        var contextChanged = p.Goal != Clean(form.Goal) || p.GoalNote != Clean(form.GoalNote) ||
            p.BirthDate != form.BirthDate || p.HeightCm != form.HeightCm ||
            p.StartingWeightKg != form.StartingWeightKg || p.FitnessLevel != Clean(form.FitnessLevel) ||
            p.ActivityLevel != Clean(form.ActivityLevel) || p.TrainingLocation != Clean(form.TrainingLocation) ||
            p.SessionMinutes != form.SessionMinutes || p.PreferredTrainingTime != Clean(form.PreferredTrainingTime) ||
            p.SleepHours != form.SleepHours || p.ScheduleNotes != Clean(form.ScheduleNotes) ||
            p.HealthNotes != Clean(form.HealthNotes) || p.HealthLimitationsStatus != form.HealthLimitationsStatus ||
            p.InjuryDetails != injuryDetails || p.RestrictedMovements != restrictedMovements ||
            p.HealthInstructions != healthInstructions || p.FoodHabits != Clean(form.FoodHabits) ||
            p.DietaryPreferences != Clean(form.DietaryPreferences) || p.FoodAllergyStatus != form.FoodAllergyStatus ||
            p.FoodAllergies != foodAllergies || p.AvoidedFoods != Clean(form.AvoidedFoods) ||
            p.CookingStyle != Clean(form.CookingStyle) || p.Sport != Clean(form.Sport) ||
            !oldDays.Select(x => x.DayOfWeek).Order().SequenceEqual(days.Order());
        var trainingChanged = p.BirthDate != form.BirthDate || p.HeightCm != form.HeightCm || p.StartingWeightKg != form.StartingWeightKg || p.Goal != Clean(form.Goal) || p.FitnessLevel != Clean(form.FitnessLevel) ||
            p.ActivityLevel != Clean(form.ActivityLevel) || p.TrainingLocation != Clean(form.TrainingLocation) ||
            p.SessionMinutes != form.SessionMinutes || p.PreferredTrainingTime != Clean(form.PreferredTrainingTime) ||
            p.HealthLimitationsStatus != form.HealthLimitationsStatus || p.InjuryDetails != injuryDetails ||
            p.RestrictedMovements != restrictedMovements ||
            p.HealthInstructions != healthInstructions || p.HealthNotes != Clean(form.HealthNotes) ||
            !oldDays.Select(x => x.DayOfWeek).Order().SequenceEqual(days.Order());
        var nutritionChanged = p.BirthDate != form.BirthDate || p.HeightCm != form.HeightCm || p.ActivityLevel != Clean(form.ActivityLevel) || p.Goal != Clean(form.Goal) || p.StartingWeightKg != form.StartingWeightKg ||
            p.FoodHabits != Clean(form.FoodHabits) || p.DietaryPreferences != Clean(form.DietaryPreferences) ||
            p.FoodAllergyStatus != form.FoodAllergyStatus || p.FoodAllergies != foodAllergies ||
            p.AvoidedFoods != Clean(form.AvoidedFoods) || p.CookingStyle != Clean(form.CookingStyle);
        user.FullName = form.FullName.Trim(); user.Phone = form.Phone?.Trim();
        p.Goal = form.Goal?.Trim(); p.GoalNote = form.GoalNote?.Trim(); p.BirthDate = form.BirthDate;
        p.HeightCm = form.HeightCm; p.StartingWeightKg = form.StartingWeightKg;
        p.FitnessLevel = form.FitnessLevel?.Trim(); p.ActivityLevel = form.ActivityLevel?.Trim();
        p.TrainingLocation = form.TrainingLocation?.Trim(); p.SessionMinutes = form.SessionMinutes;
        p.PreferredTrainingTime = form.PreferredTrainingTime?.Trim(); p.SleepHours = form.SleepHours;
        p.ScheduleNotes = form.ScheduleNotes?.Trim(); p.HealthNotes = form.HealthNotes?.Trim();
        p.HealthLimitationsStatus = form.HealthLimitationsStatus;
        p.InjuryDetails = injuryDetails; p.RestrictedMovements = restrictedMovements;
        p.HealthInstructions = healthInstructions;
        p.FoodHabits = form.FoodHabits?.Trim(); p.DietaryPreferences = form.DietaryPreferences?.Trim();
        p.FoodAllergyStatus = form.FoodAllergyStatus;
        p.FoodAllergies = foodAllergies; p.AvoidedFoods = Clean(form.AvoidedFoods);
        p.CookingStyle = form.CookingStyle?.Trim(); p.Sport = form.Sport?.Trim();
        if (contextChanged) p.ProfileRevision++;
        p.UpdatedAt = clock.GetUtcNow();
        if (form.CompleteOnboarding && !string.IsNullOrWhiteSpace(p.Goal) &&
            !string.IsNullOrWhiteSpace(p.FitnessLevel) && !string.IsNullOrWhiteSpace(p.ActivityLevel))
            p.ProfileCompletedAt ??= clock.GetUtcNow();
        db.ClientTrainingDays.RemoveRange(oldDays.Where(x => !days.Contains(x.DayOfWeek)));
        db.ClientTrainingDays.AddRange(days.Where(x => oldDays.All(o => o.DayOfWeek != x))
            .Select(x => new ClientTrainingDay { ClientId = id, DayOfWeek = x }));
        if (trainingChanged || nutritionChanged)
        {
            var published = await db.PlanVersions.Where(x => x.ClientId == id && x.Status == "approved" &&
                x.PublishedAt != null && ((trainingChanged && x.PlanType == "workout") ||
                    (nutritionChanged && x.PlanType == "nutrition"))).ToListAsync();
            foreach (var plan in published) { if (!await PlanWorkflowSchema.IsManagedPlanAsync(db, plan.Id)) plan.Status = "needs_review"; }
            foreach (var role in published.Select(x => x.PlanType == "workout" ? "coach" : "nutritionist").Distinct())
            {
                var specialistId = await db.SpecialistAssignments.Where(x => x.ClientId == id &&
                    x.SpecialistRole == role && x.Status == "active").Select(x => (Guid?)x.SpecialistId).FirstOrDefaultAsync();
                if (specialistId.HasValue) db.Notifications.Add(new LiftNotification { Id = Guid.NewGuid(),
                    UserId = specialistId.Value, Type = "profile_changed", Title = "Client profile changed",
                    Body = "Review the affected plan before it is shown to the client again.",
                    TargetUrl = role == "coach" ? $"/Coach/Client/{id}" : $"/Nutritionist/Client/{id}",
                    CreatedAt = clock.GetUtcNow() });
            }
        }
        if (trainingChanged || nutritionChanged)
        {
            if (await db.Database.SqlQueryRaw<int>("SELECT CASE WHEN OBJECT_ID('dbo.PlanRequests','U') IS NULL THEN 0 ELSE 1 END AS [Value]").SingleAsync() == 1)
            {
                var affected = await db.PlanRequests.Where(x => x.ClientId == id && !x.IsLegacy &&
                    (x.Status == "active" || x.Status == "ready_for_acceptance" || x.Status == "pending_review" || x.Status == "generating") &&
                    ((trainingChanged && x.RequiresWorkout) || (nutritionChanged && x.RequiresNutrition))).ToListAsync();
                foreach (var request in affected)
                {
                    var before = request.Status; request.Status = "needs_review"; request.UpdatedAt = clock.GetUtcNow();
                    db.PlanWorkflowEvents.Add(new() { Id = Guid.NewGuid(), RequestId = request.Id, ActorId = id, FromStatus = before,
                        ToStatus = request.Status, OperationKey = "profile:" + p.ProfileRevision, OccurredAt = request.UpdatedAt });
                    db.Notifications.Add(new() { Id = Guid.NewGuid(), UserId = id, Type = "profile_changed", Title = "Plan review required",
                        Body = "Relevant profile data changed. The affected recommendations need review; confirm updated data for a replacement.",
                        TargetUrl = "/Client/AiAssistant#plan-request-" + request.Id, CreatedAt = request.UpdatedAt });
                }
            }
        }
        await db.SaveChangesAsync(); await tx.CommitAsync();
    }

    public async Task<ClientPlansVm> GetPlansAsync(Guid id)
    {
        var active = await ActivePlan(id);
        var result = new ClientPlansVm { PlanName = active.Name ?? "Free" };
        var todayForWater = ClientLocalDate.From(clock.GetUtcNow());
        var waterLabels = await db.ActivityLogs.AsNoTracking().Where(x => x.ClientId == id &&
            x.ActivityDate == todayForWater && x.ActivityType == "other" && x.Label != null && x.Label.StartsWith("Water: "))
            .Select(x => x.Label!).ToListAsync();
        result.WaterMlToday = waterLabels.Sum(x => int.TryParse(x.AsSpan(7), out var ml) ? ml : 0);
        if (active.Code is null or "free") return result;
        var reviewPlans = await (await CurrentPlanReader.QueryAsync(db, id, default)).Where(x => x.ClientId == id &&
            x.Status == "needs_review").Select(x => new { x.PlanType, x.VersionNumber }).ToListAsync();
        var guidance = await (from note in db.SpecialistGuidanceNotes.AsNoTracking()
            join specialist in db.Users.AsNoTracking() on note.SpecialistId equals specialist.Id
            where note.ClientId == id && (specialist.Role == "coach" || specialist.Role == "nutritionist") &&
                db.SpecialistAssignments.Any(a => a.ClientId == id && a.SpecialistId == note.SpecialistId &&
                    a.Status == "active" && a.SpecialistRole == specialist.Role &&
                    db.Subscriptions.Any(s => s.Id == a.SubscriptionId && s.Status == "active"))
            orderby note.CreatedAt descending
            select new { note.Id, note.ClientId, note.Topic, note.Title, note.Body, note.CreatedAt, specialist.Role })
            .Take(100).ToListAsync();
        result.CoachGuidance = guidance.Where(x => x.Role == "coach").Select(x =>
            new NutritionGuidanceVm(x.Id, x.ClientId, "", x.Topic, x.Title, x.Body, x.CreatedAt)).ToList();
        result.NutritionGuidance = guidance.Where(x => x.Role == "nutritionist").Select(x =>
            new NutritionGuidanceVm(x.Id, x.ClientId, "", x.Topic, x.Title, x.Body, x.CreatedAt)).ToList();
        var plans = await (await CurrentPlanReader.QueryAsync(db, id, default)).Where(x => x.ClientId == id &&
            x.Status == "approved" && x.PublishedAt != null)
            .OrderByDescending(x => x.VersionNumber).ToListAsync();
        if (plans.Count > 0) result.Term = await PlanTerm.CurrentAsync(db, id);
        var workout = plans.FirstOrDefault(x => x.PlanType == "workout");
        var nutrition = plans.FirstOrDefault(x => x.PlanType == "nutrition");
        result.WorkoutNeedsReview = reviewPlans.Any(x => x.PlanType == "workout" &&
            x.VersionNumber > (workout?.VersionNumber ?? 0));
        result.NutritionNeedsReview = reviewPlans.Any(x => x.PlanType == "nutrition" &&
            x.VersionNumber > (nutrition?.VersionNumber ?? 0));
        if (workout is not null)
        {
            result.WorkoutTitle = workout.Title; result.WorkoutVersion = workout.VersionNumber;
            result.WorkoutPeriod = await new CurrentPlanReader(db).GetPeriodAsync(id, workout.Id);
            var items = await db.WorkoutPlanItems.AsNoTracking().Where(x => x.PlanVersionId == workout.Id)
                .OrderBy(x => x.DayOfWeek).ThenBy(x => x.SortOrder).ToListAsync();
            var itemIds = items.Select(x => x.Id).ToArray();
            var today = ClientLocalDate.From(clock.GetUtcNow());
            var completed = await db.ActivityLogs.AsNoTracking().Where(x => x.ClientId == id && x.ActivityDate == today &&
                x.ActivityType == "workout" && x.PlanItemId != null && itemIds.Contains(x.PlanItemId.Value))
                .Select(x => x.PlanItemId!.Value).ToListAsync();
            result.WorkoutItems = items.Select(x => new ClientWorkoutItemVm(x.Id, x.DayOfWeek, x.ExerciseName, x.Sets,
                x.Reps, x.DurationMinutes, x.Instructions, completed.Contains(x.Id))).ToList();
        }
        if (nutrition is not null)
        {
            result.NutritionTitle = nutrition.Title; result.NutritionVersion = nutrition.VersionNumber;
            result.Calories = nutrition.Calories; result.ProteinGrams = nutrition.ProteinGrams;
            result.CarbsGrams = nutrition.CarbsGrams; result.FatGrams = nutrition.FatGrams;
            var meals = await db.NutritionPlanMeals.AsNoTracking().Where(x => x.PlanVersionId == nutrition.Id)
                .OrderBy(x => x.SortOrder).ToListAsync();
            var mealIds = meals.Select(x => x.Id).ToArray();
            var today = ClientLocalDate.From(clock.GetUtcNow());
            var completed = await db.ActivityLogs.AsNoTracking().Where(x => x.ClientId == id && x.ActivityDate == today &&
                x.ActivityType == "meal" && x.PlanItemId != null && mealIds.Contains(x.PlanItemId.Value))
                .Select(x => x.PlanItemId!.Value).ToListAsync();
            result.Meals = meals.Select(x => new ClientMealVm(x.Id, x.MealName, x.Description, completed.Contains(x.Id))).ToList();
        }
        return result;
    }

    public async Task<bool> TogglePlanItemAsync(Guid id, Guid itemId, string kind)
    {
        if (kind is not ("workout" or "meal")) return false;
        var plan = await ActivePlan(id);
        if (plan.Code is null or "free") return false;
        var planType = kind == "workout" ? "workout" : "nutrition";
        var latestId = await (await CurrentPlanReader.QueryAsync(db, id, default)).Where(x => x.ClientId == id && x.PlanType == planType &&
            x.Status == "approved" && x.PublishedAt != null).OrderByDescending(x => x.VersionNumber)
            .Select(x => (Guid?)x.Id).FirstOrDefaultAsync();
        if (latestId is null) return false;
        var exercise = kind == "workout" ? await db.WorkoutPlanItems.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == itemId && x.PlanVersionId == latestId.Value) : null;
        var meal = kind == "meal" ? await db.NutritionPlanMeals.AsNoTracking()
            .SingleOrDefaultAsync(x => x.Id == itemId && x.PlanVersionId == latestId.Value) : null;
        var label = exercise?.ExerciseName ?? meal?.MealName;
        if (label is null) return false;
        var now = clock.GetUtcNow();
        var today = ClientLocalDate.From(now);
        var existing = await db.ActivityLogs.SingleOrDefaultAsync(x => x.ClientId == id && x.ActivityDate == today &&
            x.ActivityType == kind && x.PlanItemId == itemId);
        // The calendar record shares the completion's ID, so both are one entry and are undone together.
        if (existing is null)
        {
            var completion = new ClientActivityLog { Id = Guid.NewGuid(), ClientId = id,
                PlanItemId = itemId, ActivityType = kind, ActivityDate = today, Label = label, CompletedAt = now };
            db.ActivityLogs.Add(completion);
            if (meal is not null)
                db.ClientFoodEntries.Add(PlanReviewMeal.From(new(meal.MealName, meal.Description)).ToEntry(completion.Id, id, today, now));
            if (exercise is not null && ClientWorkoutLog.FromPlan(exercise, id, today, now) is { } performed)
            {
                performed.Id = completion.Id;
                db.ClientWorkoutEntries.Add(performed);
            }
        }
        else
        {
            if (await db.ClientFoodEntries.SingleOrDefaultAsync(x => x.Id == existing.Id && x.ClientId == id) is { } food) db.ClientFoodEntries.Remove(food);
            if (await db.ClientWorkoutEntries.SingleOrDefaultAsync(x => x.Id == existing.Id && x.ClientId == id) is { } performed) db.ClientWorkoutEntries.Remove(performed);
            db.ActivityLogs.Remove(existing);
        }
        await db.SaveChangesAsync();
        return true;
    }

    public async Task<bool> LogWaterAsync(Guid id, int milliliters)
    {
        if (milliliters is < 50 or > 2000) return false;
        db.ActivityLogs.Add(new ClientActivityLog { Id = Guid.NewGuid(), ClientId = id, ActivityType = "other",
            ActivityDate = ClientLocalDate.From(clock.GetUtcNow()), Label = $"Water: {milliliters}",
            CompletedAt = clock.GetUtcNow() });
        await db.SaveChangesAsync();
        return true;
    }

    public async Task ResetWaterAsync(Guid id)
    {
        var today = ClientLocalDate.From(clock.GetUtcNow());
        var entries = await db.ActivityLogs.Where(x => x.ClientId == id && x.ActivityDate == today &&
            x.ActivityType == "other" && x.Label != null && x.Label.StartsWith("Water: ")).ToListAsync();
        db.ActivityLogs.RemoveRange(entries);
        await db.SaveChangesAsync();
    }

    public async Task<ClientProgressVm> GetProgressAsync(Guid id) => new()
    {
        Activities = await db.ActivityLogs.AsNoTracking().Where(x => x.ClientId == id)
            .OrderByDescending(x => x.ActivityDate).ThenByDescending(x => x.CompletedAt).Take(100).ToListAsync(),
        Measurements = await db.Measurements.AsNoTracking().Where(x => x.ClientId == id)
            .OrderByDescending(x => x.RecordedAt).Take(100).ToListAsync()
    };

    public async Task SaveProgressAsync(Guid id, ClientProgressForm form)
    {
        System.ComponentModel.DataAnnotations.Validator.ValidateObject(form, new(form), validateAllProperties: true);
        var now = clock.GetUtcNow();
        var period = $"Weekly progress ({form.ProgressDate.AddDays(-6):yyyy-MM-dd} – {form.ProgressDate:yyyy-MM-dd})";
        db.ActivityLogs.Add(new ClientActivityLog { Id = Guid.NewGuid(), ClientId = id,
            ActivityType = "other", ActivityDate = form.ProgressDate, CompletedAt = now,
            Label = string.IsNullOrWhiteSpace(form.Notes) ? period : $"{period}: {form.Notes.Trim()}" });
        if (form.WeightKg.HasValue)
            db.Measurements.Add(new ClientMeasurement { Id = Guid.NewGuid(), ClientId = id,
                WeightKg = form.WeightKg.Value, BodyFatPercent = form.BodyFatPercent,
                MusclePercent = form.MusclePercent,
                RecordedAt = new DateTimeOffset(form.ProgressDate.ToDateTime(TimeOnly.FromDateTime(now.UtcDateTime)), TimeSpan.Zero) });
        await db.SaveChangesAsync();
    }

    public async Task<bool> AddActivityAsync(Guid id, ClientActivityForm form)
    {
        if (form.ActivityDate > ClientLocalDate.From(clock.GetUtcNow())) return false;
        db.ActivityLogs.Add(new ClientActivityLog { Id = Guid.NewGuid(), ClientId = id,
            ActivityType = form.ActivityType, ActivityDate = form.ActivityDate,
            Label = form.Label?.Trim(), CompletedAt = clock.GetUtcNow() });
        await db.SaveChangesAsync(); return true;
    }

    public async Task AddMeasurementAsync(Guid id, ClientMeasurementForm form)
    {
        db.Measurements.Add(new ClientMeasurement { Id = Guid.NewGuid(), ClientId = id,
            WeightKg = form.WeightKg, BodyFatPercent = form.BodyFatPercent,
            MusclePercent = form.MusclePercent, RecordedAt = clock.GetUtcNow() });
        await db.SaveChangesAsync();
    }

    public async Task<ClientNotificationsVm> GetNotificationsAsync(Guid id) => new()
    {
        Items = await db.Notifications.AsNoTracking().Where(x => x.UserId == id)
            .OrderByDescending(x => x.CreatedAt).Take(100).ToListAsync()
    };

    public async Task MarkAllNotificationsReadAsync(Guid id)
    {
        var now = clock.GetUtcNow();
        foreach (var item in await db.Notifications.Where(x => x.UserId == id && x.ReadAt == null).ToListAsync()) item.ReadAt = now;
        await db.SaveChangesAsync();
    }

    public async Task<bool> MarkNotificationReadAsync(Guid id, Guid notificationId)
    {
        var item = await db.Notifications.SingleOrDefaultAsync(x => x.Id == notificationId && x.UserId == id);
        if (item is null) return false;
        item.ReadAt ??= clock.GetUtcNow();
        await db.SaveChangesAsync(); return true;
    }
}
