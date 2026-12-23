namespace Asclepius.Services.AI;

/// <summary>Watchdog settings, read from the "Watchdog" section of the configuration.</summary>
public class WatchdogOptions
{
    public const string SectionName = "Watchdog";

    public int IntervalSeconds { get; set; } = 60;
    public int HistoryDays { get; set; } = 14;
    public string GroqModel { get; set; } = "openai/gpt-oss-20b";
}
