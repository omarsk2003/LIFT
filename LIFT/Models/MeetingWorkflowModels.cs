using System.ComponentModel.DataAnnotations;

namespace LIFT.Models;

public sealed class MeetingTimeRequest
{
    public Guid MeetingId { get; set; }
    public DateTimeOffset ProposedStartsAt { get; set; }
    public string Note { get; set; } = "";
    public string Status { get; set; } = "pending";
}

public sealed class MeetingTimeRequestForm
{
    public Guid MeetingId { get; set; }
    [Required] public DateTimeOffset? ProposedStartsAt { get; set; }
    [Required, StringLength(1000)] public string Note { get; set; } = "";
}

public sealed record MeetingActionsVm(Guid Id, string Status, DateTimeOffset StartsAt, short DurationMinutes);
public sealed record MeetingRoomVm(string RoomName, string Topic, string DisplayName, string BackUrl);
