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
Check(new() { Notes = "Training felt easier" }, true, "Weekly notes can be saved without measurements");
Check(new() { WeightKg = 78, BodyFatPercent = 20, MusclePercent = 38 }, true, "Weekly measurements accepted");
Check(new() { ProgressDate = LIFT.Services.ClientLocalDate.Today.AddDays(1), Notes = "Test" }, false, "Future dates rejected");
Check(new() { ProgressDate = default, Notes = "Test" }, false, "Missing dates rejected");
Check(new() { ProgressDate = new(1, 1, 2), Notes = "Test" }, false, "Weekly date range cannot underflow");
Check(new(), false, "Empty progress rejected");
Check(new() { BodyFatPercent = 20, Notes = "Test" }, false, "Body composition requires weight");
Check(new() { WeightKg = 501 }, false, "Out-of-range measurements rejected");
Console.WriteLine($"{checks} progress checks passed.");
