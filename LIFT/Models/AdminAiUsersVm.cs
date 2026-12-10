namespace LIFT.Models;

public sealed record AdminAiUserRow(Guid Id, string Name, string Email, string Role, string Status, DateTimeOffset JoinedAt);
public sealed record AdminAiUsersVm(IReadOnlyList<string> Roles, int Total, int Active, int Page, int Pages,
    IReadOnlyList<AdminAiUserRow> Rows);
