namespace Kardia.Library.Enums;

/// <summary>
/// The daily values Kardia keeps from Apple Health (one number per day each). The numbers are stored in the
/// database: never renumber them.
/// </summary>
public enum HealthMetric
{
    /// <summary>Heart rate variability, SDNN, in ms (the day's average; Apple measures it mostly at night).</summary>
    Hrv = 1,

    /// <summary>Resting heart rate, in bpm.</summary>
    RestingHeartRate = 2,

    /// <summary>Respiratory rate while asleep, in breaths per minute.</summary>
    RespiratoryRate = 3,

    /// <summary>Blood oxygen, in %.</summary>
    BloodOxygen = 4,

    /// <summary>Sleeping wrist temperature, in °C (absolute; Kardia compares it with your own baseline).</summary>
    WristTemperature = 5,

    /// <summary>Steps.</summary>
    Steps = 6,

    /// <summary>Active energy, in kcal.</summary>
    ActiveEnergy = 7,

    /// <summary>Resting (basal) energy, in kcal.</summary>
    BasalEnergy = 8,

    /// <summary>Cardio fitness (VO2 max), in ml/kg/min.</summary>
    Vo2Max = 9,

    /// <summary>Walking heart rate average, in bpm.</summary>
    WalkingHeartRate = 10,

    /// <summary>Body weight, in kg.</summary>
    BodyMass = 11,

    /// <summary>Apple exercise minutes.</summary>
    ExerciseMinutes = 12,

    /// <summary>Time in daylight, in minutes (Apple Watch, watchOS 10+).</summary>
    Daylight = 13,

    /// <summary>
    /// Heart rate while asleep (bpm): the mean of the lowest fifth of last night's heart-rate minutes, worked out by
    /// Kardia. Stands in for Apple's resting heart rate when that hasn't arrived yet.
    /// </summary>
    SleepingHeartRate = 14,

    /// <summary>
    /// The share of the night (%) with a heart rate clearly above your usual one asleep, worked out by Kardia. Part of the
    /// sleep score.
    /// </summary>
    SleepRestless = 15,

    /// <summary>
    /// How the day's HRV was measured, written by Kardia: 1 is RMSSD (Garmin); without it, it's Apple's SDNN. The two run on
    /// different scales, so a day is only compared with days measured the same way.
    /// </summary>
    HrvMethod = 16,
}
