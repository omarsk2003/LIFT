using LIFT.Services;

var count = 0;
void Check(bool result, string name) { if (!result) throw new Exception(name); count++; Console.WriteLine("PASS " + name); }
Check(SpecialistRecommendationPolicy.Evaluate("Lose weight", "Weight loss and healthy eating").Score > 0, "weight loss synonyms match stated specialty");
Check(SpecialistRecommendationPolicy.Evaluate("Build muscle", "Hypertrophy and bodybuilding").Score > 0, "muscle goal matches hypertrophy");
Check(SpecialistRecommendationPolicy.Evaluate("Build strength", "Sports nutrition").Score > 0, "nutrition specialty matches strength goal");
Check(SpecialistRecommendationPolicy.Evaluate("Lose weight", "خسارة الوزن والتغذية المتوازنة").Score > 0, "Arabic specialty matches weight loss goal");
Check(SpecialistRecommendationPolicy.Evaluate("Lose weight", "Strength training").Score == 0, "unrelated specialty is not recommended");
Check(SpecialistRecommendationPolicy.Evaluate("", "Weight loss").Reason is null, "missing goal has no recommendation");
Check(SpecialistRecommendationPolicy.Evaluate("Other", "General fitness").Score == 0, "unspecified goal does not invent a match");
Check(SpecialistRecommendationPolicy.Evaluate("Improve fitness", "Fitnessless services").Score == 0, "partial word does not create false match");
Check(SpecialistRecommendationPolicy.Evaluate("Build muscle", "Sports nutrition").Reason!.Contains("Build muscle"), "reason explains the client's actual goal");
Console.WriteLine($"{count} recommendation checks passed.");
