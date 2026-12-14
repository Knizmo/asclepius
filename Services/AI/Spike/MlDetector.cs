using Microsoft.ML;
using Microsoft.ML.Data;

namespace Asclepius.Services.AI.Spike;

/// <summary>
/// Step 5 of issue #4: the ML.NET detector. It learns what is normal for each user and flags spikes.
/// Two numbers per user:
///   ML_BURST - reads per 5-minute window (a sudden burst of reading)
///   ML_LEAK  - reads of patients NOT assigned to the user, per day (the slow leak)
/// </summary>
public static class MlDetector
{
    private const int MinBurstReads = 5;   // ignore tiny blips: normal users never read more than 3 in 5 minutes
    private const int MinLeakReads = 3;    // same idea for the daily number

    private static readonly MLContext Ml = new(seed: 1);

    public static List<SpikeAlert> Detect(
        IReadOnlyList<SpikeAuditEvent> events, Func<SpikeAuditEvent, bool> isAssigned)
    {
        var alerts = new List<SpikeAlert>();
        var firstDay = events.Min(e => e.Timestamp).Date;
        var dayCount = (events.Max(e => e.Timestamp).Date - firstDay).Days + 1;
        var windowTicks = TimeSpan.FromMinutes(5).Ticks;

        foreach (var perUser in events.Where(e => e.ActionType == SpikeActions.ViewRecord).GroupBy(e => e.UserId))
        {
            var user = perUser.Key;

            // Bursts: reads per 5-minute window, only for windows where the user did something.
            var windows = perUser.GroupBy(e => e.Timestamp.Ticks / windowTicks).OrderBy(w => w.Key).ToList();
            foreach (var i in Spikes(windows.Select(w => (float)w.Count()).ToArray(), confidence: 99.0, history: 60))
            {
                var count = windows[i].Count();
                if (count < MinBurstReads) continue;
                var from = new DateTime(windows[i].Key * windowTicks, DateTimeKind.Utc);
                alerts.Add(new SpikeAlert("ML_BURST", user, from, from.AddTicks(windowTicks), count));
            }

            // Slow leak: reads of other doctors' patients, one number per day.
            var daily = Enumerable.Range(0, dayCount)
                .Select(d => (float)perUser.Count(e => (e.Timestamp.Date - firstDay).Days == d && !isAssigned(e)))
                .ToArray();
            foreach (var i in Spikes(daily, confidence: 99.0, history: 7))
            {
                if (daily[i] < MinLeakReads) continue;
                var from = firstDay.AddDays(i);
                alerts.Add(new SpikeAlert("ML_LEAK", user, from, from.AddDays(1), (int)daily[i]));
            }
        }

        return alerts.OrderBy(a => a.FromUtc).ThenBy(a => a.Rule, StringComparer.Ordinal).ToList();
    }

    // IidSpike is ML.NET's spike detector: it compares each value with the last `history` values.
    // Returns the positions of the values it calls a spike.
    private static List<int> Spikes(float[] series, double confidence, int history)
    {
        var data = Ml.Data.LoadFromEnumerable(series.Select(v => new Point { Value = v }));
        var model = Ml.Transforms
            .DetectIidSpike(nameof(Spike.Prediction), nameof(Point.Value), confidence, history)
            .Fit(data);
        var rows = Ml.Data.CreateEnumerable<Spike>(model.Transform(data), reuseRowObject: false).ToList();
        return Enumerable.Range(0, rows.Count).Where(i => rows[i].Prediction[0] == 1).ToList();
    }

    private sealed class Point { public float Value { get; set; } }

    private sealed class Spike
    {
        [VectorType(3)]   // [alert (0/1), score, p-value]
        public double[] Prediction { get; set; } = new double[3];
    }
}