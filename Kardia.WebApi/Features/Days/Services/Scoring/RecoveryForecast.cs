namespace Kardia.WebApi.Features.Days.Services.Scoring;

/// <summary>What tomorrow's recovery is likely to be.</summary>
/// <param name="Mornings">The mornings of yours it was worked out from.</param>
/// <param name="Spread">How far real mornings usually land from it, in points (two out of three fall within).</param>
/// <param name="At">Works out the recovery for a share of the sleep need (0–100).</param>
internal sealed record ForecastResult(int Mornings, double Spread, Func<double, int> At);

/// <summary>
/// Estimates tomorrow morning's recovery from what is known tonight: today's strain, today's recovery and how much of the
/// need you sleep (the same levers as NOOP's Recovery Forecast, see README). The three effects are fitted to your own mornings, starting from cautious typical ones that your data
/// gradually replaces (a ridge regression pulled towards those starting values), so a few odd weeks can't make it absurd.
/// Pure, unit-tested.
/// </summary>
internal static class RecoveryForecast
{
    /// <summary>The mornings needed before anything is said.</summary>
    public const int MinimumMornings = 7;

    /// <summary>With fewer mornings than this the spread is widened by <see cref="ThinSpread"/>.</summary>
    public const int TrustedMornings = 14;

    /// <summary>Points added to the spread while there are few mornings.</summary>
    public const double ThinSpread = 6;

    /// <summary>The spread is never given as smaller than this.</summary>
    public const double SmallestSpread = 8;

    /// <summary>The usual day-to-day scatter, that weighs your data against the starting values.</summary>
    private const double Noise = 12;

    /// <summary>Points per strain point, per percent of the need slept, and per point of today's recovery.</summary>
    private static readonly double[] Typical = [-1.0, 0.45, 0.2];

    /// <summary>How far each effect may reasonably be from the typical one.</summary>
    private static readonly double[] Freedom = [0.8, 0.3, 0.2];

    /// <summary>
    /// Forecasts the morning after the last day of a list.
    /// </summary>
    /// <param name="scores">Scored days, oldest first, ending on the day the forecast is made.</param>
    /// <param name="dayOver">Whether the last day's strain is as good as final. Before that, at least a usual day is counted on.</param>
    /// <returns>The forecast, or null when there aren't enough mornings or today has no strain or recovery.</returns>
    public static ForecastResult? After(IReadOnlyList<DayScore> scores, bool dayOver = true)
    {
        if (scores.Count < 2 || scores[^1] is not { Strain: { } strainNow, Recovery.Score: { } recoveryNow })
        {
            return null;
        }

        var rows = new List<(double[] X, double Y)>();
        for (var index = 0; index < scores.Count - 1; index++)
        {
            if (scores[index] is { Strain: { } strain, Recovery.Score: { } before } && scores[index + 1] is { SleepHours: { } slept, Recovery.Score: { } after })
            {
                rows.Add(([strain, slept, before], after));
            }
        }

        if (rows.Count < MinimumMornings)
        {
            return null;
        }

        var mean = Enumerable.Range(0, 3).Select(column => rows.Average(row => row.X[column])).ToArray();
        var usual = rows.Average(static row => row.Y);
        var strainTonight = dayOver ? strainNow : Math.Max(strainNow, mean[0]);
        var matrix = new double[3, 4];
        for (var i = 0; i < 3; i++)
        {
            var pull = Noise * Noise / (Freedom[i] * Freedom[i]);
            matrix[i, i] = pull;
            matrix[i, 3] = pull * Typical[i];
            foreach (var (x, y) in rows)
            {
                matrix[i, 3] += (x[i] - mean[i]) * (y - usual);
                for (var j = 0; j < 3; j++)
                {
                    matrix[i, j] += (x[i] - mean[i]) * (x[j] - mean[j]);
                }
            }
        }

        var effect = Solve(matrix);

        // More strain never helps the next morning and more sleep never hurts it: a fit that says so is chance.
        effect[0] = Math.Min(0, effect[0]);
        effect[1] = Math.Max(0, effect[1]);
        double Expected(double strain, double slept, double before) =>
            usual + (effect[0] * (strain - mean[0])) + (effect[1] * (slept - mean[1])) + (effect[2] * (before - mean[2]));

        var spread = Math.Sqrt(rows.Sum(row => Math.Pow(row.Y - Expected(row.X[0], row.X[1], row.X[2]), 2)) / (rows.Count - 3));
        spread = Math.Max(SmallestSpread, spread) + (rows.Count < TrustedMornings ? ThinSpread : 0);
        return new ForecastResult(rows.Count, Math.Round(spread), slept => (int)Math.Round(Math.Clamp(Expected(strainTonight, slept, recoveryNow), 5, 95)));
    }

    /// <summary>Solves three equations (Gauss-Jordan; the pull towards typical values keeps the matrix well away from singular).</summary>
    private static double[] Solve(double[,] matrix)
    {
        for (var pivot = 0; pivot < 3; pivot++)
        {
            var scale = matrix[pivot, pivot];
            for (var column = pivot; column < 4; column++)
            {
                matrix[pivot, column] /= scale;
            }

            for (var row = 0; row < 3; row++)
            {
                if (row == pivot)
                {
                    continue;
                }

                var factor = matrix[row, pivot];
                for (var column = pivot; column < 4; column++)
                {
                    matrix[row, column] -= factor * matrix[pivot, column];
                }
            }
        }

        return [matrix[0, 3], matrix[1, 3], matrix[2, 3]];
    }
}
