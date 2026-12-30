using LIFT.Data;
using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Services;

public enum AdminAiKind { Text, Choice, Number, Date, YesNo }

public sealed record AdminAiColumn(string Key, string English, string Arabic, AdminAiKind Kind = AdminAiKind.Text, params string[] Values);

public sealed record AdminAiSource(LiftDbContext Db, IAdminService Admin, DateTimeOffset Now);

public sealed record AdminAiSet(string Key, string English, string Arabic, string Description,
    IReadOnlyList<AdminAiColumn> Columns, Func<AdminAiSource, CancellationToken, Task<List<object?[]>>> LoadAsync);

/// <summary>
/// Everything the admin assistant may read. Each set is a fixed, read-only database query; the model only chooses
/// a set and its conditions, so it can neither invent a value nor reach passwords, health notes or private messages.
/// </summary>
public static class AdminAiData
{
    public const int MaxRows = 20000;
    private static readonly string[] AccountStatus = ["active", "pending", "suspended", "blocked"];
    private static readonly string[] AssignmentRoles = ["coach", "nutritionist"];

    private static AdminAiColumn Text(string key, string en, string ar) => new(key, en, ar);
    private static AdminAiColumn Number(string key, string en, string ar) => new(key, en, ar, AdminAiKind.Number);
    private static AdminAiColumn Date(string key, string en, string ar) => new(key, en, ar, AdminAiKind.Date);
    private static AdminAiColumn YesNo(string key, string en, string ar) => new(key, en, ar, AdminAiKind.YesNo);
    private static AdminAiColumn Choice(string key, string en, string ar, params string[] values) => new(key, en, ar, AdminAiKind.Choice, values);

    private static string State(string status, DateTimeOffset? ends, DateTimeOffset now) =>
        status == "active" && ends is not null && ends <= now ? "expired" : status;

    public static readonly IReadOnlyList<AdminAiSet> Sets =
    [
        new("accounts", "Accounts", "الحسابات", "every account of any role; use for people in general, admins, joining dates",
            [Text("name", "Name", "الاسم"), Text("email", "Email", "الإيميل"), Choice("role", "Role", "الدور", "client", "coach", "nutritionist", "admin"),
             Choice("status", "Status", "الحالة", AccountStatus), Text("phone", "Phone", "الهاتف"), Date("joined", "Joined", "تاريخ التسجيل")],
            async (x, ct) => (await x.Db.Users.AsNoTracking().OrderBy(u => u.FullName).Take(MaxRows)
                .Select(u => new { u.FullName, u.Email, u.Role, u.Status, u.Phone, u.CreatedAt }).ToListAsync(ct))
                .Select(u => new object?[] { u.FullName, u.Email, u.Role, u.Status, u.Phone, u.CreatedAt }).ToList()),

        new("clients", "Clients", "العملاء", "one row per client with current plan, coach, nutritionist, latest weight, weight change since the first reading and last logged activity; use for who coaches a client, which clients have no coach, inactive clients, who lost or gained the most weight (weight_change_kg is negative for weight lost, so most lost = ascending)",
            [Text("name", "Client", "العميل"), Text("email", "Email", "الإيميل"), Choice("status", "Status", "الحالة", AccountStatus),
             Text("plan", "Plan", "الباقة"), Text("coach", "Coach", "الكوتش"), Text("nutritionist", "Nutritionist", "أخصائي التغذية"),
             Text("goal", "Goal", "الهدف"), Number("latest_weight_kg", "Latest weight (kg)", "آخر وزن (كغ)"), Number("weight_change_kg", "Weight change (kg)", "تغيّر الوزن (كغ)"),
             Date("last_activity", "Last activity", "آخر نشاط"), Date("joined", "Joined", "تاريخ التسجيل")], ClientsAsync),

        new("specialists", "Specialists", "المختصون", "one row per coach (role coach) or nutritionist (role nutritionist) with specialty, experience, capacity, number of active clients and certificates; use for busiest coach, free places, applications waiting for review (status pending)",
            [Text("name", "Name", "الاسم"), Text("email", "Email", "الإيميل"), Choice("role", "Role", "الدور", AssignmentRoles),
             Choice("status", "Status", "الحالة", AccountStatus), Text("specialty", "Specialty", "التخصص"), Number("experience_years", "Experience (years)", "الخبرة (سنوات)"),
             Number("active_clients", "Active clients", "العملاء الحاليون"), Number("capacity", "Capacity", "السعة"),
             YesNo("accepting", "Accepting clients", "يستقبل عملاء"), Number("certificates", "Certificates", "الشهادات"), Date("joined", "Joined", "تاريخ التسجيل")],
            async (x, ct) => (await (from u in x.Db.Users.AsNoTracking()
                join p in x.Db.SpecialistProfiles.AsNoTracking() on u.Id equals p.UserId into profiles from p in profiles.DefaultIfEmpty()
                where u.Role == "coach" || u.Role == "nutritionist"
                orderby u.FullName
                select new { u.FullName, u.Email, u.Role, u.Status, Specialty = p == null ? null : p.Specialty, Years = p == null ? null : p.ExperienceYears,
                    Clients = x.Db.SpecialistAssignments.Where(a => a.SpecialistId == u.Id && a.Status == "active").Select(a => a.ClientId).Distinct().Count(),
                    Capacity = p == null ? (short?)null : p.Capacity, Accepting = p != null && p.AcceptingNewClients,
                    Certificates = x.Db.SpecialistCertificates.Count(c => c.SpecialistId == u.Id), u.CreatedAt }).Take(MaxRows).ToListAsync(ct))
                .Select(u => new object?[] { u.FullName, u.Email, u.Role, u.Status, u.Specialty, (decimal?)u.Years, (decimal)u.Clients, (decimal?)u.Capacity, u.Accepting, (decimal)u.Certificates, u.CreatedAt }).ToList()),

        new("assignments", "Client assignments", "ارتباط العملاء بالمختصين", "which client works or worked with which coach or nutritionist; use for the list of clients of a specialist",
            [Text("client", "Client", "العميل"), Text("specialist", "Specialist", "المختص"), Choice("role", "Role", "الدور", AssignmentRoles),
             Choice("status", "Status", "الحالة", "active", "ended"), Date("assigned", "Assigned", "تاريخ الارتباط"), Date("ended", "Ended", "تاريخ الانتهاء")],
            async (x, ct) => (await (from a in x.Db.SpecialistAssignments.AsNoTracking()
                join c in x.Db.Users on a.ClientId equals c.Id join s in x.Db.Users on a.SpecialistId equals s.Id
                orderby a.AssignedAt descending
                select new { Client = c.FullName, Specialist = s.FullName, a.SpecialistRole, a.Status, a.AssignedAt, a.EndedAt }).Take(MaxRows).ToListAsync(ct))
                .Select(a => new object?[] { a.Client, a.Specialist, a.SpecialistRole, a.Status, a.AssignedAt, a.EndedAt }).ToList()),

        new("subscriptions", "Subscriptions", "الاشتراكات", "every subscription of every client, past and present, including the free plan; status expired means its end date passed",
            [Text("client", "Client", "العميل"), Text("email", "Email", "الإيميل"), Text("plan", "Plan", "الباقة"),
             Choice("status", "Status", "الحالة", "active", "pending", "expired", "cancelled"), Number("price", "Price", "السعر"), Text("currency", "Currency", "العملة"),
             Date("started", "Started", "البداية"), Date("ends", "Ends", "النهاية")],
            async (x, ct) => (await (from s in x.Db.Subscriptions.AsNoTracking()
                join p in x.Db.SubscriptionPlans on s.PlanId equals p.Id join u in x.Db.Users on s.ClientId equals u.Id
                orderby s.StartsAt descending
                select new { u.FullName, u.Email, p.Name, s.Status, s.PriceAtStart, s.Currency, s.StartsAt, s.EndsAt }).Take(MaxRows).ToListAsync(ct))
                .Select(s => new object?[] { s.FullName, s.Email, s.Name, State(s.Status, s.EndsAt, x.Now), s.PriceAtStart, s.Currency, s.StartsAt, s.EndsAt }).ToList()),

        new("plans", "Subscription plans", "باقات الاشتراك", "the plans on sale with their monthly price and number of active subscribers; use for prices and most popular plan",
            [Text("plan", "Plan", "الباقة"), Number("price", "Monthly price", "السعر الشهري"), Text("currency", "Currency", "العملة"),
             YesNo("on_sale", "Available", "متاحة"), Number("active_subscribers", "Active subscribers", "المشتركون الحاليون")],
            async (x, ct) => (await x.Db.SubscriptionPlans.AsNoTracking().OrderBy(p => p.Id)
                .Select(p => new { p.Name, p.MonthlyPrice, p.IsActive, Active = x.Db.Subscriptions.Count(s => s.PlanId == p.Id && s.Status == "active" && (s.EndsAt == null || s.EndsAt > x.Now)) }).ToListAsync(ct))
                .Select(p => new object?[] { p.Name, p.MonthlyPrice, "USD", p.IsActive, (decimal)p.Active }).ToList()),

        new("revenue", "Revenue", "الإيرادات", "platform revenue per month exactly as shown on the admin dashboard; use for revenue or income of the platform in a month or year",
            [Date("month", "Month", "الشهر"), Number("amount", "Revenue", "الإيراد"), Text("currency", "Currency", "العملة")],
            async (x, ct) => (await x.Admin.GetDashboardAsync(null, 1, 1, 1, ct)).MonthlyRevenue
                .Where(m => m.Currency == "USD" && new DateTimeOffset(m.Year, m.Month, 1, 0, 0, 0, TimeSpan.Zero) <= x.Now)
                .OrderByDescending(m => m.Year).ThenByDescending(m => m.Month)
                .Select(m => new object?[] { new DateOnly(m.Year, m.Month, 1), m.Total, m.Currency }).ToList()),

        new("payments", "Payments", "المدفوعات", "individual payment transactions recorded by the gateway; status succeeded means the client really paid",
            [Text("client", "Client", "العميل"), Text("email", "Email", "الإيميل"), Text("plan", "Plan", "الباقة"), Number("amount", "Amount", "المبلغ"),
             Text("currency", "Currency", "العملة"), Choice("status", "Status", "الحالة", "succeeded", "pending", "failed", "cancelled", "refunded"),
             Text("provider", "Method", "طريقة الدفع"), Date("date", "Date", "التاريخ")],
            async (x, ct) => (await (from p in x.Db.Payments.AsNoTracking()
                join s in x.Db.Subscriptions on p.SubscriptionId equals s.Id join plan in x.Db.SubscriptionPlans on s.PlanId equals plan.Id
                join u in x.Db.Users on s.ClientId equals u.Id
                orderby p.CreatedAt descending
                select new { u.FullName, u.Email, plan.Name, p.Amount, p.Currency, p.Status, p.Provider, p.CreatedAt, p.CompletedAt }).Take(MaxRows).ToListAsync(ct))
                .Select(p => new object?[] { p.FullName, p.Email, p.Name, p.Amount, p.Currency, p.Status, p.Provider, p.CompletedAt ?? p.CreatedAt }).ToList()),

        new("earnings", "Specialist earnings", "أرباح المختصين", "what each coach or nutritionist earned from paid invoices",
            [Text("specialist", "Specialist", "المختص"), Choice("role", "Role", "الدور", AssignmentRoles), Text("client", "Client", "العميل"),
             Text("plan", "Plan", "الباقة"), Number("amount", "Amount", "المبلغ"), Text("currency", "Currency", "العملة"), Date("date", "Date", "التاريخ")],
            async (x, ct) => (await (from e in x.Db.SpecialistEarnings.AsNoTracking()
                join i in x.Db.BillingInvoices on e.InvoiceId equals i.Id join u in x.Db.Users on e.SpecialistId equals u.Id
                orderby e.EarnedAt descending
                select new { u.FullName, e.SpecialistRole, i.ClientName, i.PlanName, e.Amount, e.Currency, e.EarnedAt }).Take(MaxRows).ToListAsync(ct))
                .Select(e => new object?[] { e.FullName, e.SpecialistRole, e.ClientName, e.PlanName, e.Amount, e.Currency, e.EarnedAt }).ToList()),

        new("measurements", "Body measurements", "قياسات الجسم", "weight, body fat and muscle readings of clients over time",
            [Text("client", "Client", "العميل"), Date("date", "Date", "التاريخ"), Number("weight_kg", "Weight (kg)", "الوزن (كغ)"),
             Number("body_fat_percent", "Body fat (%)", "الدهون (%)"), Number("muscle_percent", "Muscle (%)", "العضل (%)")],
            async (x, ct) => (await (from m in x.Db.Measurements.AsNoTracking() join u in x.Db.Users on m.ClientId equals u.Id
                orderby m.RecordedAt descending
                select new { u.FullName, m.RecordedAt, m.WeightKg, m.BodyFatPercent, m.MusclePercent }).Take(MaxRows).ToListAsync(ct))
                .Select(m => new object?[] { m.FullName, m.RecordedAt, m.WeightKg, m.BodyFatPercent, m.MusclePercent }).ToList()),

        new("workouts", "Workout log", "سجل التمارين", "exercises that clients recorded as done, with weight, sets and reps",
            [Text("client", "Client", "العميل"), Date("date", "Date", "التاريخ"), Text("exercise", "Exercise", "التمرين"),
             Number("weight_kg", "Weight (kg)", "الوزن (كغ)"), Number("sets", "Sets", "المجموعات"), Number("reps", "Reps", "التكرارات")],
            async (x, ct) => (await (from w in x.Db.ClientWorkoutEntries.AsNoTracking() join u in x.Db.Users on w.ClientId equals u.Id
                orderby w.Day descending, w.CreatedAt descending
                select new { u.FullName, w.Day, w.ExerciseName, w.WeightKg, w.Sets, w.Reps }).Take(MaxRows).ToListAsync(ct))
                .Select(w => new object?[] { w.FullName, w.Day, w.ExerciseName, w.WeightKg, (decimal)w.Sets, (decimal)w.Reps }).ToList()),

        new("meals", "Food log", "سجل الأكل", "meals that clients recorded as eaten, with calories, protein, carbs and fat",
            [Text("client", "Client", "العميل"), Date("date", "Date", "التاريخ"), Text("meal", "Meal", "الوجبة"), Number("calories", "Calories", "السعرات"),
             Number("protein_g", "Protein (g)", "البروتين (غ)"), Number("carbs_g", "Carbs (g)", "الكارب (غ)"), Number("fat_g", "Fat (g)", "الدهون (غ)")],
            async (x, ct) => (await (from f in x.Db.ClientFoodEntries.AsNoTracking() join u in x.Db.Users on f.ClientId equals u.Id
                orderby f.Day descending, f.CreatedAt descending
                select new { u.FullName, f.Day, f.Description, f.Calories, f.Protein, f.Carbs, f.Fat }).Take(MaxRows).ToListAsync(ct))
                .Select(f => new object?[] { f.FullName, f.Day, f.Description, (decimal?)f.Calories, f.Protein, f.Carbs, f.Fat }).ToList()),

        new("plan_requests", "Workout and nutrition plan requests", "طلبات خطط التمرين والتغذية", "weekly workout/nutrition plans that clients requested and where each one stands; pending_review waits for the coach or nutritionist, active is in use",
            [Text("client", "Client", "العميل"), YesNo("workout", "Workout", "تمارين"), YesNo("nutrition", "Nutrition", "تغذية"),
             Choice("status", "Status", "الحالة", PlanRequestStatus.All), Date("requested", "Requested", "تاريخ الطلب"), Date("active_from", "Active from", "فعّالة من")],
            async (x, ct) => (await (from r in x.Db.PlanRequests.AsNoTracking() join u in x.Db.Users on r.ClientId equals u.Id
                orderby r.CreatedAt descending
                select new { u.FullName, r.RequiresWorkout, r.RequiresNutrition, r.Status, r.CreatedAt,
                    From = x.Db.PlanActivations.Where(a => a.RequestId == r.Id).Max(a => (DateTimeOffset?)a.ActiveFrom) }).Take(MaxRows).ToListAsync(ct))
                .Select(r => new object?[] { r.FullName, r.RequiresWorkout, r.RequiresNutrition, r.Status, r.CreatedAt, r.From }).ToList()),

        new("meetings", "Meetings", "المواعيد", "meetings between clients and specialists, past and upcoming",
            [Text("client", "Client", "العميل"), Text("specialist", "Specialist", "المختص"), Text("topic", "Topic", "الموضوع"),
             Date("starts", "Starts", "الموعد"), Number("minutes", "Minutes", "الدقائق"), Choice("status", "Status", "الحالة", "pending", "confirmed", "completed", "cancelled")],
            async (x, ct) => (await (from m in x.Db.Meetings.AsNoTracking() join c in x.Db.Users on m.ClientId equals c.Id join s in x.Db.Users on m.SpecialistId equals s.Id
                orderby m.StartsAt descending
                select new { Client = c.FullName, Specialist = s.FullName, m.Topic, m.StartsAt, m.DurationMinutes, m.Status }).Take(MaxRows).ToListAsync(ct))
                .Select(m => new object?[] { m.Client, m.Specialist, m.Topic, m.StartsAt, (decimal)m.DurationMinutes, m.Status }).ToList()),

        new("feedback", "Client feedback", "آراء العملاء", "ratings from 1 to 5 and comments written by clients",
            [Text("client", "Client", "العميل"), Number("rating", "Rating", "التقييم"), Text("comment", "Comment", "التعليق"),
             YesNo("published", "Published", "منشور"), Date("date", "Date", "التاريخ")],
            async (x, ct) => (await x.Db.ClientFeedback.AsNoTracking().OrderByDescending(f => f.SubmittedAt).Take(MaxRows)
                .Select(f => new { f.DisplayName, f.Rating, f.Body, f.IsPublished, f.SubmittedAt }).ToListAsync(ct))
                .Select(f => new object?[] { f.DisplayName, (decimal)f.Rating, f.Body, f.IsPublished, f.SubmittedAt }).ToList()),

        new("contact_messages", "Contact messages", "رسائل الزوار", "messages that visitors sent from the public contact form",
            [Text("name", "Name", "الاسم"), Text("email", "Email", "الإيميل"), Text("message", "Message", "الرسالة"),
             Choice("status", "Status", "الحالة", "new", "reviewed", "closed"), Date("date", "Date", "التاريخ")],
            async (x, ct) => (await x.Db.ContactMessages.AsNoTracking().OrderByDescending(m => m.CreatedAt).Take(MaxRows)
                .Select(m => new { m.FullName, m.Email, m.Body, m.Status, m.CreatedAt }).ToListAsync(ct))
                .Select(m => new object?[] { m.FullName, m.Email, m.Body, m.Status, m.CreatedAt }).ToList()),

        new("change_requests", "Specialist change requests", "طلبات تغيير المختص", "clients who asked to change their coach or nutritionist",
            [Text("client", "Client", "العميل"), Text("specialist", "Current specialist", "المختص الحالي"), Choice("role", "Role", "الدور", AssignmentRoles),
             Text("reason", "Reason", "السبب"), Choice("status", "Status", "الحالة", "pending", "completed", "declined"), Date("requested", "Requested", "تاريخ الطلب")],
            async (x, ct) => (await (from r in x.Db.SpecialistChangeRequests.AsNoTracking()
                join a in x.Db.SpecialistAssignments on r.AssignmentId equals a.Id join c in x.Db.Users on r.ClientId equals c.Id join s in x.Db.Users on a.SpecialistId equals s.Id
                orderby r.RequestedAt descending
                select new { Client = c.FullName, Specialist = s.FullName, a.SpecialistRole, r.Reason, r.Status, r.RequestedAt }).Take(MaxRows).ToListAsync(ct))
                .Select(r => new object?[] { r.Client, r.Specialist, r.SpecialistRole, r.Reason, r.Status, r.RequestedAt }).ToList()),

        new("promo_codes", "Promo codes", "أكواد الخصم", "discount codes and their validity",
            [Text("code", "Code", "الكود"), Number("discount_percent", "Discount (%)", "الخصم (%)"), YesNo("active", "Active", "فعّال"),
             Date("starts", "Starts", "البداية"), Date("ends", "Ends", "النهاية")],
            async (x, ct) => (await x.Db.PromoCodes.AsNoTracking().OrderBy(p => p.Code).Take(MaxRows).ToListAsync(ct))
                .Select(p => new object?[] { p.Code, p.DiscountPercent, p.IsActive && (p.EndsAt is null || p.EndsAt > x.Now), p.StartsAt, p.EndsAt }).ToList())
    ];

    private static async Task<List<object?[]>> ClientsAsync(AdminAiSource x, CancellationToken ct)
    {
        var db = x.Db;
        var clients = await db.Users.AsNoTracking().Where(u => u.Role == "client").OrderBy(u => u.FullName).Take(MaxRows)
            .Select(u => new { u.Id, u.FullName, u.Email, u.Status, u.CreatedAt,
                Goal = db.ClientProfiles.Where(p => p.UserId == u.Id).Select(p => p.Goal).FirstOrDefault(),
                Weight = db.Measurements.Where(m => m.ClientId == u.Id).OrderByDescending(m => m.RecordedAt).Select(m => (decimal?)m.WeightKg).FirstOrDefault(),
                First = db.Measurements.Where(m => m.ClientId == u.Id).OrderBy(m => m.RecordedAt).Select(m => (decimal?)m.WeightKg).FirstOrDefault(),
                Readings = db.Measurements.Count(m => m.ClientId == u.Id),
                Activity = db.ActivityLogs.Where(a => a.ClientId == u.Id).Max(a => (DateOnly?)a.ActivityDate) }).ToListAsync(ct);
        var plans = (await (from s in db.Subscriptions.AsNoTracking() join p in db.SubscriptionPlans on s.PlanId equals p.Id
            where s.Status == "active" && (s.EndsAt == null || s.EndsAt > x.Now)
            orderby p.MonthlyPrice descending, s.StartsAt descending
            select new { s.ClientId, p.Name }).ToListAsync(ct)).ToLookup(s => s.ClientId, s => s.Name);
        var people = (await (from a in db.SpecialistAssignments.AsNoTracking() join u in db.Users on a.SpecialistId equals u.Id
            where a.Status == "active" select new { a.ClientId, a.SpecialistRole, u.FullName }).ToListAsync(ct))
            .ToLookup(a => (a.ClientId, a.SpecialistRole), a => a.FullName);
        string? Names(Guid client, string role) => people[(client, role)].Distinct().ToArray() is { Length: > 0 } names ? string.Join(", ", names) : null;
        return clients.Select(c => new object?[] { c.FullName, c.Email, c.Status, plans[c.Id].FirstOrDefault(),
            Names(c.Id, "coach"), Names(c.Id, "nutritionist"), c.Goal, c.Weight, c.Readings > 1 ? c.Weight - c.First : null, c.Activity, c.CreatedAt }).ToList();
    }
}
