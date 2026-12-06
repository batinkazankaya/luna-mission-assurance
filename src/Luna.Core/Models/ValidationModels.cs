namespace Luna.Core.Models;

/// <summary>
/// ECSS-Q-ST-80C anomaly severity scale.
/// </summary>
public enum AnomalySeverity
{
    Normal = 0,
    Info = 1,
    Minor = 2,
    Major = 3,
    Critical = 4
}

/// <summary>
/// A single detected telemetry anomaly traceable to a validation rule and SRS requirement.
/// </summary>
public sealed record ValidationIssue(
    string RuleId,
    string RequirementId,
    string Category,
    string Message,
    AnomalySeverity Severity);

/// <summary>
/// Validation outcome for a single telemetry packet.
/// </summary>
public sealed class PacketValidationResult
{
    public int PacketIndex { get; init; }
    public int PacketNumber { get; init; }
    public int TimeSeconds { get; init; }
    public IReadOnlyList<ValidationIssue> Issues { get; init; } = Array.Empty<ValidationIssue>();

    public bool IsNormal => Issues.Count == 0;

    public AnomalySeverity MaxSeverity =>
        Issues.Count == 0 ? AnomalySeverity.Normal : Issues.Max(i => i.Severity);

    public string SummaryText =>
        Issues.Count == 0 ? "Normal" : string.Join(", ", Issues.Select(i => i.Message));
}

/// <summary>
/// Aggregate validation summary across an entire mission recording or simulation run.
/// </summary>
public sealed class MissionValidationSummary
{
    public string ScenarioName { get; init; } = string.Empty;
    public int TotalPackets { get; init; }
    public int ValidPackets { get; init; }
    public int AnomalousPackets { get; init; }
    public int TotalIssues { get; init; }
    public int MissingPacketCount { get; init; }
    public int CrcErrorCount { get; init; }
    public int SensorAnomalyCount { get; init; }
    public int LatencyViolationCount { get; init; }
    public int OrderingViolationCount { get; init; }
    public double MaxAltitudeM { get; init; }
    public double MaxAbsVelocityMs { get; init; }
    public double MinBatteryVoltageV { get; init; }
    public IReadOnlyList<PacketValidationResult> PacketResults { get; init; } = Array.Empty<PacketValidationResult>();
}
