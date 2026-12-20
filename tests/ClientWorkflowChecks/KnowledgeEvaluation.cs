using LIFT.Models;
using LIFT.Services;

internal static class KnowledgeEvaluation
{
    public static async Task Run(string[] args)
    {
        if (args.Length != 2) throw new ArgumentException("Pass the local knowledge directory.");
        var knowledge = new ClientKnowledge(args[1]);
        var literalRice = knowledge.Retrieve("رز أبيض مطبوخ", ["pushups"], "workout");
        if (literalRice.Foods is not [{ Id: 2708403, KcalPer100g: 129 }] || literalRice.Exercises.Length != 0)
            throw new InvalidOperationException("The original Arabic request must override an unrelated model classification.");
        var literalRow = knowledge.Retrieve("سحب بالدامبل", ["chicken breast"], "nutrition");
        if (literalRow.Exercises is not [{ Id: "One-Arm_Dumbbell_Row", Equipment: "dumbbell" }] || literalRow.Foods.Length != 0)
            throw new InvalidOperationException("Exercise lookup must match the user's equipment and avoid irrelevant food.");
        Console.WriteLine("PASS literal Arabic requests override unrelated translated queries.");
        using var http = new HttpClient { BaseAddress = new Uri("http://127.0.0.1:11434/"), Timeout = TimeSpan.FromMinutes(3) };
        var ollama = new OllamaClient(http);
        var samples = new[]
        {
            "كم سعرة حرارية وبروتين في 100 غرام من شوربة العدس المطبوخة؟",
            "كم سعرة حرارية في 100 غرام رز أبيض مطبوخ، وكم وزن الكوب حسب بياناتك؟",
            "كيف أعمل السحب بالدامبل بإيد واحدة؟ شو العضلات الأساسية ووضعية الظهر؟"
        };
        foreach (var question in samples)
        {
            var route = await ClientAiRouting.ClassifyAsync(ollama, "gemma4:12b", question, new ClientAiWorkflowState(), null, CancellationToken.None);
            var evidence = knowledge.Retrieve(question, route.KnowledgeQueries, route.KnowledgeDomain ?? route.Context);
            if (!evidence.HasRecords) throw new InvalidOperationException("No reference records for the evaluation question.");
            Console.WriteLine($"QUESTION: {question}");
            Console.WriteLine($"LOOKUP: {route.KnowledgeDomain} | {string.Join(", ", route.KnowledgeQueries ?? [])}");
            foreach (var food in evidence.Foods) Console.WriteLine($"FDC {food.Id}: {food.Name}, kcal={food.KcalPer100g}, protein={food.ProteinPer100g}");
            foreach (var exercise in evidence.Exercises) Console.WriteLine($"Exercise {exercise.Id}: {exercise.Name}, muscles={string.Join(",", exercise.Muscles)}");
            const string system = "You are LIFT's client assistant. Answer clearly in Arabic, using the user's question. Give a concise answer (at most 5 sentences).";
            var baseline = await ollama.ChatAsync("gemma4:12b", [new("system", system), new("user", question)], null, 650, CancellationToken.None, 8192);
            var grounded = await ollama.ChatAsync("gemma4:12b", [new("system", system),
                new("system", ClientKnowledgePrompt.Instructions + "\n" + ClientAiConversationContext.BoundedRecords(evidence.ToReference(), 3500)),
                new("user", question)], null, 650, CancellationToken.None, 8192);
            Console.WriteLine($"BASELINE: {baseline}");
            Console.WriteLine($"GROUNDED: {grounded}");
        }
    }
}
