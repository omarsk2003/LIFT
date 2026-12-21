namespace LIFT.Models;

public sealed record AdminAiChartVm(string Title, string Caption, IReadOnlyList<string> Labels,
    IReadOnlyList<decimal> Values, string Unit = "");
