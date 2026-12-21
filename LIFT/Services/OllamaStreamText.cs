using System.Text;

namespace LIFT.Services;

// Handles reasoning tags even when Ollama splits them across NDJSON chunks.
public sealed class OllamaStreamText
{
    private string pending = "";
    private bool thinking;

    public string Append(string text)
    {
        pending += text;
        var visible = new StringBuilder();
        while (pending.Length > 0)
        {
            if (thinking)
            {
                var end = pending.IndexOf("</think>", StringComparison.OrdinalIgnoreCase);
                if (end < 0) { pending = pending[^Math.Min(7, pending.Length)..]; break; }
                pending = pending[(end + 8)..]; thinking = false;
            }
            else if (pending.StartsWith("<think>", StringComparison.OrdinalIgnoreCase))
            {
                pending = pending[7..]; thinking = true;
            }
            else if ("<think>".StartsWith(pending, StringComparison.OrdinalIgnoreCase)) break;
            else { visible.Append(pending[0]); pending = pending[1..]; }
        }
        return visible.ToString();
    }

    public string Finish()
    {
        if (thinking) throw new InvalidDataException("AI returned incomplete reasoning without a final answer.");
        var tail = pending;
        pending = "";
        return tail;
    }
}
