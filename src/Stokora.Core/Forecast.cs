using Microsoft.ML;
using Microsoft.ML.Transforms.TimeSeries;

namespace Stokora.Core;

public interface IDemandForecaster
{
    IReadOnlyList<float> Predict(IReadOnlyList<float> history, int horizon);
}

public sealed class SsaForecaster : IDemandForecaster
{
    public IReadOnlyList<float> Predict(IReadOnlyList<float> history, int horizon)
    {
        if (history is null || history.Count == 0 || horizon <= 0 ||
            history.Any(value => !float.IsFinite(value) || value < 0))
            throw new RuleException(Words.Get("Forecast.InvalidHistory"));
        if (history.All(value => value == history[0]))
            return Enumerable.Repeat(history[0], horizon).ToArray();
        if (history.Count < 21)
            throw new RuleException(Words.Get("Forecast.InvalidHistory"));

        var ml = new MLContext(seed: 103);
        var data = ml.Data.LoadFromEnumerable(history.Select(value => new Observation { Units = value }));
        var model = ml.Forecasting.ForecastBySsa(nameof(Prediction.Values), nameof(Observation.Units),
            windowSize: 8, seriesLength: 21, trainSize: history.Count, horizon: horizon);
        using var engine = model.Fit(data).CreateTimeSeriesEngine<Observation, Prediction>(ml);
        var forecast = engine.Predict().Values;
        if (forecast.Length != horizon || forecast.Any(value => !float.IsFinite(value)))
            throw new RuleException(Words.Get("Forecast.InvalidResult"));
        return forecast.Select(value => Math.Max(0, value)).ToArray();
    }

    private sealed class Observation { public float Units { get; set; } }
    private sealed class Prediction { public float[] Values { get; set; } = []; }
}

public sealed class RecentAverageForecaster : IDemandForecaster
{
    public IReadOnlyList<float> Predict(IReadOnlyList<float> history, int horizon) =>
        Enumerable.Repeat(history.TakeLast(7).Average(), horizon).ToArray();
}

public sealed record ForecastResult(IReadOnlyList<DailyDemand> History, IReadOnlyList<DailyDemand> Future,
    int TrainingDays, double Demand, long Suggested)
{
    public bool Available => Future.Count > 0;
}

public sealed record EvaluationRound(DateOnly Start, int TrainingCount, double SsaMae, double AverageMae);
public sealed record EvaluationResult(IReadOnlyList<EvaluationRound> Rounds)
{
    public double SsaMae => Rounds.Average(item => item.SsaMae);
    public double AverageMae => Rounds.Average(item => item.AverageMae);
}

public sealed class ForecastService(IDemandForecaster model)
{
    public const int MinimumDays = 42;
    public const int Horizon = 7;

    public ForecastResult Get(IReadOnlyList<DailyDemand> history, DateOnly today, int safetyStock, long balance)
    {
        var complete = history.Where(day => day.Day < today).OrderBy(day => day.Day).ToArray();
        var known = KnownTail(complete, today);
        if (known.Length < MinimumDays) return new ForecastResult(complete, [], known.Length, 0, 0);
        var values = model.Predict(known, Horizon);
        var future = values.Select((value, index) => new DailyDemand(today.AddDays(index), value)).ToArray();
        var total = values.Sum(value => (double)value);
        return new ForecastResult(complete, future, known.Length, total, Suggest(total, safetyStock, balance));
    }

    public EvaluationResult? Evaluate(IReadOnlyList<DailyDemand> history)
    {
        const int holdout = 4 * Horizon;
        var ordered = history.OrderBy(day => day.Day).ToArray();
        if (ordered.Length < MinimumDays + holdout) return null;
        var baseline = new RecentAverageForecaster();
        var rounds = new List<EvaluationRound>();
        for (var index = ordered.Length - holdout; index < ordered.Length; index += Horizon)
        {
            var start = ordered[index].Day;
            var training = KnownTail(ordered[..index], start);
            var test = ordered[index..(index + Horizon)];
            if (training.Length < MinimumDays ||
                test.Where((item, offset) => !item.Units.HasValue || item.Day != start.AddDays(offset)).Any()) return null;
            var actual = test.Select(item => item.Units!.Value).ToArray();
            rounds.Add(new EvaluationRound(start, training.Length, Mae(model.Predict(training, Horizon), actual),
                Mae(baseline.Predict(training, Horizon), actual)));
        }
        return new EvaluationResult(rounds);
    }

    public static long Suggest(double demand, int safetyStock, long balance) =>
        Math.Max(0, checked((long)Math.Ceiling(demand + safetyStock - balance)));

    private static float[] KnownTail(IReadOnlyList<DailyDemand> history, DateOnly next)
    {
        var known = new List<float>();
        for (var index = history.Count - 1; index >= 0; index--)
        {
            var item = history[index];
            if (item.Day != next.AddDays(-1) || item.Units is not float value) break;
            known.Add(value);
            next = item.Day;
        }
        known.Reverse();
        return known.ToArray();
    }

    private static double Mae(IReadOnlyList<float> prediction, IReadOnlyList<float> actual) =>
        prediction.Zip(actual, (left, right) => (double)Math.Abs(left - right)).Average();
}
