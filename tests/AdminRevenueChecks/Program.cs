using LIFT.Services;
var now = new DateTimeOffset(2026,12,4,12,0,0,TimeSpan.Zero);
var rows = AdminRevenue.Calculate(new RevenuePayment[] {
    new(10,"USD","succeeded",new DateTimeOffset(2024,2,29,0,0,0,TimeSpan.Zero)),
    new(20,"USD","succeeded",now.AddMinutes(-1)),
    new(5,"USD","succeeded",now.AddMinutes(-2)),
    new(7,"JOD","succeeded",now.AddMinutes(-1)),
    new(999,"USD","pending",now),new(999,"USD","failed",now),
    new(999,"USD","succeeded",null),new(999,"USD","succeeded",now.AddDays(1)),
    new(3,"USD","succeeded",new DateTimeOffset(2026,1,1,1,0,0,TimeSpan.FromHours(3)))
}, now);
void Check(bool ok,string name){if(!ok)throw new Exception(name);Console.WriteLine("PASS: "+name);}
Check(rows.Single(x=>x.Year==2024&&x.Month==2&&x.Currency=="USD").Daily.Count==29,"Leap year and historical years");
Check(rows.Single(x=>x.Year==2026&&x.Month==12&&x.Currency=="USD").Total==25,"Confirmed payments only; multiple payments accumulate");
Check(rows.Single(x=>x.Year==2026&&x.Month==12&&x.Currency=="JOD").Total==7,"Currencies remain separate");
Check(rows.Single(x=>x.Year==2025&&x.Month==12&&x.Currency=="USD").Total==3,"UTC year boundary");
Check(rows.Where(x=>x.Year==2026&&x.Currency=="USD").Sum(x=>x.Total)==25,"Annual total equals monthly totals");
Check(rows.Count(x=>x.Year==2024&&x.Currency=="USD")==12,"Full calendar years include zero months");
var empty=AdminRevenue.Calculate(Array.Empty<RevenuePayment>(),now);
Check(empty.Count==24&&empty.Sum(x=>x.Total)==0,"Empty database renders current year without artificial revenue");
var updated=AdminRevenue.Calculate(new[]{new RevenuePayment(42,"USD","succeeded",now)},now);
Check(updated.Single(x=>x.Month==12&&x.Currency=="USD").Total==42,"A newly confirmed subscription payment appears on next calculation");
bool Valid(object model) => System.ComponentModel.DataAnnotations.Validator.TryValidateObject(model, new(model), new List<System.ComponentModel.DataAnnotations.ValidationResult>(), true);
var edit = new LIFT.Models.AdminSpecialistEditForm { UserId=Guid.NewGuid(), FullName="Demo Specialist", Email="demo@example.test", Specialty="Strength", Capacity=8, Status="active", ExperienceYears=5 };
Check(Valid(edit),"Valid specialist update accepted");
edit.Capacity=9; Check(!Valid(edit),"Specialist capacity capped at 8"); edit.Capacity=8;
edit.Status="admin"; Check(!Valid(edit),"Account status cannot be changed to an unsupported value"); edit.Status="active";
edit.Email="invalid"; Check(!Valid(edit),"Invalid specialist email rejected"); edit.Email="demo@example.test";
edit.ExperienceYears=61; Check(!Valid(edit),"Invalid experience rejected");
Check(!Valid(new LIFT.Models.AdminPlanStatusForm { PlanId=0 }),"Invalid plan ID rejected");

var existingId=Guid.NewGuid();var newId=Guid.NewGuid();
var subs=new RevenueSubscription[]{new(existingId,40,"USD","active",now.AddMonths(-1),"premium"),new(newId,21,"JOD","pending",now,"ai_coach"),new(Guid.NewGuid(),99,"USD","active",now,"free"),new(Guid.NewGuid(),10,"USD","cancelled",now,"ai"),new(Guid.NewGuid(),12,"USD","active",now.AddDays(1),"ai")};
var assumed=AdminRevenue.FromSubscriptions(subs,Array.Empty<RevenuePayment>(),now);
Check(assumed.Where(x=>x.Currency=="USD").Sum(x=>x.Total)==40,"Existing paid subscriptions count without a gateway record");
Check(assumed.Single(x=>x.Year==2026&&x.Month==12&&x.Currency=="JOD").Total==21,"New pending paid subscription counts under dashboard assumption");
var reconciled=AdminRevenue.FromSubscriptions(subs,new[]{new RevenuePayment(35,"USD","succeeded",now,existingId)},now);
Check(reconciled.Where(x=>x.Currency=="USD").Sum(x=>x.Total)==35,"Recorded payment supersedes assumed subscription value without double counting");
Check(empty.Any(x=>x.Currency=="JOD"),"Jordanian dinar always available even without payments");

var mixed = AdminRevenue.Calculate(new[]{new RevenuePayment(100,"USD","succeeded",now.AddDays(-1)),new RevenuePayment(70.9m,"JOD","succeeded",now)},now);
var display = AdminRevenue.ForDisplay(mixed);
var dollars = display.Single(x=>x.Year==2026&&x.Month==12&&x.Currency=="USD");
var dinars = display.Single(x=>x.Year==2026&&x.Month==12&&x.Currency=="JOD");
Check(dollars.Total==200m && dinars.Total==141.8m,"Both display currencies include every USD and JOD entry");
Check(dollars.Daily.Count(x=>x>0)==2 && dinars.Daily.Count(x=>x>0)==2,"Currency switch preserves transaction dates and nonzero bars");
Check(dollars.Daily.Zip(dinars.Daily).All(pair=>Math.Abs(pair.First*AdminRevenue.UsdToJod-pair.Second)<0.00000001m),"Every bar converts using the same reporting rate");
Check(dollars.Total==dollars.Daily.Sum()&&dinars.Total==dinars.Daily.Sum(),"Converted totals equal the daily chart totals");
Check(mixed.Single(x=>x.Month==12&&x.Currency=="USD").Total==100m,"Display conversion never changes original revenue entries");

Check(!Valid(new LIFT.Models.AdminAiQuickForm { Action="create_client" }),"Quick client action requires the admin's own name and email");
Check(!Valid(new LIFT.Models.AdminAiQuickForm { Action="create_promo" }),"Quick promo action cannot invent code or discount");
Check(Valid(new LIFT.Models.AdminAiQuickForm { Action="statistics" }),"Statistics shortcut needs no made-up input");
Check(!Valid(new LIFT.Models.AdminAiQuickForm { Action="delete_user" }),"Quick action whitelist rejects unsupported operations");
Check(!Valid(new LIFT.Models.AdminAiQuickForm { Action="create_coach",FullName="Test Specialist",Email="test@example.test" }),"Specialist shortcut requires a specialty");
Check(!Valid(new LIFT.Models.AdminAiQuickForm { Action="create_promo",Code="AB",DiscountPercent=100 }),"Invalid promo code and percentage rejected before review");
Check(Valid(new LIFT.Models.AdminAiQuickForm { Action="create_client",FullName="Test Client",Email="test@example.test" }),"Valid admin-entered client details accepted for review");

Check(AdminStatisticsRequest.Focus("اعرض احصائية الإيرادات") == "revenue", "Arabic revenue request selects a chart");
Check(AdminStatisticsRequest.Focus("Show client growth chart") == "growth", "Growth request selects growth charts");
Check(AdminStatisticsRequest.Focus("كم عدد العملاء") == "accounts", "Account count request selects account graphics");
Check(AdminStatisticsRequest.Focus("subscriptions distribution") == "subscriptions", "Plan distribution selects subscription charts");
Check(AdminStatisticsRequest.Focus("اعرض الاحصائيات") == "all", "General statistics request selects the visual dashboard");
Check(AdminStatisticsRequest.Focus("Create promo code with 20 percent") is null, "Creation request is not replaced with a statistics response");

var personA = new LIFT.Models.AdminAiPersonVm(Guid.NewGuid(),"Alex Test","alex@example.test","client");
var personB = new LIFT.Models.AdminAiPersonVm(Guid.NewGuid(),"Alex Test","alex2@example.test","client");
var personC = new LIFT.Models.AdminAiPersonVm(Guid.NewGuid(),"Alex Longer Test","longer@example.test","client");
var people = new[]{personA,personB,personC};
Check(AdminAiLookup.Kind("اعرض تقدم العميل alex@example.test")=="progress","Progress lookup routes before general charts");
foreach (var question in new[] { "How can I review a client's progress?", "كيف يمكنني رؤية تقدم العميل", "كيف اشوف تقدم العميل", "Can I view client progress?" })
{
    Check(AdminAiLookup.Kind(question) is null, "Progress guidance bypasses person lookup: " + question);
    Check(AdminAiSystemKnowledge.DirectAnswer(question) is { } answer && !answer.Contains("No matching person") && (answer.Contains("30") && answer.Contains("28")), "Progress guidance explains how to request stored records: " + question);
}
Check(AdminAiLookup.Kind("Show client progress for alex@example.test") == "progress", "Explicit progress request still resolves client data");
Check(AdminAiLookup.Kind("How can I view a coach's certificate?") is null, "Certificate how-to also bypasses person lookup");
foreach (var question in new[] { "ليش عدد العملاء قليل وكيف ممكن نحسنه؟", "حلل الإيرادات واقترح خطوات لتحسينها", "Compare clients and coaches and explain the difference", "Why is client progress slow?" })
{
    Check(AdminUserDirectory.RequestedRoles(question) is null, "Analytical question is not reduced to a directory: " + question);
    Check(AdminStatisticsRequest.Focus(question, "Show platform statistics") is null, "Analytical question is not reduced to a canned chart: " + question);
    Check(AdminAiLookup.Kind(question) is null, "Analytical question is not reduced to person lookup: " + question);
}
var contextTurns = Enumerable.Range(0, 9).Select(i => new LIFT.Models.AdminAiVm { Question = "Question " + i, Answer = "Answer " + i }).ToArray();
var modelMessages = AdminAiConversationContext.Messages("System instructions", "Explain the second suggestion", contextTurns);
Check(modelMessages.Count == 14 && modelMessages[0].Role == "system" && modelMessages[1].Content == "Question 3" && modelMessages[2].Content == "Answer 3" && modelMessages[^1].Content == "Explain the second suggestion", "Model receives bounded alternating history and the current question last");
Check(AdminAiConversationContext.Messages("System", "Current", [new() { Question = new string('x', 3000), Answer = new string('y', 3000) }]).Skip(1).Take(2).All(x => x.Content.Length == 1400), "Long history messages are bounded");
Check(AdminAiConversationContext.Messages("System", "Current", [new() { Error = "Unavailable" }]).Count == 2, "Empty failed replies do not add artificial model messages");
Check(AdminAiLookup.Kind("شهادة الكوتش بصيغة PDF")=="certificates","Arabic certificate request detected");
Check(AdminAiLookup.Match("progress ALEX@example.test",people).Single().Id==personA.Id,"Exact email resolves case-insensitively");
Check(AdminAiLookup.Match("progress missing@example.test Alex Test",people).Count==0,"Unknown email never falls back to another person's name");
Check(AdminAiLookup.Match("اعرض تقدم Alex Test",people).Count==2,"Duplicate full names require selection");
Check(AdminAiLookup.Match("show progress Alex Longer Test",people).Single().Id==personC.Id,"Full name resolves the intended account");
Check(AdminAiLookup.Match("show progress Alex",people).Count==3,"Partial names return choices rather than a guessed account");
Check(AdminAiLookup.Match("اعرض تقدم العميل",people).Count==0,"Missing identity never selects an arbitrary person");

using var chatCache = new Microsoft.Extensions.Caching.Memory.MemoryCache(new Microsoft.Extensions.Caching.Memory.MemoryCacheOptions());
var chatStore = new AdminAiChatStore(chatCache); var adminA=Guid.NewGuid();var adminB=Guid.NewGuid();
chatStore.Add(adminA,new LIFT.Models.AdminAiVm { Question="First",Answer="Reply" });
Check(chatStore.Get(adminA).Count==1&&chatStore.Get(adminB).Count==0,"Chat history isolated by administrator");
for(var i=0;i<20;i++)chatStore.Add(adminA,new LIFT.Models.AdminAiVm { Question=i.ToString() });
Check(chatStore.Get(adminA).Count==16&&chatStore.Get(adminA)[^1].Question=="19","Chat retains bounded ordered history");
var chatDraft=new LIFT.Models.AdminAiVm { Draft=new(){Action="create_promo"},DraftToken="single-use" };chatStore.Add(adminA,chatDraft);chatStore.CompleteDraft(adminA,"single-use");
Check(chatStore.Get(adminA)[^1].Draft is null,"Consumed draft removed from future chat renderings");
var savedAdmin = Guid.NewGuid();
var firstChat = chatStore.Create(savedAdmin);
var secondChat = chatStore.Create(savedAdmin);
Check(chatStore.AddToConversation(savedAdmin, firstChat, new() { Question = "Revenue overview", Answer = "First reply" }), "Can append to selected conversation");
Check(chatStore.AddToConversation(savedAdmin, secondChat, new() { Question = "Client progress" }), "Can start a separate conversation");
Check(chatStore.GetConversation(savedAdmin, firstChat)!.Single().Answer == "First reply" && chatStore.GetConversation(savedAdmin, secondChat)!.Count == 1, "Conversations retain independent context");
Check(chatStore.GetConversation(adminB, firstChat) is null && !chatStore.AddToConversation(adminB, firstChat, new()), "Other admins cannot read or append to a conversation");
var reloadedStore = new AdminAiChatStore(chatCache);
Check(reloadedStore.List(savedAdmin).Count == 2 && reloadedStore.List(savedAdmin).Any(x => x.Title == "Revenue overview"), "Conversation titles persist across store recreation");
for (var i = 0; i < 20; i++) reloadedStore.AddToConversation(savedAdmin, firstChat, new() { Question = i.ToString() });
Check(reloadedStore.GetConversation(savedAdmin, firstChat)!.Count == 21, "Saved conversations retain older messages beyond sixteen turns");
reloadedStore.AddToConversation(savedAdmin, secondChat, new() { Draft = new() { Action = "create_promo" }, DraftToken = "saved-draft" });
reloadedStore.CompleteDraft(savedAdmin, "saved-draft");
Check(new AdminAiChatStore(chatCache).GetConversation(savedAdmin, secondChat)![^1].Draft is null, "Completed drafts remain completed after restoring a conversation");
System.IO.File.Delete(System.IO.Path.Combine(AppContext.BaseDirectory, "App_Data", "AdminAiChats", savedAdmin.ToString("N") + ".json"));
var chatStats=new LIFT.Models.AdminDashboardVm(19,4,3,1,12,1,[],[],[],[],[],[],"",1,1,1,1,1,1);
var countAnswer=AdminStatisticsRequest.Reply("كم عدد الكوتشات في المنصه",chatStats,new Dictionary<string,int>{{"coach",5}});
Check(countAnswer.Contains("5")&&countAnswer.Contains("4")&&countAnswer.Contains("الكوتشات"),"Coach question receives explicit total and active counts in the reply");
Check(AdminStatisticsRequest.Focus("والاخصائيات؟", "كم عدد الكوتشات في المنصه")=="accounts","Short follow-up reuses statistics context");
Check(AdminStatisticsRequest.Focus("واحذف الكوتش", "كم عدد الكوتشات") is null,"Follow-up cannot override mutation handling");

Check(AdminUserDirectory.RequestedRoles("كم عدد الكوتشات")!.SequenceEqual(new[]{"coach"}),"Coach count selects coaches table");
Check(AdminUserDirectory.RequestedRoles("اعرض الاخصائيين")!.SequenceEqual(new[]{"nutritionist"}),"Specialist request selects nutritionists table");
Check(AdminUserDirectory.RequestedRoles("كم عدد الكوتشات والاخصائيين")!.Order().SequenceEqual(new[]{"coach","nutritionist"}.Order()),"Combined specialist request includes both roles");
Check(AdminUserDirectory.RequestedRoles("اعرض الكلاينت")!.SequenceEqual(new[]{"client"}),"Arabic client spelling selects clients table");
Check(AdminUserDirectory.RequestedRoles("اعرض كل المستخدمين")!.Length==4,"All users includes all platform roles");
Check(AdminUserDirectory.RequestedRoles("الاثنين مع بعض", "كم عدد الكوتشات")!.Length==2,"Both follow-up combines coaches and nutritionists");
Check(AdminUserDirectory.RequestedRoles("اعرض شهادة الكوتش") is null,"Certificate lookup retains its own response");
Check(AdminUserDirectory.RequestedRoles("اعرض تقدم العميل") is null,"Client progress remains graphical");
Check(AdminUserDirectory.RequestedRoles("احصائيات نمو العملاء") is null,"Growth statistics remain graphical");
Check(AdminUserDirectory.RequestedRoles("create coach") is null,"Account creation is not a user listing");
var directory = new LIFT.Models.AdminAiUsersVm(new[]{"coach","nutritionist"},8,7,1,1,[]);
Check(AdminAiSystemKnowledge.DirectAnswer("كيف يمكنني ان اضيف ادمن جديد") is { } guide && guide.Contains("Admin accounts") && guide.Contains("12") && !guide.Contains("نشطين"),"Admin creation guidance describes actual page and password rules without unrelated counts");
Check(AdminAiSystemKnowledge.DirectAnswer("أضف أدمن جديد") is null,"Explicit creation is not replaced by how-to guidance");
Check(AdminAiSystemKnowledge.IsHowTo("How do I suspend a coach?") && !AdminAiSystemKnowledge.IsHowTo("How many coaches?"),"How-to and count intents stay distinct");
Check(AdminUserDirectory.RequestedRoles("ما صلاحيات الكوتش؟") is null,"Permission questions do not render a user table");
Check(AdminAiConversationContext.ForRequest("Sara, sara@example.test", "كيف أضيف أدمن") is null,"Completed how-to does not become an implicit creation command");
Check(AdminAiConversationContext.ForRequest("كيف يمكنني ان اضيف ادمن جديد", "كم عدد الاخصائيين والكوتشات") is null,"New admin how-to does not inherit previous user counts");
Check(AdminUserDirectory.RequestedRoles("كيف أضيف الكوتش") is null,"How-to question is not a directory request");
Check(AdminStatisticsRequest.Focus("كيف يمكنني ان اضيف ادمن جديد") is null,"How-to question is not a statistics request");
Check(AdminAiConversationContext.ForRequest("كيف اغير السعر", "اضف عميل") is null,"Independent how-to drops earlier operation");
Check(AdminAiConversationContext.ForRequest("Sara, sara@example.test", "اضف عميل") is not null,"Missing creation details retain relevant context");
var directoryAnswer=AdminUserDirectory.Reply(directory,true);
Check(directoryAnswer.Contains("8")&&directoryAnswer.Contains("7")&&directoryAnswer.Contains("الجدول")&&!directoryAnswer.Contains("الرسم"),"Directory reply states total and active counts with table wording");
AdminDataChecks.Run(Check);
