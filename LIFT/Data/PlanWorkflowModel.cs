using LIFT.Models;
using Microsoft.EntityFrameworkCore;

namespace LIFT.Data;

internal static class PlanWorkflowModel
{
    public static void Configure(ModelBuilder model)
    {
        // Composite references prevent attaching another customer's plan, confirmation, or request.
        model.Entity<PlanVersion>().HasAlternateKey(x => new { x.Id, x.ClientId, x.PlanType });
        model.Entity<Subscription>().HasAlternateKey(x => new { x.Id, x.ClientId });
        model.Entity<PlanProfileConfirmation>(e =>
        {
            e.ToTable("PlanProfileConfirmations", "dbo", t =>
            {
                t.HasCheckConstraint("CK_PlanProfileConfirmations_Revision", "[ProfileRevision] >= 0");
                t.HasCheckConstraint("CK_PlanProfileConfirmations_Json", "ISJSON([SnapshotJson])=1 AND ISJSON([WorkoutContextJson])=1 AND ISJSON([NutritionContextJson])=1");
            }); e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.Id, x.ClientId });
            e.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.NoAction);
        });
        model.Entity<PlanRequest>(e =>
        {
            e.ToTable("PlanRequests", "dbo", t =>
            {
                t.HasCheckConstraint("CK_PlanRequests_Status", "[Status] IN ('" + string.Join("','", PlanRequestStatus.All) + "')");
                t.HasCheckConstraint("CK_PlanRequests_Required", "[RequiresWorkout]=1 OR [RequiresNutrition]=1");
                t.HasCheckConstraint("CK_PlanRequests_Operation", "LEN([OperationKey])>0");
                t.HasCheckConstraint("CK_PlanRequests_Period", "[Period] IS NULL OR [Period] IN ('daily','weekly')");
                t.HasCheckConstraint("CK_PlanRequests_Origin", "([IsLegacy]=1 AND [ProfileConfirmationId] IS NULL) OR " +
                    "([IsLegacy]=0 AND [ProfileConfirmationId] IS NOT NULL AND [SubscriptionId] IS NOT NULL AND [Period] IS NOT NULL AND " +
                    "(([PlanCode]='ai_coach' AND [RequiresWorkout]=1 AND [RequiresNutrition]=0) OR " +
                    "([PlanCode]='ai_nutritionist' AND [RequiresWorkout]=0 AND [RequiresNutrition]=1) OR " +
                    "([PlanCode]='premium' AND [RequiresWorkout]=1 AND [RequiresNutrition]=1)))");
            });
            e.HasKey(x => x.Id); e.HasAlternateKey(x => new { x.Id, x.ClientId });
            e.Property(x => x.PlanCode).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Period).HasMaxLength(10).IsUnicode(false);
            e.Property(x => x.Status).HasMaxLength(32).IsUnicode(false);
            e.Property(x => x.OperationKey).HasMaxLength(100).IsUnicode(false);
            e.Property(x => x.Version).IsRowVersion();
            e.HasIndex(x => new { x.ClientId, x.OperationKey }).IsUnique();
            e.HasOne<ClientProfile>().WithMany().HasForeignKey(x => x.ClientId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<PlanProfileConfirmation>().WithMany().HasForeignKey(x => new { x.ProfileConfirmationId, x.ClientId })
                .HasPrincipalKey(x => new { x.Id, x.ClientId }).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<Subscription>().WithMany().HasForeignKey(x => new { x.SubscriptionId, x.ClientId })
                .HasPrincipalKey(x => new { x.Id, x.ClientId }).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<PlanRequest>().WithMany().HasForeignKey(x => new { x.PreviousRequestId, x.ClientId })
                .HasPrincipalKey(x => new { x.Id, x.ClientId }).OnDelete(DeleteBehavior.NoAction);
        });
        model.Entity<PlanReviewDecision>(e =>
        {
            e.ToTable("PlanReviewDecisions", "dbo", t =>
            {
                t.HasCheckConstraint("CK_PlanReviewDecisions_Domain", "[Domain] IN ('workout','nutrition')");
                t.HasCheckConstraint("CK_PlanReviewDecisions_Decision", "[Decision] IN ('approve','reject','request_information','request_changes')");
                t.HasCheckConstraint("CK_PlanReviewDecisions_Reason", "[Decision]='approve' OR LEN(LTRIM(RTRIM([Reason])))>0");
                t.HasCheckConstraint("CK_PlanReviewDecisions_Json", "ISJSON([ContentJson])=1 AND ISJSON([ProfileContextJson])=1");
            }); e.HasKey(x => x.Id);
            e.HasAlternateKey(x => new { x.Id, x.PlanVersionId, x.ClientId, x.Domain });
            e.Property(x => x.Domain).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Decision).HasMaxLength(32).IsUnicode(false);
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.HasOne<PlanVersion>().WithMany().HasForeignKey(x => new { x.PlanVersionId, x.ClientId, x.Domain })
                .HasPrincipalKey(x => new { x.Id, x.ClientId, x.PlanType }).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<SpecialistProfile>().WithMany().HasForeignKey(x => x.SpecialistId).OnDelete(DeleteBehavior.NoAction);
        });
        model.Entity<PlanRequestComponent>(e =>
        {
            e.ToTable("PlanRequestComponents", "dbo", t =>
            {
                t.HasCheckConstraint("CK_PlanRequestComponents_Domain", "[Domain] IN ('workout','nutrition')");
                t.HasCheckConstraint("CK_PlanRequestComponents_Json", "ISJSON([ContentJson])=1 AND ISJSON([ProfileContextJson])=1");
            }); e.HasKey(x => new { x.RequestId, x.Domain });
            e.Property(x => x.Domain).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Version).IsRowVersion();
            e.HasOne<PlanRequest>().WithMany().HasForeignKey(x => new { x.RequestId, x.ClientId })
                .HasPrincipalKey(x => new { x.Id, x.ClientId }).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<PlanVersion>().WithMany().HasForeignKey(x => new { x.PlanVersionId, x.ClientId, x.Domain })
                .HasPrincipalKey(x => new { x.Id, x.ClientId, x.PlanType }).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<PlanReviewDecision>().WithMany().HasForeignKey(x => new { x.ApprovalId, x.PlanVersionId, x.ClientId, x.Domain })
                .HasPrincipalKey(x => new { x.Id, x.PlanVersionId, x.ClientId, x.Domain }).OnDelete(DeleteBehavior.NoAction);
        });
        model.Entity<PlanActivation>(e =>
        {
            e.ToTable("PlanActivations", "dbo", t =>
            {
                t.HasCheckConstraint("CK_PlanActivations_Acceptance", "([IsLegacy]=1 AND [AcceptedAt] IS NULL) OR ([IsLegacy]=0 AND [AcceptedAt] IS NOT NULL AND [AcceptedAt]=[ActiveFrom])");
                t.HasCheckConstraint("CK_PlanActivations_Time", "[ActiveTo] IS NULL OR [ActiveTo]>=[ActiveFrom]");
            }); e.HasKey(x => x.Id);
            e.HasIndex(x => x.ClientId).IsUnique().HasFilter("[ActiveTo] IS NULL");
            e.HasIndex(x => x.RequestId).IsUnique();
            e.HasOne<PlanRequest>().WithMany().HasForeignKey(x => new { x.RequestId, x.ClientId })
                .HasPrincipalKey(x => new { x.Id, x.ClientId }).OnDelete(DeleteBehavior.NoAction);
        });
        model.Entity<PlanChangeRequest>(e =>
        {
            e.ToTable("PlanChangeRequests", "dbo", t =>
            {
                t.HasCheckConstraint("CK_PlanChangeRequests_Scope", "[Scope] IN ('workout','nutrition','all')");
                t.HasCheckConstraint("CK_PlanChangeRequests_Reason", "LEN(LTRIM(RTRIM([Reason])))>0");
            }); e.HasKey(x => x.Id);
            e.Property(x => x.Scope).HasMaxLength(20).IsUnicode(false);
            e.Property(x => x.Reason).HasMaxLength(1000);
            e.HasOne<PlanRequest>().WithMany().HasForeignKey(x => new { x.RequestId, x.ClientId })
                .HasPrincipalKey(x => new { x.Id, x.ClientId }).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<PlanRequest>().WithMany().HasForeignKey(x => new { x.ReplacementRequestId, x.ClientId })
                .HasPrincipalKey(x => new { x.Id, x.ClientId }).OnDelete(DeleteBehavior.NoAction);
        });
        model.Entity<PlanWorkflowEvent>(e =>
        {
            e.ToTable("PlanWorkflowEvents", "dbo", t => t.HasCheckConstraint("CK_PlanWorkflowEvents_Operation", "LEN([OperationKey])>0")); e.HasKey(x => x.Id);
            e.Property(x => x.FromStatus).HasMaxLength(32).IsUnicode(false);
            e.Property(x => x.ToStatus).HasMaxLength(32).IsUnicode(false);
            e.Property(x => x.OperationKey).HasMaxLength(100).IsUnicode(false);
            e.HasIndex(x => new { x.RequestId, x.OperationKey }).IsUnique();
            e.HasOne<PlanRequest>().WithMany().HasForeignKey(x => x.RequestId).OnDelete(DeleteBehavior.NoAction);
            e.HasOne<LiftUser>().WithMany().HasForeignKey(x => x.ActorId).OnDelete(DeleteBehavior.NoAction);
        });
    }
}
