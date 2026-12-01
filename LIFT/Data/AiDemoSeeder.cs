using System.Data;
using LIFT.Models;
using Microsoft.AspNetCore.Identity;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Data;

// Explicit development fixture for validating entitlement and specialist review by plan.
public static class AiDemoSeeder
{
    private static readonly Dictionary<string, string[]> PlanRoles = new()
    {
        ["free"] = [], ["ai_coach"] = ["coach"], ["ai_nutritionist"] = ["nutritionist"],
        ["premium"] = ["coach", "nutritionist"]
    };

    public static async Task RunAsync(IServiceProvider services)
    {
        using var scope = services.CreateScope();
        var db = scope.ServiceProvider.GetRequiredService<LiftDbContext>();
        var hasher = scope.ServiceProvider.GetRequiredService<IPasswordHasher<LiftUser>>();
        var planCodes = PlanRoles.Keys.ToArray();
        var plans = await db.SubscriptionPlans.AsNoTracking()
            .Where(x => x.IsActive && planCodes.Contains(x.Code)).ToDictionaryAsync(x => x.Code);
        foreach (var code in PlanRoles.Keys)
            if (!plans.ContainsKey(code)) throw new InvalidOperationException($"Active plan '{code}' is required before seeding.");

        var password = Environment.GetEnvironmentVariable("LIFT_AI_DEMO_PASSWORD") ?? "LiftAiDemo2026!";
        var now = DateTimeOffset.UtcNow;
        await using var tx = await db.Database.BeginTransactionAsync(IsolationLevel.Serializable);

        async Task<LiftUser> User(string email, string name, string role)
        {
            var user = await db.Users.SingleOrDefaultAsync(x => x.Email == email);
            if (user is not null)
            {
                if (user.Role != role || user.Status != "active")
                    throw new InvalidOperationException($"Demo account '{email}' has a different role or status.");
                return user;
            }
            user = new LiftUser { Id = Guid.NewGuid(), Email = email, FullName = name,
                Role = role, Status = "active", CreatedAt = now };
            user.PasswordHash = hasher.HashPassword(user, password);
            db.Users.Add(user);
            await db.SaveChangesAsync();
            return user;
        }

        async Task<LiftUser> Specialist(string role, string email, string name, string specialty)
        {
            var user = await User(email, name, role);
            var profile = await db.SpecialistProfiles.SingleOrDefaultAsync(x => x.UserId == user.Id);
            if (profile is null)
            {
                db.SpecialistProfiles.Add(new SpecialistProfile { UserId = user.Id, Specialty = specialty,
                    Bio = "Development test specialist for AI plan review.", ExperienceYears = 5,
                    Capacity = 8, AcceptingNewClients = true, ApprovedAt = now });
                await db.SaveChangesAsync();
            }
            else if (profile.ApprovedAt is null || !profile.AcceptingNewClients || profile.Capacity < 2)
                throw new InvalidOperationException($"Demo specialist '{email}' is not available for test assignments.");
            return user;
        }

        var coach = await Specialist("coach", "coach.ai.demo@lift.local", "Omar AI Demo", "Strength and beginner training");
        var nutritionist = await Specialist("nutritionist", "nutrition.ai.demo@lift.local", "Sara AI Demo", "Balanced sports nutrition");
        var specialists = new Dictionary<string, LiftUser> { ["coach"] = coach, ["nutritionist"] = nutritionist };
        var clients = new[]
        {
            (Code: "free", Email: "client.free.ai.demo@lift.local", Name: "Free AI Demo"),
            (Code: "ai_coach", Email: "client.coach.ai.demo@lift.local", Name: "Coach AI Demo"),
            (Code: "ai_nutritionist", Email: "client.nutrition.ai.demo@lift.local", Name: "Nutrition AI Demo"),
            (Code: "premium", Email: "client.premium.ai.demo@lift.local", Name: "Premium AI Demo")
        };
        foreach (var sample in clients)
        {
            var client = await User(sample.Email, sample.Name, "client");
            var profile = await db.ClientProfiles.SingleOrDefaultAsync(x => x.UserId == client.Id);
            if (profile is null)
            {
                db.ClientProfiles.Add(new ClientProfile { UserId = client.Id, Goal = "Build a consistent fitness routine",
                    GoalNote = "Three sessions per week while balancing a full-time work schedule.",
                    FitnessLevel = "Beginner", ActivityLevel = "Moderate", TrainingLocation = "Gym",
                    SessionMinutes = 45, PreferredTrainingTime = "Evening", SleepHours = 7,
                    ScheduleNotes = "Available Sunday, Tuesday and Thursday evenings.",
                    FoodHabits = "Mostly home-cooked meals", DietaryPreferences = "No stated restrictions",
                    CookingStyle = "Home cooking", ProfileCompletedAt = now, UpdatedAt = now });
                db.ClientTrainingDays.AddRange(new byte[] { 1, 3, 5 }.Select(day =>
                    new ClientTrainingDay { ClientId = client.Id, DayOfWeek = day }));
                await db.SaveChangesAsync();
            }
            else if (profile.ProfileCompletedAt is null || string.IsNullOrWhiteSpace(profile.Goal) ||
                string.IsNullOrWhiteSpace(profile.FitnessLevel) || string.IsNullOrWhiteSpace(profile.ActivityLevel))
                throw new InvalidOperationException($"Demo client '{sample.Email}' has an incomplete profile.");

            var active = await db.Subscriptions.Where(x => x.ClientId == client.Id && x.Status == "active").ToListAsync();
            if (active.Any(x => x.PlanId != plans[sample.Code].Id))
                throw new InvalidOperationException($"Demo client '{sample.Email}' already has a different active plan.");
            var subscription = active.SingleOrDefault();
            if (subscription is null)
            {
                subscription = new Subscription { Id = Guid.NewGuid(), ClientId = client.Id,
                    PlanId = plans[sample.Code].Id, Status = "active", PriceAtStart = plans[sample.Code].MonthlyPrice,
                    Currency = "USD", StartsAt = now, EndsAt = sample.Code == "free" ? null : now.AddMonths(1) };
                db.Subscriptions.Add(subscription);
                await db.SaveChangesAsync();
            }
            var expected = PlanRoles[sample.Code];
            var assignments = await db.SpecialistAssignments.Where(x => x.ClientId == client.Id && x.Status == "active").ToListAsync();
            if (assignments.Any(x => !expected.Contains(x.SpecialistRole) || x.SubscriptionId != subscription.Id ||
                x.SpecialistId != specialists[x.SpecialistRole].Id))
                throw new InvalidOperationException($"Demo client '{sample.Email}' has an unexpected active assignment.");
            foreach (var role in expected)
            {
                if (assignments.Count(x => x.SpecialistRole == role) > 1)
                    throw new InvalidOperationException($"Demo client '{sample.Email}' has duplicate {role} assignments.");
                if (assignments.All(x => x.SpecialistRole != role))
                    db.SpecialistAssignments.Add(new SpecialistAssignment { Id = Guid.NewGuid(), ClientId = client.Id,
                        SubscriptionId = subscription.Id, SpecialistId = specialists[role].Id,
                        SpecialistRole = role, Status = "active", AssignedAt = now });
            }
            await db.SaveChangesAsync();
        }
        await tx.CommitAsync();
        Console.WriteLine("AI demo clients are ready: free, ai_coach, ai_nutritionist and premium.");
        Console.WriteLine("Demo login password: LIFT_AI_DEMO_PASSWORD (default: LiftAiDemo2026!).");
    }
}
