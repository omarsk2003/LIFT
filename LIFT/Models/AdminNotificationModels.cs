namespace LIFT.Models;

public sealed record AdminNoticeVm(Guid Id, string Type, string Group, string Title, string Name, string Text, string Url,
    DateTimeOffset At, bool Waiting, bool Unread);
public sealed record AdminNotificationsVm(IReadOnlyList<AdminNoticeVm> Items, string Filter, int Page, int Pages, int Total, int Unread,
    IReadOnlyDictionary<string, int> Counts);
