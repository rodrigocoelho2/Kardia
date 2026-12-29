using System.Globalization;
using System.Text.Json;
using Kardia.Library.Enums;
using Kardia.WebApi.Features.Syncs.Models.Entities;

namespace Kardia.WebApi.Features.Garmin.Services;

/// <summary>A workout as Garmin lists it: the row Kardia keeps, and what finds its file.</summary>
/// <param name="Id">Garmin's number for it.</param>
/// <param name="Row">The workout.</param>
/// <param name="Vo2Max">The VO₂ max Garmin worked out from it, when it did.</param>
internal sealed record GarminWorkout(long Id, WorkoutRow Row, double? Vo2Max);

/// <summary>
/// Turns Garmin's answers into the rows Kardia keeps. Garmin's days, nights and averages are finished values, so they go in
/// as they are (HRV and breathing are already the average of the night). Everything is optional: a field that isn't there
/// or makes no sense is left out. Pure, unit-tested.
/// </summary>
internal static class GarminReader
{
    /// <summary>The day totals: steps, energy and exercise minutes (/usersummary-service/v2/dailysummaries).</summary>
    /// <param name="answer">The answer.</param>
    /// <returns>The daily values.</returns>
    public static List<DailyMetricRow> Totals(JsonElement? answer)
    {
        var rows = new List<DailyMetricRow>();
        foreach (var day in Items(answer, "data"))
        {
            if (Date(Get(day, "calendarDate")) is not { } date)
            {
                continue;
            }

            Add(rows, date, HealthMetric.Steps, Number(Get(day, "movement", "steps", "value")), 0, 200_000);
            Add(rows, date, HealthMetric.ActiveEnergy, Number(Get(day, "calories", "burnedActive")), 0, 20_000);
            Add(rows, date, HealthMetric.BasalEnergy, Number(Get(day, "calories", "burnedResting")), 1, 10_000);
            if (Get(day, "intensityMinutes") is { ValueKind: JsonValueKind.Object } intensity)
            {
                Add(rows, date, HealthMetric.ExerciseMinutes, (Number(Get(intensity, "moderate")) ?? 0) + (Number(Get(intensity, "vigorous")) ?? 0), 0, 1_440);
            }
        }

        return rows;
    }

    /// <summary>The nights, with the breathing and blood oxygen of each (/sleep-service/sleep/dailySleepSummariesByDate).</summary>
    /// <param name="answer">The answer.</param>
    /// <param name="zone">The app's time zone.</param>
    /// <returns>The nights and their daily values.</returns>
    public static (List<SleepNightRow> Nights, List<DailyMetricRow> Metrics) Sleep(JsonElement? answer, TimeZoneInfo zone)
    {
        var nights = new List<SleepNightRow>();
        var metrics = new List<DailyMetricRow>();
        foreach (var item in Items(answer))
        {
            if (Date(Get(item, "calendarDate")) is not { } date
                || Local(Get(item, "sleepStartTimestampGMT"), zone) is not { } start || Local(Get(item, "sleepEndTimestampGMT"), zone) is not { } end
                || end <= start || end - start > TimeSpan.FromHours(20))
            {
                continue;
            }

            int Minutes(string field) => (int)Math.Round(Math.Clamp(Number(Get(item, field)) ?? 0, 0, 20 * 3600) / 60);
            var (deep, rem, light, awake) = (Minutes("deepSleepSeconds"), Minutes("remSleepSeconds"), Minutes("lightSleepSeconds"), Minutes("awakeSleepSeconds"));

            // Sleep Garmin couldn't put in a stage still counts as sleep.
            light = Math.Max(light, Minutes("sleepTimeSeconds") - deep - rem);
            // (The night the clocks go back is an hour longer than its times on the wall.)
            if (deep + rem + light < 30 || deep + rem + light > (end - start).TotalMinutes + 65)
            {
                continue;
            }

            nights.Add(new SleepNightRow
            {
                NightDate = date.ToDateTime(TimeOnly.MinValue),
                BedStart = start,
                BedEnd = end,
                AwakeMinutes = (short)awake,
                RemMinutes = (short)rem,
                CoreMinutes = (short)light,
                DeepMinutes = (short)deep,
            });
            Add(metrics, date, HealthMetric.RespiratoryRate, Number(Get(item, "averageRespirationValue")), 4, 45);
            Add(metrics, date, HealthMetric.BloodOxygen, Number(Get(item, "averageSpO2Value")), 70, 100);
        }

        return (nights, metrics);
    }

    /// <summary>The HRV of each night, marked as RMSSD (/hrv-service/hrv/daily/{from}/{to}).</summary>
    /// <param name="answer">The answer.</param>
    /// <returns>The daily values.</returns>
    public static List<DailyMetricRow> Hrv(JsonElement? answer)
    {
        var rows = new List<DailyMetricRow>();
        foreach (var item in Items(answer, "hrvSummaries"))
        {
            if (Date(Get(item, "calendarDate")) is { } date && Number(Get(item, "lastNightAvg")) is { } average and >= 3 and <= 300)
            {
                Add(rows, date, HealthMetric.Hrv, average, 3, 300);
                Add(rows, date, HealthMetric.HrvMethod, 1, 1, 1);
            }
        }

        return rows;
    }

    /// <summary>A day of heart rate, about one reading every two minutes, and its resting value (/wellness-service/wellness/dailyHeartRate).</summary>
    /// <param name="answer">The answer.</param>
    /// <param name="date">The day asked for.</param>
    /// <param name="zone">The app's time zone.</param>
    /// <returns>The minutes and the resting heart rate.</returns>
    public static (List<HeartRateRow> Minutes, List<DailyMetricRow> Metrics) HeartRate(JsonElement? answer, DateOnly date, TimeZoneInfo zone)
    {
        var metrics = new List<DailyMetricRow>();
        if (answer is not { ValueKind: JsonValueKind.Object } day)
        {
            return ([], metrics);
        }

        Add(metrics, date, HealthMetric.RestingHeartRate, Number(Get(day, "restingHeartRate")), 25, 150);
        int Column(string key, int usual) => Items(Get(day, "heartRateValueDescriptors"))
            .Where(item => string.Equals(Get(item, "key") is { ValueKind: JsonValueKind.String } name ? name.GetString() : null, key, StringComparison.OrdinalIgnoreCase))
            .Select(item => (int?)Number(Get(item, "index"))).FirstOrDefault() ?? usual;
        var (time, bpm) = (Column("timestamp", 0), Column("heartrate", 1));
        var readings = new List<(DateTime, int)>();
        foreach (var row in Items(Get(day, "heartRateValues")).Where(static row => row.ValueKind == JsonValueKind.Array))
        {
            if (row.GetArrayLength() > Math.Max(time, bpm) && Local(row[time], zone) is { } at && Number(row[bpm]) is { } value and >= 25 and <= 250)
            {
                readings.Add((at, (int)value));
            }
        }

        return (Minutes(readings), metrics);
    }

    /// <summary>The workouts of a page (/activitylist-service/activities/search/activities).</summary>
    /// <param name="answer">The answer.</param>
    /// <param name="zone">The app's time zone.</param>
    /// <returns>The workouts.</returns>
    public static List<GarminWorkout> Workouts(JsonElement? answer, TimeZoneInfo zone)
    {
        var workouts = new List<GarminWorkout>();
        foreach (var item in Items(answer))
        {
            if (Number(Get(item, "activityId")) is not { } id || Local(Get(item, "beginTimestamp") ?? Get(item, "startTimeGMT"), zone) is not { } start)
            {
                continue;
            }

            var seconds = Number(Get(item, "elapsedDuration")) ?? Number(Get(item, "duration")) ?? 0;
            if (seconds is < 60 or > 24 * 3600)
            {
                continue;
            }

            var energy = Number(Get(item, "calories")) is { } total ? Math.Max(0, total - (Number(Get(item, "bmrCalories")) ?? 0)) : (double?)null;
            var distance = Number(Get(item, "distance"));
            workouts.Add(new GarminWorkout((long)id, new WorkoutRow
            {
                StartedAt = start,
                EndedAt = start.AddSeconds(Math.Round(seconds)),
                Kind = Kind(Get(item, "activityType", "typeKey") is { ValueKind: JsonValueKind.String } type ? type.GetString()! : string.Empty),
                ActiveKcal = energy is { } kcal and < 10_000 ? Math.Round((decimal)kcal, 1) : null,
                DistanceKm = distance is > 0 and < 1_000_000 ? Math.Round((decimal)distance / 1000, 2) : null,
                AvgBpm = Bpm(Number(Get(item, "averageHR"))),
                MaxBpm = Bpm(Number(Get(item, "maxHR"))),
            }, Number(Get(item, "vO2MaxValue")) is { } vo2 and >= 10 and <= 95 ? vo2 : null));
        }

        return workouts;
    }

    /// <summary>The average of each minute that has readings.</summary>
    /// <param name="readings">The readings, local time.</param>
    /// <returns>The minutes, in order.</returns>
    public static List<HeartRateRow> Minutes(IEnumerable<(DateTime At, int Bpm)> readings) => readings
        .GroupBy(static reading => new DateTime(reading.At.Year, reading.At.Month, reading.At.Day, reading.At.Hour, reading.At.Minute, 0))
        .Select(static group => new HeartRateRow { MinuteAt = group.Key, Bpm = (short)Math.Round(group.Average(static reading => reading.Bpm)) })
        .OrderBy(static row => row.MinuteAt)
        .ToList();

    /// <summary>A value of a day as a row, when it makes sense.</summary>
    private static void Add(List<DailyMetricRow> rows, DateOnly date, HealthMetric metric, double? value, double min, double max)
    {
        if (value is { } number && number >= min && number <= max)
        {
            rows.Add(new DailyMetricRow { DayDate = date.ToDateTime(TimeOnly.MinValue), Metric = (int)metric, Value = Math.Round((decimal)number, 2) });
        }
    }

    private static short? Bpm(double? value) => value is { } bpm and >= 30 and <= 250 ? (short)Math.Round(bpm) : null;

    /// <summary>"strength_training" → "Strength Training".</summary>
    internal static string Kind(string typeKey)
    {
        var words = typeKey.Replace('_', ' ').Trim();
        words = words.Length == 0 ? "Workout" : CultureInfo.InvariantCulture.TextInfo.ToTitleCase(words.ToLowerInvariant());
        return words.Length > 60 ? words[..60] : words;
    }

    private static JsonElement? Get(JsonElement? element, params ReadOnlySpan<string> path)
    {
        foreach (var name in path)
        {
            if (element is not { ValueKind: JsonValueKind.Object } parent || !parent.TryGetProperty(name, out var child) || child.ValueKind == JsonValueKind.Null)
            {
                return null;
            }

            element = child;
        }

        return element;
    }

    /// <summary>A list, bare or inside an object under a name.</summary>
    private static IEnumerable<JsonElement> Items(JsonElement? element, string? name = null)
    {
        var list = element is { ValueKind: JsonValueKind.Object } && name is not null ? Get(element, name) : element;
        return list is { ValueKind: JsonValueKind.Array } items ? items.EnumerateArray() : [];
    }

    private static double? Number(JsonElement? element) => element switch
    {
        { ValueKind: JsonValueKind.Number } number when number.TryGetDouble(out var value) => value,
        { ValueKind: JsonValueKind.String } text when double.TryParse(text.GetString(), NumberStyles.Float, CultureInfo.InvariantCulture, out var value) && double.IsFinite(value) => value,
        _ => null,
    };

    /// <summary>A calendar date: "2026-12-28", or an object that carries one.</summary>
    private static DateOnly? Date(JsonElement? element)
    {
        var text = element switch
        {
            { ValueKind: JsonValueKind.String } value => value.GetString(),
            { ValueKind: JsonValueKind.Object } => Get(element, "localDate") is { ValueKind: JsonValueKind.String } local ? local.GetString() : null,
            _ => null,
        };
        return text is { Length: >= 10 } && DateOnly.TryParseExact(text[..10], "yyyy-MM-dd", CultureInfo.InvariantCulture, DateTimeStyles.None, out var date) ? date : null;
    }

    /// <summary>
    /// A moment in UTC as local time. Garmin writes them as milliseconds since 1970 (as a number or as text) or as text
    /// without an offset; both mean UTC.
    /// </summary>
    internal static DateTime? Local(JsonElement? element, TimeZoneInfo zone)
    {
        DateTime utc;
        if (Number(element) is { } milliseconds)
        {
            if (milliseconds is < 100_000_000_000 or > 4_000_000_000_000)
            {
                return null;
            }

            utc = DateTime.UnixEpoch.AddMilliseconds(milliseconds);
        }
        else if (element is { ValueKind: JsonValueKind.String } text
            && DateTimeOffset.TryParse(text.GetString(), CultureInfo.InvariantCulture, DateTimeStyles.AssumeUniversal, out var parsed))
        {
            utc = parsed.UtcDateTime;
        }
        else
        {
            return null;
        }

        var local = TimeZoneInfo.ConvertTimeFromUtc(utc, zone);
        return new DateTime(local.Year, local.Month, local.Day, local.Hour, local.Minute, local.Second);
    }
}
