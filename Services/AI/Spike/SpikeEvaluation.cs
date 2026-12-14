using System.Text.Json;

namespace Asclepius.Services.AI.Spike;

/// <summary>How one scenario from the answer key did.</summary>
public record ScenarioResult(AnswerKeyEntry Entry, IReadOnlyList<SpikeAlert> Hits)
{
    /// <summary>Attack: at least one alert overlaps it. Trap: no alert overlaps it.</summary>
    public bool Passed => Entry.ExpectAlert ? Hits.Count > 0 : Hits.Count == 0;
}

public record EvaluationResult(IReadOnlyList<ScenarioResult> Scenarios, IReadOnlyList<SpikeAlert> FalseAlarms);

/// <summary>Loads the fixtures and checks alerts against the answer key.</summary>
public static class SpikeEvaluation
{
    public static (List<SpikeAuditEvent> Events, List<AnswerKeyEntry> Answers) LoadFixtures(string folder)
    {
        var options = new JsonSerializerOptions { PropertyNamingPolicy = JsonNamingPolicy.CamelCase };
        var events = JsonSerializer.Deserialize<List<SpikeAuditEvent>>(
            File.ReadAllText(Path.Combine(folder, "audit-sample.json")), options)!;
        var answers = JsonSerializer.Deserialize<List<AnswerKeyEntry>>(
            File.ReadAllText(Path.Combine(folder, "audit-sample.answers.json")), options)!;
        return (events, answers);
    }

    public static EvaluationResult Evaluate(IReadOnlyList<SpikeAlert> alerts, IReadOnlyList<AnswerKeyEntry> answers)
    {
        static bool Overlaps(SpikeAlert a, AnswerKeyEntry e)
            => a.UserId == e.UserId && a.FromUtc <= e.ToUtc && a.ToUtc >= e.FromUtc;

        var scenarios = answers
            .Select(e => new ScenarioResult(e, alerts.Where(a => Overlaps(a, e)).ToList()))
            .ToList();

        // An alert that overlaps no attack is a false alarm (this includes any alert on a trap).
        var attacks = answers.Where(e => e.ExpectAlert).ToList();
        var falseAlarms = alerts.Where(a => !attacks.Any(e => Overlaps(a, e))).ToList();

        return new EvaluationResult(scenarios, falseAlarms);
    }
}