using System.Text.Json;
using LIFT.Services;

/// <summary>The admin assistant's figures must come from the supplied database rows, never from the model.</summary>
static class AdminDataChecks
{
    static readonly DateTimeOffset Day = new(2026, 12, 10, 9, 0, 0, TimeSpan.Zero);
    static readonly List<object?[]> Payments =
    [
        ["Omar Ali", "omar@example.test", "Premium", 50m, "USD", "succeeded", "paypal", Day],
        ["Omar Ali", "omar@example.test", "AI", 20m, "USD", "failed", "paypal", Day.AddDays(-40)],
        ["Sara Omar", "sara@example.test", "Premium", 30.5m, "JOD", "succeeded", "cliq", Day.AddDays(-40)],
        ["Lina", "lina@example.test", "AI", 10m, "USD", "succeeded", "paypal", Day.AddDays(2)]
    ];
    static AdminAiQuery Q(string dataset, string rest = "") => AdminAiQuery.Parse("{\"kind\":\"data\",\"dataset\":\"" + dataset + "\"" + (rest == "" ? "" : "," + rest.Replace('\'', '"')) + "}");
    static bool Throws(Action act) { try { act(); return false; } catch (Exception e) when (e is InvalidDataException or JsonException) { return true; } }

    public static void Run(Action<bool, string> check)
    {
        var paid = "'filters':[{'column':'status','test':'is','value':'succeeded'}]";
        var total = Q("payments", paid + ",'calculate':'sum','of':'amount'").Run(Payments, false);
        check(total.Answer.Contains("60 USD") && total.Answer.Contains("30.5 JOD") && !total.Answer.Contains("90.5"), "Totals exclude failed payments and never mix currencies");
        var per = Q("payments", paid + ",'calculate':'sum','of':'amount','per':'client'").Run(Payments, true);
        check(per.Table.Rows.Count == 3 && per.Table.Rows[0].SequenceEqual(new[] { "Omar Ali", "50 USD" }), "Per-client totals are ordered by amount");
        var months = Q("payments", "'filters':[],'calculate':'count','per':'date'").Run(Payments, false);
        check(months.Table.Rows.Select(x => string.Join("=", x)).SequenceEqual(new[] { "2026-10=2", "2026-12=2" }) || months.Table.Rows[0][0] == "2026-10", "Dates are grouped by month in time order");
        check(Q("payments", "'filters':[{'column':'client','test':'is','value':'omar ali'}]").Run(Payments, false).Table.Total == 2, "A full name selects only that person");
        check(Q("payments", "'filters':[{'column':'client','test':'is','value':'Omar'}]").Run(Payments, false).Table.Total == 3, "A partial name shows every match");
        check(Q("payments", "'filters':[{'column':'date','test':'from','value':'2026-12-10'},{'column':'date','test':'until','value':'2026-12-12'}]").Run(Payments, false).Table.Total == 2, "Date limits include both days");
        var none = Q("payments", "'filters':[{'column':'client','test':'is','value':'Nobody'}],'calculate':'sum','of':'amount'").Run(Payments, false);
        check(none.Table.Total == 0 && none.Table.Rows.Count == 0 && none.Answer.Contains("no matching records"), "No records gives a plain answer without a figure");
        check(Throws(() => Q("payments", "'filters':[{'column':'status','test':'is','value':'paid'}]").Run(Payments, false)), "An unknown status is corrected instead of reported as empty");
        check(Throws(() => Q("payments", "'filters':[{'column':'password','test':'is','value':'x'}]").Run(Payments, false)), "Unknown columns are refused");
        check(Throws(() => Q("payments", "'filters':[{'column':'date','test':'from','value':'last month'}]").Run(Payments, false)), "Unreadable dates are refused");
        check(Throws(() => Q("passwords")), "Unknown datasets are refused");

        List<object?[]> specialists =
        [
            ["Sarah", "s@example.test", "coach", "active", "Strength", 5m, 3m, 10m, true, 1m, Day],
            ["Lina", "l@example.test", "coach", "active", "Cardio", 2m, 3m, 8m, true, 0m, Day],
            ["Maya", "m@example.test", "nutritionist", "active", "Diet", null, 4m, 8m, false, 0m, Day]
        ];
        var busiest = Q("specialists", "'filters':[{'column':'role','test':'is','value':'coach'}],'calculate':'none','sort':'active_clients','descending':true,'limit':1,'show':['name','active_clients']").Run(specialists, false);
        check(busiest.Table.Rows.Count == 2 && busiest.Table.Columns.Count == 2, "A shared first place shows everyone who holds it");
        var highest = Q("specialists", "'filters':[],'calculate':'highest','of':'active_clients','per':'name','limit':1").Run(specialists, false);
        check(highest.Table.Rows.Count == 1 && highest.Answer.StartsWith("Maya:", StringComparison.Ordinal), "The highest value names its owner");

        List<object?[]> clients =
        [
            ["Omar", "a@example.test", "active", "Premium", "Sarah", null, null, 80m, -2m, new DateOnly(2026, 12, 9), Day],
            ["Omar", "b@example.test", "active", null, null, null, null, null, null, null, Day],
            ["Rami", "c@example.test", "active", null, "", null, null, null, null, new DateOnly(2026, 11, 1), Day]
        ];
        check(Q("clients", "'filters':[{'column':'coach','test':'empty','value':null}]").Run(clients, false).Table.Total == 2, "Clients without a coach are found");
        check(Q("clients", "'filters':[{'column':'last_activity','test':'less_than','value':'2026-12-01'}]").Run(clients, false).Table.Total == 2, "Clients who never logged count as inactive");
        check(Q("clients", "'filters':[{'column':'name','test':'is','value':'Omar'}],'show':['name','coach']").Run(clients, true).Table.Columns.Contains("الإيميل"), "People who share a name are told apart by email");
        check(JsonSerializer.Deserialize<LIFT.Models.AdminAiVm>(JsonSerializer.Serialize(new LIFT.Models.AdminAiVm { Table = per.Table }))!.Table!.Rows[0][1] == "50 USD", "Saved conversations keep their table");
        check(AdminAiData.Sets.All(x => x.Columns.All(c => !c.Key.Contains("password") && !c.Key.Contains("health") && !c.Key.Contains("injur"))), "Passwords and health notes are not readable");

        foreach (var plain in new[] { "كم عدد العملاء", "اعرضلي الكوتشات والأخصائيات", "List coaches", "Show me the platform statistics", "How many clients do we have?" })
            check(AdminAiPlainRequest.Is(plain), "Plain listing: " + plain);
        foreach (var specific in new[] { "مين الكوتش تبع عمر؟", "Which coach has the most clients?", "كم دفع كل عميل هالشهر", "clients without a coach", "How many pending specialists?" })
            check(!AdminAiPlainRequest.Is(specific), "Looked up in the database: " + specific);
    }
}
