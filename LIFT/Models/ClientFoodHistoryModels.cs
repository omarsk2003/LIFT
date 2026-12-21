using System.ComponentModel.DataAnnotations;

namespace LIFT.Models;

public sealed class ClientFoodHistoryForm
{
    public Guid? Id { get; set; }
    public DateOnly Day { get; set; }
    [Required, StringLength(2000)] public string Description { get; set; } = "";
    [Range(0, 10000)] public int? Calories { get; set; }
    [Range(0, 1000)] public decimal? Protein { get; set; }
    [Range(0, 1000)] public decimal? Carbs { get; set; }
    [Range(0, 1000)] public decimal? Fat { get; set; }
}

public sealed record ClientFoodHistoryEntry(ClientFoodEntry Food, bool FromPlan);
public sealed record ClientFoodHistoryVm(DateOnly Day, DateOnly Today, IReadOnlyList<ClientFoodHistoryEntry> MonthEntries)
{
    public IReadOnlyList<ClientFoodHistoryEntry> DayEntries => MonthEntries.Where(x => x.Food.Day == Day).ToArray();
}
