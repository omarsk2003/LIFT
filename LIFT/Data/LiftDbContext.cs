using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Data;

public sealed class LiftDbContext(DbContextOptions<LiftDbContext> options) : DbContext(options)
{
    public override int SaveChanges(bool acceptAllChangesOnSuccess)
    {
        ProtectWorkflowHistory();
        return base.SaveChanges(acceptAllChangesOnSuccess);
    }

    public override Task<int> SaveChangesAsync(bool acceptAllChangesOnSuccess, CancellationToken cancellationToken = default)
    {
        ProtectWorkflowHistory();
        return base.SaveChangesAsync(acceptAllChangesOnSuccess, cancellationToken);
    }

    private void ProtectWorkflowHistory()
    {
        if (ChangeTracker.Entries().Any(e => e.State is EntityState.Modified or EntityState.Deleted &&
                e.Entity is PlanProfileConfirmation or PlanReviewDecision or PlanWorkflowEvent or BillingInvoice or SpecialistEarning or BillingInvoicePdf))
            throw new InvalidOperationException("Workflow confirmations, review decisions and events are immutable; create a new record.");
    }

    public DbSet<PlanProfileConfirmation> PlanProfileConfirmations => Set<PlanProfileConfirmation>();
    public DbSet<PlanRequest> PlanRequests => Set<PlanRequest>();
    public DbSet<PlanRequestComponent> PlanRequestComponents => Set<PlanRequestComponent>();
    public DbSet<PlanReviewDecision> PlanReviewDecisions => Set<PlanReviewDecision>();
    public DbSet<PlanActivation> PlanActivations => Set<PlanActivation>();
    public DbSet<PlanChangeRequest> PlanChangeRequests => Set<PlanChangeRequest>();
    public DbSet<PlanWorkflowEvent> PlanWorkflowEvents => Set<PlanWorkflowEvent>();
    public DbSet<LiftUser> Users => Set<LiftUser>();
    public DbSet<ClientFeedback> ClientFeedback => Set<ClientFeedback>();
    public DbSet<PlanDescription> PlanDescriptions => Set<PlanDescription>();
    public DbSet<ExampleStory> ExampleStories => Set<ExampleStory>();
    public DbSet<GoogleLogin> GoogleLogins => Set<GoogleLogin>();
    public DbSet<ClientProfile> ClientProfiles => Set<ClientProfile>();
    public DbSet<SubscriptionPlan> SubscriptionPlans => Set<SubscriptionPlan>();
    public DbSet<Subscription> Subscriptions => Set<Subscription>();
    public DbSet<LiftPayment> Payments => Set<LiftPayment>();
    public DbSet<BillingInvoice> BillingInvoices => Set<BillingInvoice>();
    public DbSet<BillingInvoicePdf> BillingInvoicePdfs => Set<BillingInvoicePdf>();
    public DbSet<BillingEmail> BillingEmails => Set<BillingEmail>();
    public DbSet<SpecialistEarning> SpecialistEarnings => Set<SpecialistEarning>();
    public DbSet<LiftPaymentEvent> PaymentEvents => Set<LiftPaymentEvent>();
    public DbSet<SubscriptionSpecialistSelection> SubscriptionSpecialistSelections => Set<SubscriptionSpecialistSelection>();
    public DbSet<SpecialistProfile> SpecialistProfiles => Set<SpecialistProfile>();
    public DbSet<SpecialistCertificate> SpecialistCertificates => Set<SpecialistCertificate>();
    public DbSet<LiftNotification> Notifications => Set<LiftNotification>();
    public DbSet<PromoCode> PromoCodes => Set<PromoCode>();
    public DbSet<PromoCodePlan> PromoCodePlans => Set<PromoCodePlan>();
    public DbSet<LiftConversation> Conversations => Set<LiftConversation>();
    public DbSet<ConversationParticipant> ConversationParticipants => Set<ConversationParticipant>();
    public DbSet<LiftMessage> Messages => Set<LiftMessage>();
    public DbSet<SpecialistAssignment> SpecialistAssignments => Set<SpecialistAssignment>();
    public DbSet<SpecialistChangeRequest> SpecialistChangeRequests => Set<SpecialistChangeRequest>();
    public DbSet<ContactMessage> ContactMessages => Set<ContactMessage>();
    public DbSet<PlanVersion> PlanVersions => Set<PlanVersion>();
    public DbSet<NutritionPlanMeal> NutritionPlanMeals => Set<NutritionPlanMeal>();
    public DbSet<WorkoutPlanItem> WorkoutPlanItems => Set<WorkoutPlanItem>();
    public DbSet<ClientTrainingDay> ClientTrainingDays => Set<ClientTrainingDay>();
    public DbSet<ClientMeasurement> Measurements => Set<ClientMeasurement>();
    public DbSet<ClientActivityLog> ActivityLogs => Set<ClientActivityLog>();
    public DbSet<AiModel> AiModels => Set<AiModel>();
    public DbSet<ClientAiSession> ClientAiSessions => Set<ClientAiSession>();
    public DbSet<ClientFoodEntry> ClientFoodEntries => Set<ClientFoodEntry>();
    public DbSet<ClientWorkoutEntry> ClientWorkoutEntries => Set<ClientWorkoutEntry>();
    public DbSet<ClientPersonalDetails> ClientPersonalDetails => Set<ClientPersonalDetails>();
    public DbSet<TimedWorkoutState> TimedWorkoutSessions => Set<TimedWorkoutState>();
    public DbSet<ClientMealSuggestion> ClientMealSuggestions => Set<ClientMealSuggestion>();
    public DbSet<AiConversation> AiConversations => Set<AiConversation>();
    public DbSet<AiMessage> AiMessages => Set<AiMessage>();
    public DbSet<AiAnalysisRun> AiAnalysisRuns => Set<AiAnalysisRun>();
    public DbSet<AiPlanGeneration> AiPlanGenerations => Set<AiPlanGeneration>();
    public DbSet<SpecialistGuidanceNote> SpecialistGuidanceNotes => Set<SpecialistGuidanceNote>();
    public DbSet<LiftMeeting> Meetings => Set<LiftMeeting>();
    public DbSet<MeetingTimeRequest> MeetingTimeRequests => Set<MeetingTimeRequest>();
    public DbSet<CoachVideoGuide> CoachVideoGuides => Set<CoachVideoGuide>();
    public DbSet<CoachVideoGuideClient> CoachVideoGuideClients => Set<CoachVideoGuideClient>();
    public DbSet<NutritionVideoGuide> NutritionVideoGuides => Set<NutritionVideoGuide>();

    protected override void OnModelCreating(ModelBuilder modelBuilder)
    {
        modelBuilder.Entity<PlanDescription>(entity => { entity.ToTable("PlanDescriptions", "dbo"); entity.HasKey(x => x.PlanId); entity.Property(x => x.PlanId).ValueGeneratedNever(); entity.Property(x => x.Text).HasMaxLength(300); });
        modelBuilder.Entity<ExampleStory>().ToTable("ExampleStories", "dbo");
        modelBuilder.Entity<ClientFeedback>(entity =>
        {
            entity.ToTable("ClientFeedback", "dbo");
            entity.HasIndex(x => x.ClientId).IsUnique();
            entity.HasOne<LiftUser>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.NoAction);
        });
        PlanWorkflowModel.Configure(modelBuilder);
        modelBuilder.Entity<TimedWorkoutState>(entity =>
        {
            entity.ToTable("TimedWorkoutSessions", "dbo"); entity.HasKey(x => x.Id);
            entity.Property(x => x.Equipment).HasMaxLength(20);
            entity.HasIndex(x => x.ClientId).IsUnique().HasFilter("[ClosedAt] IS NULL");
            entity.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId);
        });
        modelBuilder.Entity<GoogleLogin>(entity =>
        {
            entity.ToTable("GoogleLogins", "dbo");
            entity.HasKey(x => x.Subject);
            entity.Property(x => x.Subject).HasMaxLength(255).IsUnicode(false);
            entity.HasIndex(x => x.UserId).IsUnique();
            entity.HasOne<LiftUser>().WithMany().HasForeignKey(x => x.UserId).OnDelete(DeleteBehavior.Cascade);
        });
        modelBuilder.Entity<ClientAiSession>(entity =>
        {
            entity.ToTable("ClientAiSessions", "dbo"); entity.HasKey(x => x.ClientId);
            entity.Property(x => x.Version).IsRowVersion();
            entity.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId);
        });
        modelBuilder.Entity<ClientFoodEntry>(entity =>
        {
            entity.ToTable("ClientFoodEntries", "dbo"); entity.HasKey(x => x.Id);
            entity.Property(x => x.Description).HasMaxLength(2000);
            entity.Property(x => x.Protein).HasPrecision(8, 2);
            entity.Property(x => x.Carbs).HasPrecision(8, 2);
            entity.Property(x => x.Fat).HasPrecision(8, 2);
            entity.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId);
        });
        modelBuilder.Entity<ClientPersonalDetails>(entity =>
        {
            entity.ToTable("ClientPersonalDetails", "dbo"); entity.HasKey(x => x.ClientId);
            entity.Property(x => x.ClientId).ValueGeneratedNever();
            entity.Property(x => x.Sex).HasColumnType("varchar(10)"); entity.Property(x => x.MedicalDietStatus).HasColumnType("varchar(10)");
        });
        modelBuilder.Entity<ClientWorkoutEntry>(entity =>
        {
            entity.ToTable("ClientWorkoutEntries", "dbo");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ExerciseName).HasMaxLength(200);
            entity.Property(x => x.WeightKg).HasPrecision(8, 2);
            entity.Property(x => x.WeightNote).HasMaxLength(40);
            entity.HasIndex(x => new { x.ClientId, x.Day });
            entity.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId);
        });
        modelBuilder.Entity<ClientMealSuggestion>(entity =>
        {
            entity.ToTable("ClientMealSuggestions", "dbo");
            entity.HasKey(x => x.MessageId);
            entity.Property(x => x.Description).HasMaxLength(2000);
            entity.Property(x => x.Protein).HasPrecision(8, 2);
            entity.Property(x => x.Carbs).HasPrecision(8, 2);
            entity.Property(x => x.Fat).HasPrecision(8, 2);
            entity.HasOne<AiMessage>().WithOne().HasForeignKey<ClientMealSuggestion>(x => x.MessageId);
        });
        modelBuilder.Entity<LiftUser>(entity =>
        {
            entity.ToTable("Users", "dbo");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Id).HasDefaultValueSql("NEWSEQUENTIALID()");
            entity.Property(x => x.Email).HasMaxLength(256).IsRequired();
            entity.HasIndex(x => x.Email).IsUnique();
            entity.Property(x => x.FullName).HasMaxLength(120).IsRequired();
            entity.Property(x => x.PasswordHash).HasMaxLength(500).IsRequired();
            entity.Property(x => x.Role).HasMaxLength(20).IsUnicode(false).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(20).IsUnicode(false).IsRequired();
            entity.Property(x => x.CreatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");
        });
        modelBuilder.Entity<ClientProfile>(entity =>
        {
            entity.ToTable("ClientProfiles", "dbo");
            entity.HasKey(x => x.UserId);
            entity.HasOne<LiftUser>().WithOne().HasForeignKey<ClientProfile>(x => x.UserId);
            entity.Property(x => x.HeightCm).HasPrecision(5, 2);
            entity.Property(x => x.StartingWeightKg).HasPrecision(5, 2);
            entity.Property(x => x.SleepHours).HasPrecision(3, 1);
            entity.Property(x => x.HealthLimitationsStatus).HasMaxLength(10).IsUnicode(false);
            entity.Property(x => x.FoodAllergyStatus).HasMaxLength(10).IsUnicode(false);
            entity.Property(x => x.UpdatedAt).HasDefaultValueSql("SYSDATETIMEOFFSET()");
        });
        modelBuilder.Entity<ClientTrainingDay>(entity =>
        {
            entity.ToTable("ClientTrainingDays", "dbo");
            entity.HasKey(x => new { x.ClientId, x.DayOfWeek });
            entity.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId);
        });
        modelBuilder.Entity<ClientMeasurement>(entity =>
        {
            entity.ToTable("Measurements", "dbo");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.WeightKg).HasPrecision(5, 2);
            entity.Property(x => x.BodyFatPercent).HasPrecision(5, 2);
            entity.Property(x => x.MusclePercent).HasPrecision(5, 2);
            entity.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId);
        });
        modelBuilder.Entity<ClientActivityLog>(entity =>
        {
            entity.ToTable("ActivityLogs", "dbo");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ActivityType).HasMaxLength(20).IsUnicode(false);
            entity.Property(x => x.Label).HasMaxLength(200);
            entity.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId);
        });
        modelBuilder.Entity<AiModel>(entity =>
        {
            entity.ToTable("AiModels", "dbo"); entity.HasKey(x => x.Id);
            entity.Property(x => x.DisplayName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Provider).HasMaxLength(40).IsUnicode(false);
            entity.Property(x => x.ModelKey).HasMaxLength(150).IsRequired();
            entity.Property(x => x.Purpose).HasMaxLength(20).IsUnicode(false);
        });
        modelBuilder.Entity<AiConversation>(entity =>
        {
            entity.ToTable("AiConversations", "dbo"); entity.HasKey(x => x.Id);
            entity.Property(x => x.Title).HasMaxLength(200);
            entity.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId);
        });
        modelBuilder.Entity<AiMessage>(entity =>
        {
            entity.ToTable("AiMessages", "dbo"); entity.HasKey(x => x.Id);
            entity.Property(x => x.Role).HasMaxLength(20).IsUnicode(false);
            entity.Property(x => x.ModelName).HasMaxLength(100);
            entity.HasOne<AiConversation>().WithMany().HasForeignKey(x => x.ConversationId);
            entity.HasOne<AiModel>().WithMany().HasForeignKey(x => x.AiModelId);
        });
        modelBuilder.Entity<AiAnalysisRun>(entity =>
        {
            entity.ToTable("AiAnalysisRuns", "dbo"); entity.HasKey(x => x.Id);
            entity.Property(x => x.AnalysisType).HasMaxLength(40).IsUnicode(false);
            entity.Property(x => x.Status).HasMaxLength(20).IsUnicode(false);
            entity.Property(x => x.ErrorCode).HasMaxLength(100);
            entity.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId);
            entity.HasOne<AiModel>().WithMany().HasForeignKey(x => x.AiModelId);
        });
        modelBuilder.Entity<AiPlanGeneration>(entity =>
        {
            entity.ToTable("AiPlanGenerations", "dbo"); entity.HasKey(x => x.Id);
            entity.Property(x => x.PlanType).HasMaxLength(20).IsUnicode(false);
            entity.Property(x => x.Status).HasMaxLength(20).IsUnicode(false);
            entity.Property(x => x.ModelName).HasMaxLength(100);
            entity.Property(x => x.ErrorMessage).HasMaxLength(1000);
            entity.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId);
            entity.HasOne<AiConversation>().WithMany().HasForeignKey(x => x.ConversationId);
            entity.HasOne<PlanVersion>().WithMany().HasForeignKey(x => x.PlanVersionId);
            entity.HasOne<AiModel>().WithMany().HasForeignKey(x => x.AiModelId);
        });
        modelBuilder.Entity<SubscriptionPlan>(entity =>
        {
            entity.ToTable("SubscriptionPlans", "dbo");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Code).HasMaxLength(20).IsUnicode(false);
            entity.Property(x => x.MonthlyPrice).HasPrecision(10, 2);
        });
        modelBuilder.Entity<SpecialistProfile>(entity =>
        {
            entity.ToTable("SpecialistProfiles", "dbo");
            entity.HasKey(x => x.UserId);
            entity.HasOne<LiftUser>().WithOne().HasForeignKey<SpecialistProfile>(x => x.UserId);
            entity.Property(x => x.Specialty).HasMaxLength(120).IsRequired();
            entity.Property(x => x.Bio).HasMaxLength(1000);
        });
        modelBuilder.Entity<SpecialistCertificate>(entity =>
        {
            entity.ToTable("SpecialistCertificates", "dbo");
            entity.HasKey(x => x.Id);
            entity.HasOne<SpecialistProfile>().WithMany().HasForeignKey(x => x.SpecialistId);
        });
        modelBuilder.Entity<LiftNotification>(entity =>
        {
            entity.ToTable("Notifications", "dbo");
            entity.HasKey(x => x.Id);
            entity.HasOne<LiftUser>().WithMany().HasForeignKey(x => x.UserId);
            entity.Property(x => x.Type).HasMaxLength(40).IsUnicode(false);
            entity.Property(x => x.Title).HasMaxLength(160);
            entity.Property(x => x.Body).HasMaxLength(1000);
            entity.Property(x => x.TargetUrl).HasMaxLength(500);
        });
        modelBuilder.Entity<PromoCode>(entity =>
        {
            entity.ToTable("PromoCodes", "dbo");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Code).HasMaxLength(50).IsRequired();
            entity.HasIndex(x => x.Code).IsUnique();
            entity.Property(x => x.DiscountPercent).HasPrecision(5, 2);
        });
        modelBuilder.Entity<PromoCodePlan>(entity =>
        {
            entity.ToTable("PromoCodePlans", "dbo");
            entity.HasKey(x => new { x.PromoCodeId, x.PlanId });
            entity.HasOne<PromoCode>().WithMany().HasForeignKey(x => x.PromoCodeId);
            entity.HasOne<SubscriptionPlan>().WithMany().HasForeignKey(x => x.PlanId);
        });
        modelBuilder.Entity<LiftConversation>(entity =>
        {
            entity.ToTable("Conversations", "dbo");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Kind).HasMaxLength(20).IsUnicode(false);
            entity.Property(x => x.Status).HasMaxLength(20).IsUnicode(false);
            entity.Property(x => x.Subject).HasMaxLength(200);
        });
        modelBuilder.Entity<ConversationParticipant>(entity =>
        {
            entity.ToTable("ConversationParticipants", "dbo");
            entity.HasKey(x => new { x.ConversationId, x.UserId });
            entity.HasOne<LiftConversation>().WithMany().HasForeignKey(x => x.ConversationId);
            entity.HasOne<LiftUser>().WithMany().HasForeignKey(x => x.UserId);
        });
        modelBuilder.Entity<LiftMessage>(entity =>
        {
            entity.ToTable("Messages", "dbo");
            entity.HasKey(x => x.Id);
            entity.HasOne<LiftConversation>().WithMany().HasForeignKey(x => x.ConversationId);
            entity.HasOne<ConversationParticipant>().WithMany()
                .HasForeignKey(x => new { x.ConversationId, x.SenderId })
                .HasPrincipalKey(x => new { x.ConversationId, x.UserId });
        });
        modelBuilder.Entity<SpecialistAssignment>(entity =>
        {
            entity.ToTable("SpecialistAssignments", "dbo", table => table.UseSqlOutputClause(false));
            entity.HasKey(x => x.Id);
            entity.Property(x => x.SpecialistRole).HasMaxLength(20).IsUnicode(false);
            entity.Property(x => x.Status).HasMaxLength(20).IsUnicode(false);
            entity.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId);
            entity.HasOne<Subscription>().WithMany().HasForeignKey(x => x.SubscriptionId);
            entity.HasOne<SpecialistProfile>().WithMany().HasForeignKey(x => x.SpecialistId);
        });
        modelBuilder.Entity<SpecialistChangeRequest>(entity =>
        {
            entity.ToTable("SpecialistChangeRequests", "dbo");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Status).HasMaxLength(20).IsUnicode(false);
            entity.Property(x => x.Reason).HasMaxLength(1000);
            entity.Property(x => x.AdminNote).HasMaxLength(1000);
            entity.HasOne<SpecialistAssignment>().WithMany().HasForeignKey(x => x.AssignmentId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<SpecialistAssignment>().WithMany().HasForeignKey(x => x.ReplacementAssignmentId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<LiftUser>().WithMany().HasForeignKey(x => x.ReviewedBy).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<ContactMessage>(entity =>
        {
            entity.ToTable("ContactMessages", "dbo");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.FullName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Email).HasMaxLength(256).IsRequired();
            entity.Property(x => x.Address).HasMaxLength(180);
            entity.Property(x => x.Phone).HasMaxLength(40);
            entity.Property(x => x.Body).HasMaxLength(2000).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(20).IsUnicode(false);
        });
        modelBuilder.Entity<SpecialistGuidanceNote>(entity =>
        {
            entity.ToTable("SpecialistGuidanceNotes", "dbo");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Topic).HasMaxLength(80).IsRequired();
            entity.Property(x => x.Title).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Body).HasMaxLength(2000).IsRequired();
            entity.HasOne<SpecialistProfile>().WithMany().HasForeignKey(x => x.SpecialistId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<LiftMeeting>(entity =>
        {
            entity.ToTable("Meetings", "dbo");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Topic).HasMaxLength(200).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(20).IsUnicode(false);
            entity.Property(x => x.MeetingUrl).HasMaxLength(1000);
            entity.HasOne<SpecialistProfile>().WithMany().HasForeignKey(x => x.SpecialistId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<MeetingTimeRequest>(entity =>
        {
            entity.ToTable("MeetingTimeRequests", "dbo");
            entity.HasKey(x => x.MeetingId);
            entity.Property(x => x.Note).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.Status).HasMaxLength(20).IsUnicode(false);
            entity.HasOne<LiftMeeting>().WithMany().HasForeignKey(x => x.MeetingId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<CoachVideoGuide>(entity =>
        {
            entity.ToTable("CoachVideoGuides", "dbo");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.Exercise).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Steps).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.Cues).HasMaxLength(600).IsRequired();
            entity.Property(x => x.Mistakes).HasMaxLength(600).IsRequired();
            entity.Property(x => x.FileName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(32).IsUnicode(false).IsRequired();
            entity.Property(x => x.YouTubeUrl).HasMaxLength(300);
            entity.HasIndex(x => new { x.CoachId, x.CreatedAt });
            entity.HasOne<SpecialistProfile>().WithMany().HasForeignKey(x => x.CoachId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<CoachVideoGuideClient>(entity =>
        {
            entity.ToTable("CoachVideoGuideClients", "dbo");
            entity.HasKey(x => new { x.GuideId, x.ClientId });
            entity.HasIndex(x => x.ClientId);
            entity.HasOne<CoachVideoGuide>().WithMany().HasForeignKey(x => x.GuideId).OnDelete(DeleteBehavior.Cascade);
            entity.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<NutritionVideoGuide>(entity =>
        {
            entity.ToTable("NutritionVideoGuides", "dbo");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.MealName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Instructions).HasMaxLength(1000).IsRequired();
            entity.Property(x => x.FileName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.ContentType).HasMaxLength(32).IsUnicode(false).IsRequired();
            entity.Property(x => x.YouTubeUrl).HasMaxLength(300);
            entity.HasIndex(x => new { x.NutritionistId, x.ClientId, x.CreatedAt });
            entity.HasOne<SpecialistProfile>().WithMany().HasForeignKey(x => x.NutritionistId).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.NoAction);
        });
        modelBuilder.Entity<WorkoutPlanItem>(entity =>
        {
            entity.ToTable("WorkoutPlanItems", "dbo");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.ExerciseName).HasMaxLength(160).IsRequired();
            entity.Property(x => x.Reps).HasMaxLength(50);
            entity.Property(x => x.Instructions).HasMaxLength(1000);
            entity.HasOne<PlanVersion>().WithMany().HasForeignKey(x => x.PlanVersionId);
        });
        modelBuilder.Entity<PlanVersion>(entity =>
        {
            entity.ToTable("PlanVersions", "dbo");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PlanType).HasMaxLength(20).IsUnicode(false);
            entity.Property(x => x.Source).HasMaxLength(20).IsUnicode(false);
            entity.Property(x => x.Status).HasMaxLength(20).IsUnicode(false);
            entity.Property(x => x.Title).HasMaxLength(200);
            entity.Property(x => x.Notes).HasMaxLength(2000);
            entity.Property(x => x.ProteinGrams).HasPrecision(7, 2);
            entity.Property(x => x.CarbsGrams).HasPrecision(7, 2);
            entity.Property(x => x.FatGrams).HasPrecision(7, 2);
            entity.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId);
            entity.HasOne<LiftUser>().WithMany().HasForeignKey(x => x.CreatedBy).OnDelete(DeleteBehavior.NoAction);
            entity.HasOne<LiftUser>().WithMany().HasForeignKey(x => x.ReviewedBy).OnDelete(DeleteBehavior.NoAction);
            entity.HasIndex(x => new { x.ClientId, x.PlanType, x.VersionNumber }).IsUnique();
        });
        modelBuilder.Entity<NutritionPlanMeal>(entity =>
        {
            entity.ToTable("NutritionPlanMeals", "dbo");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.MealName).HasMaxLength(100).IsRequired();
            entity.Property(x => x.Description).HasMaxLength(1000);
            entity.HasOne<PlanVersion>().WithMany().HasForeignKey(x => x.PlanVersionId);
        });        modelBuilder.Entity<Subscription>(entity =>
        {
            entity.ToTable("Subscriptions", "dbo");
            entity.HasKey(x => x.Id);
            entity.Property(x => x.PriceAtStart).HasPrecision(10, 2);
            entity.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId);
            entity.HasOne<SubscriptionPlan>().WithMany().HasForeignKey(x => x.PlanId);
        });
        modelBuilder.Entity<BillingInvoice>(entity =>
        {
            entity.ToTable("BillingInvoices", "dbo"); entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.PaymentId).IsUnique(); entity.HasIndex(x => x.Number).IsUnique();
            entity.Property(x => x.Number).HasMaxLength(80);
            entity.Property(x => x.ClientName).HasMaxLength(200);
            entity.Property(x => x.ClientEmail).HasMaxLength(320);
            entity.Property(x => x.PlanName).HasMaxLength(200);
            entity.Property(x => x.Provider).HasMaxLength(40);
            entity.Property(x => x.TransactionReference).HasMaxLength(200);
            entity.Property(x => x.Amount).HasPrecision(10, 3);
            entity.Property(x => x.Currency).HasMaxLength(3);
        });
        modelBuilder.Entity<BillingInvoicePdf>(entity =>
        {
            entity.ToTable("BillingInvoicePdfs", "dbo"); entity.HasKey(x => x.InvoiceId);
        });
        modelBuilder.Entity<BillingEmail>(entity =>
        {
            entity.ToTable("BillingEmails", "dbo"); entity.HasKey(x => x.Id);
            entity.HasIndex(x => x.InvoiceId).IsUnique().HasFilter("[InvoiceId] IS NOT NULL");
            entity.Property(x => x.Recipient).HasMaxLength(320);
            entity.Property(x => x.Subject).HasMaxLength(200);
            entity.Property(x => x.LastError).HasMaxLength(100);
        });
        modelBuilder.Entity<SpecialistEarning>(entity =>
        {
            entity.ToTable("SpecialistEarnings", "dbo"); entity.HasKey(x => x.Id);
            entity.HasIndex(x => new { x.InvoiceId, x.SpecialistRole }).IsUnique();
            entity.Property(x => x.SpecialistRole).HasMaxLength(20);
            entity.Property(x => x.SharePercent).HasPrecision(5, 2);
            entity.Property(x => x.Amount).HasPrecision(10, 3);
            entity.Property(x => x.Currency).HasMaxLength(3);
        });
        modelBuilder.Entity<LiftPayment>(entity =>
        {
            entity.ToTable("Payments", "dbo"); entity.HasKey(x => x.Id);
            entity.Property(x => x.Provider).HasMaxLength(40).IsUnicode(false);
            entity.Property(x => x.ProviderPaymentId).HasMaxLength(200);
            entity.Property(x => x.Amount).HasPrecision(10, 2);
            entity.Property(x => x.Currency).HasMaxLength(3).IsUnicode(false);
            entity.Property(x => x.Status).HasMaxLength(20).IsUnicode(false);
            entity.HasOne<Subscription>().WithMany().HasForeignKey(x => x.SubscriptionId);
        });
        modelBuilder.Entity<LiftPaymentEvent>(entity =>
        {
            entity.ToTable("PaymentEvents", "dbo"); entity.HasKey(x => x.Id);
            entity.Property(x => x.Provider).HasMaxLength(40).IsUnicode(false);
            entity.Property(x => x.ProviderEventId).HasMaxLength(200);
            entity.Property(x => x.EventType).HasMaxLength(100);
            entity.Property(x => x.ProcessingStatus).HasMaxLength(20).IsUnicode(false);
            entity.Property(x => x.ErrorCode).HasMaxLength(100);
            entity.HasOne<LiftPayment>().WithMany().HasForeignKey(x => x.PaymentId);
        });
        modelBuilder.Entity<SubscriptionSpecialistSelection>(entity =>
        {
            entity.ToTable("SubscriptionSpecialistSelections", "dbo");
            entity.HasKey(x => new { x.SubscriptionId, x.SpecialistRole });
            entity.Property(x => x.SpecialistRole).HasMaxLength(20).IsUnicode(false);
            entity.HasOne<Subscription>().WithMany().HasForeignKey(x => x.SubscriptionId);
            entity.HasOne<SpecialistProfile>().WithMany().HasForeignKey(x => x.SpecialistId);
        });
    }
}

