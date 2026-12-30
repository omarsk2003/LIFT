namespace LIFT.Models;

// The coach and the nutritionist share their pages; these are the few values those pages need from either role.
public sealed record SpecialistClientRow(Guid Id, string Name, string Email, string? Goal, string PlanStatus, DateTimeOffset AssignedAt)
{
    public bool NeedsPlan => PlanStatus != "approved";
    public string StatusText => PlanStatus switch
    {
        "approved" => "Plan published", "pending_review" => "Waiting for your review", "needs_review" => "Needs an update",
        "draft" => "Draft saved", "none" => "Needs a plan", _ => PlanStatus.Replace('_', ' ')
    };
}

public sealed record SpecialistOverviewVm(bool Coach, string Name, List<SpecialistClientRow> Clients, int PublishedPlans, int UpcomingMeetings, int UnreadMessages)
{
    public static SpecialistOverviewVm From(CoachDashboardVm x) => new(true, x.Name,
        x.Clients.Select(c => new SpecialistClientRow(c.ClientId, c.Name, c.Email, c.Goal, c.PlanStatus, c.AssignedAt)).ToList(), x.PublishedPlans, x.UpcomingMeetings, x.UnreadMessages);
    public static SpecialistOverviewVm From(NutritionistDashboardVm x) => new(false, x.Name,
        x.Clients.Select(c => new SpecialistClientRow(c.ClientId, c.Name, c.Email, c.Goal, c.PlanStatus, c.AssignedAt)).ToList(), x.PublishedPlans, x.UpcomingMeetings, x.UnreadMessages);
}

public sealed record SpecialistClientSideVm(bool Coach, SpecialistClientRow Client, bool HasPhoto, int? PublishedVersion, int Pending, List<(string Label, string? Value)> Facts);

public sealed record SpecialistMeetingsVm(List<(Guid Id, string Name)> Clients, List<NutritionMeetingVm> Meetings);
