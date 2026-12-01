using LIFT.Models;
using LIFT.Services;

var count = 0;
void Check(bool condition, string name) { if (!condition) throw new Exception(name); count++; Console.WriteLine("PASS " + name); }
var p = new ClientProfile { BirthDate = new(1996,12,1), HeightCm = 180, StartingWeightKg = 80, ActivityLevel = "moderate" };
var day = new DateOnly(2026,12,1);
var targets = ClientAiNutritionPolicy.Estimate(p, 80, "male", true, day)!;
Check(targets.Calories == 2760, "maintenance formula is deterministic");
Check(ClientAiNutritionPolicy.ValidTargets(targets), "calculated macros match calories");
Check(ClientAiNutritionPolicy.Estimate(p,80,null,true,day) is null, "no sex inference");
Check(ClientAiNutritionPolicy.Estimate(p,80,"male",null,day) is null, "no health status inference");
Check(ClientAiNutritionPolicy.Estimate(p,80,"male",false,day) is null, "medical case blocked");
p.BirthDate = new(2012,1,1);
Check(ClientAiNutritionPolicy.Estimate(p,80,"male",true,day) is null, "minor estimate blocked");
Check(!ClientAiNutritionPolicy.ValidTargets(new(2000,10,10,10,"test")), "contradictory targets rejected");
var meals = Enumerable.Range(1,3).Select(i => new AiMealDraft { Day=1,Name="Meal",Description="Quantities",Protein=targets.Protein/3,Carbs=targets.Carbs/3,Fat=targets.Fat/3 }).ToList();
Check(ClientAiNutritionPolicy.ValidMeals(meals,1,targets), "balanced daily meals accepted");
Check(!ClientAiNutritionPolicy.ValidMeals(meals,7,targets), "missing weekly days rejected");
meals[0].Protein=0;
Check(!ClientAiNutritionPolicy.ValidMeals(meals,1,targets), "macro imbalance rejected");
Check(ClientAiWorkflow.Summary(targets,[new ClientFoodEntry {Description="Unknown meal"}],true).Contains("لا يمكن حساب"),"unknown intake never gets an exact remaining allowance");
Check(ClientAiWorkflow.Summary(targets,[new ClientFoodEntry {Calories=400}],false).Contains("2360"),"remaining calories computed by server");
var under = new List<AiMealDraft> {
 new(){Day=1,Name="A",Description="100g ingredients",Protein=18,Carbs=65,Fat=20},
 new(){Day=1,Name="B",Description="100g ingredients",Protein=35,Carbs=60,Fat=18},
 new(){Day=1,Name="C",Description="100g ingredients",Protein=28,Carbs=60,Fat=15}};
var fitted=ClientAiNutritionPolicy.FitPortions(under,1,new(2000,100,250,66.67m,"test"));
Check(ClientAiNutritionPolicy.ValidMeals(fitted,1,new(2000,100,250,66.67m,"test")),"portion scaling preserves nutrient ratios and meets target");
Check(fitted.All(x=>x.Description.Contains("multiply ALL")),"scaled ingredient portions are disclosed");
Check(under[0].Protein==18,"portion fitting does not mutate original meal");
Console.WriteLine($"{count} policy checks passed.");

