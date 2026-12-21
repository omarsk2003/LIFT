using LIFT.Models;
using Microsoft.Extensions.Caching.Memory;

namespace LIFT.Services;

// Temporary chat context is server-side, isolated per admin, and expires after inactivity.
public sealed class AdminAiChatStore(IMemoryCache cache, IWebHostEnvironment? environment = null)
{
    private readonly object gate = new();
    private string ConversationPath(Guid admin) => Path.Combine(environment?.ContentRootPath ?? AppContext.BaseDirectory, "App_Data", "AdminAiChats", admin.ToString("N") + ".json");
    private List<AdminAiConversation> Read(Guid admin)
    {
        var path = ConversationPath(admin);
        return File.Exists(path) ? System.Text.Json.JsonSerializer.Deserialize<List<AdminAiConversation>>(File.ReadAllText(path)) ?? [] : [];
    }
    private void Save(Guid admin, List<AdminAiConversation> conversations)
    {
        var path = ConversationPath(admin);
        Directory.CreateDirectory(Path.GetDirectoryName(path)!);
        var temporary = path + ".tmp";
        File.WriteAllText(temporary, System.Text.Json.JsonSerializer.Serialize(conversations));
        File.Move(temporary, path, true);
    }
    public IReadOnlyList<AdminAiConversation> List(Guid admin)
    {
        lock (gate) return Read(admin).OrderByDescending(x => x.UpdatedAt).Select(x => new AdminAiConversation { Id = x.Id, Title = x.Title, UpdatedAt = x.UpdatedAt }).ToArray();
    }
    public Guid Create(Guid admin)
    {
        lock (gate)
        {
            var conversations = Read(admin);
            var conversation = new AdminAiConversation();
            conversations.Add(conversation);
            Save(admin, conversations);
            return conversation.Id;
        }
    }
    public IReadOnlyList<AdminAiVm>? GetConversation(Guid admin, Guid conversation)
    {
        lock (gate) return Read(admin).FirstOrDefault(x => x.Id == conversation)?.Turns;
    }
    public bool AddToConversation(Guid admin, Guid conversation, AdminAiVm turn)
    {
        lock (gate)
        {
            var conversations = Read(admin);
            var chat = conversations.FirstOrDefault(x => x.Id == conversation);
            if (chat is null) return false;
            turn.History = [];
            turn.Conversations = [];
            chat.Turns.Add(turn);
            if (chat.Title == "New conversation" && !string.IsNullOrWhiteSpace(turn.Question))
                chat.Title = turn.Question.Length > 65 ? turn.Question[..65] + "…" : turn.Question;
            chat.UpdatedAt = DateTimeOffset.UtcNow;
            Save(admin, conversations);
            return true;
        }
    }
    private static string Key(Guid id) => "admin-ai-chat:" + id;
    public IReadOnlyList<AdminAiVm> Get(Guid id)
    {
        lock (gate) return cache.Get<List<AdminAiVm>>(Key(id))?.ToArray() ?? [];
    }
    public void Add(Guid id, AdminAiVm turn)
    {
        lock (gate)
        {
            var history = cache.Get<List<AdminAiVm>>(Key(id)) ?? [];
            turn.History = [];
            history.Add(turn);
            if (history.Count > 16) history.RemoveRange(0, history.Count - 16);
            cache.Set(Key(id), history, new MemoryCacheEntryOptions { SlidingExpiration = TimeSpan.FromHours(1) });
        }
    }
    public void CompleteDraft(Guid id, string token)
    {
        lock (gate)
        {
            var conversations = Read(id);
            foreach (var turn in conversations.SelectMany(x => x.Turns))
                if (turn.DraftToken == token) { turn.Draft = null; turn.DraftToken = null; }
            if (conversations.Count > 0) Save(id, conversations);
            foreach (var turn in cache.Get<List<AdminAiVm>>(Key(id)) ?? [])
                if (turn.DraftToken == token) { turn.Draft = null; turn.DraftToken = null; }
        }
    }
}
