namespace Luna.Core.Models;

/// <summary>
/// ECSS-Q-ST-80C software criticality category (A=Catastrophic, B=Critical, C=Major, D=Minor).
/// </summary>
public enum CriticalityCategory
{
    CategoryD = 1,
    CategoryC = 2,
    CategoryB = 3,
    CategoryA = 4
}

/// <summary>
/// ISO/IEC/IEEE 29119 / ECSS-E-ST-40C verification test execution result linked to an SRS requirement.
/// </summary>
public sealed record TraceabilityRecord(
    string RequirementId,
    string RequirementTitle,
    string StandardReference,
    string TestCaseId,
    string VerificationMethod,
    string ExpectedResult,
    string ObservedResult,
    bool Passed);

/// <summary>
/// ECSS-Q-ST-80C FMECA Risk / Hazard entry.
/// </summary>
public sealed record RiskItem(
    string RiskId,
    string Subsystem,
    string HazardDescription,
    CriticalityCategory Criticality,
    int Likelihood,
    int Impact,
    string MitigationStrategy,
    string LinkedRequirementId)
{
    public int RiskScore => Likelihood * Impact;

    public string RiskLevel => RiskScore switch
    {
        >= 15 => "Kritik",
        >= 9 => "Yüksek",
        >= 5 => "Orta",
        _ => "Düşük"
    };
}

/// <summary>
/// ECSS-Q-ST-80C Software Problem Report (SPR) / Non-Conformance Report (NCR) lifecycle state.
/// </summary>
public enum SprStatus
{
    Open = 0,
    Investigating = 1,
    Resolved = 2,
    VerifiedClosed = 3
}

/// <summary>
/// Auto-generated or logged Software Problem Report (SPR/NCR) for a detected mission anomaly.
/// </summary>
public sealed class SoftwareProblemReport
{
    public string SprId { get; init; } = string.Empty;
    public DateTimeOffset DetectedAtUtc { get; init; } = DateTimeOffset.UtcNow;
    public int PacketNumber { get; init; }
    public string RuleId { get; init; } = string.Empty;
    public string RequirementId { get; init; } = string.Empty;
    public AnomalySeverity Severity { get; init; }
    public string Description { get; set; } = string.Empty;
    public string CorrectiveAction { get; set; } = string.Empty;
    public SprStatus Status { get; set; } = SprStatus.Open;
}

/// <summary>
/// ISO/IEC 25010 &amp; ECSS-Q-ST-80C Mission Assurance quality metrics.
/// </summary>
public sealed record MissionQualityMetrics(
    double ReliabilityScore,
    double IntegrityScore,
    double TimelinessScore,
    double SensorPlausibilityScore,
    double VerificationCoveragePercent,
    double OverallAssuranceScore,
    string Grade);
