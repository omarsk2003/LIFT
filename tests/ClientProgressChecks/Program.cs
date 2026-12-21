using System.ComponentModel.DataAnnotations;
using LIFT.Models;

var checks = 0;
void Check(ClientProgressForm form, bool expected, string name)
{
    var errors = new List<ValidationResult>();
    var valid = Validator.TryValidateObject(form, new(form), errors, true);
    if (valid != expected) throw new Exception($"{name}: {string.Join("; ", errors)}");
    Console.WriteLine($"PASS {name}");
    checks++;
}
Check(new() { WaterMl = 2500 }, true, "Daily water can be saved without measurements");
Check(new() { WaterMl = 0 }, true, "A daily total can be reset to zero");
Check(new() { Frequency = "weekly", Notes = "Training felt easier" }, true, "Weekly notes can be saved without measurements");
Check(new() { Frequency = "weekly", WeightKg = 78, BodyFatPercent = 20, MusclePercent = 38 }, true, "Weekly measurements accepted");
Check(new() { Frequency = "weekly", WaterMl = 500 }, false, "Weekly requests cannot modify daily water");
Check(new() { ProgressDate = DateOnly.FromDateTime(DateTime.UtcNow).AddDays(1), Notes = "Test" }, false, "Future dates rejected");
Check(new() { ProgressDate = default, Notes = "Test" }, false, "Missing dates rejected");
Check(new() { Frequency = "weekly", ProgressDate = new(1, 1, 2), Notes = "Test" }, false, "Weekly date range cannot underflow");
Check(new(), false, "Empty progress rejected");
Check(new() { BodyFatPercent = 20, Notes = "Test" }, false, "Body composition requires weight");
Check(new() { WaterMl = -1 }, false, "Negative water rejected");
Check(new() { WeightKg = 501 }, false, "Out-of-range measurements rejected");
Console.WriteLine($"{checks} progress checks passed.");
