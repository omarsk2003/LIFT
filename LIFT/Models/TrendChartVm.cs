namespace LIFT.Models;

/// <summary>Readings for the shared line chart, oldest first.</summary>
public sealed record TrendChartVm(string Label, string Unit, IReadOnlyList<(DateTimeOffset At, decimal Value)> Readings);
