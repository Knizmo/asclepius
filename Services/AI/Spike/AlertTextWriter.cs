using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace Asclepius.Services.AI.Spike;

/// <summary>
/// The message for an alert, and whether the LLM wrote it or the fallback template did.
/// Problem says why the template was used when a key was set but the call failed (null otherwise).
/// </summary>
public record AlertText(string Text, bool FromLlm, string? Problem = null);

/// <summary>
/// Step 7 of issue #4: the LLM only writes the words. The detection already happened.
/// Privacy: the prompt holds only the rule, the account id, the time window and a count.
/// It never holds patient names or medical data.
/// If the key is missing or the call fails or is slow, a fixed template is used, so an alert always has text.
/// </summary>
public sealed class AlertTextWriter(HttpClient http, string? apiKey, string model = "openai/gpt-oss-20b")
{
    private const string Url = "https://api.groq.com/openai/v1/chat/completions";
    private static readonly TimeSpan Timeout = TimeSpan.FromSeconds(5);

    private static readonly Dictionary<string, string> Meaning = new()
    {
        ["BULK_READ"] = "many patient records were read within a few minutes",
        ["EXPORT_SPREE"] = "several bulk export attempts in a short time",
        ["FAILED_LOGINS"] = "several failed logins in a few minutes",
        ["DENIED_SPREE"] = "several requests for records the user is not allowed to see",
        ["OFF_HOURS"] = "records were read at hours this user does not normally work",
        ["NEW_IP_VOLUME"] = "many records were read from an IP address this user has never used",
        ["ML_BURST"] = "the user read records much faster than their own normal pace",
        ["ML_LEAK"] = "the user read more patients assigned to other doctors than usual for one day",
    };

    public async Task<AlertText> WriteAsync(SpikeAlert alert)
    {
        string? problem = null;
        // Groq sometimes misses one call, so try twice before using the template.
        for (var attempt = 1; attempt <= 2 && !string.IsNullOrWhiteSpace(apiKey); attempt++)
        {
            try
            {
                var text = await AskModelAsync(alert);
                if (!string.IsNullOrWhiteSpace(text)) return new AlertText(text, true);
                problem = "the model returned an empty answer";
            }
            catch (Exception ex)
            {
                // Any failure (no network, 401/429/5xx, timeout, odd JSON) falls back to the template.
                problem = ex.Message;
            }
        }
        return new AlertText(Template(alert), false, problem);
    }

    private async Task<string?> AskModelAsync(SpikeAlert alert)
    {
        var body = JsonSerializer.Serialize(new
        {
            model,
            temperature = 0.2,
            reasoning_effort = "low",       // gpt-oss thinks before it answers; keep that short
            include_reasoning = false,      // we only want the final text
            max_completion_tokens = 1024,   // a cap, not a target: reasoning tokens may count against it
            messages = new object[]
            {
                new { role = "system", content = "You write short security alerts for a hospital medical-records system. " +
                    "Use only the facts you are given. Write 2 sentences at most: what happened, then what to check. " +
                    "Do not invent names, numbers or causes." },
                new { role = "user", content = Facts(alert) },
            },
        });

        using var request = new HttpRequestMessage(HttpMethod.Post, Url)
        {
            Content = new StringContent(body, Encoding.UTF8, "application/json"),
        };
        request.Headers.Authorization = new AuthenticationHeaderValue("Bearer", apiKey);

        using var cts = new CancellationTokenSource(Timeout);
        using var response = await http.SendAsync(request, cts.Token);
        if (!response.IsSuccessStatusCode)
        {
            var error = await response.Content.ReadAsStringAsync(cts.Token);
            throw new HttpRequestException($"HTTP {(int)response.StatusCode}: {error[..Math.Min(300, error.Length)]}");
        }

        using var doc = JsonDocument.Parse(await response.Content.ReadAsStringAsync(cts.Token));
        return doc.RootElement.GetProperty("choices")[0].GetProperty("message").GetProperty("content").GetString()?.Trim();
    }

    private static string Facts(SpikeAlert a) =>
        $"Rule: {a.Rule} ({MeaningOf(a)})\nAccount: {a.UserId}\nFrom: {a.FromUtc:yyyy-MM-dd HH:mm} UTC\nTo: {a.ToUtc:yyyy-MM-dd HH:mm} UTC\nEvents: {a.Count}";

    private static string Template(SpikeAlert a) =>
        $"Alert {a.Rule} for {a.UserId}: {MeaningOf(a)} ({a.Count} events, {a.FromUtc:yyyy-MM-dd HH:mm} to {a.ToUtc:yyyy-MM-dd HH:mm} UTC). Please review this account's recent activity.";

    private static string MeaningOf(SpikeAlert a) => Meaning.GetValueOrDefault(a.Rule, "unusual activity");
}