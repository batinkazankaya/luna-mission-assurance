using Luna.Core.Models;

namespace Luna.Core.Assurance;

/// <summary>
/// Computes ISO/IEC 25010 &amp; ECSS-Q-ST-80C Mission Assurance Quality Scores (0-100)
/// using severity-weighted penalties and hard flight-readiness safety gates.
/// </summary>
public static class MissionScoreCalculator
{
    private const double CriticalPenalty = 18.0;
    private const double MajorPenalty = 10.0;
    private const double MinorPenalty = 4.0;

    public static MissionQualityMetrics Calculate(
        MissionValidationSummary summary,
        IReadOnlyList<TraceabilityRecord> rtmRecords)
    {
        ArgumentNullException.ThrowIfNull(summary);
        ArgumentNullException.ThrowIfNull(rtmRecords);

        List<ValidationIssue> allIssues = summary.PacketResults
            .SelectMany(r => r.Issues)
            .ToList();

        int criticalCount = allIssues.Count(i => i.Severity == AnomalySeverity.Critical);
        int majorCount = allIssues.Count(i => i.Severity == AnomalySeverity.Major);
        int minorCount = allIssues.Count(i => i.Severity == AnomalySeverity.Minor);

        double totalExpected = Math.Max(1, summary.TotalPackets + summary.MissingPacketCount);
        double reliabilityRatio = 100.0 * (summary.TotalPackets - summary.AnomalousPackets) / totalExpected;
        double reliability = ClampPercent(reliabilityRatio - (majorCount * 4.0) - (criticalCount * 8.0));

        int integrityFailures = (summary.TotalPackets - summary.ValidPackets) + summary.CrcErrorCount;
        double integrity = summary.TotalPackets == 0
            ? 0.0
            : ClampPercent(100.0 - (integrityFailures * 22.0));

        int timingFailures = summary.LatencyViolationCount + summary.OrderingViolationCount;
        double timeliness = summary.TotalPackets == 0
            ? 0.0
            : ClampPercent(100.0 - (timingFailures * 12.0));

        double sensorPlausibility = summary.ValidPackets == 0
            ? 0.0
            : ClampPercent(100.0 - (summary.SensorAnomalyCount * 16.0));

        double verificationCoverage = rtmRecords.Count == 0
            ? 0.0
            : ClampPercent(100.0 * rtmRecords.Count(r => r.Passed) / rtmRecords.Count);

        double severityDeduction = (criticalCount * CriticalPenalty)
            + (majorCount * MajorPenalty)
            + (minorCount * MinorPenalty);

        double baseWeighted = (reliability * 0.25)
            + (integrity * 0.25)
            + (timeliness * 0.15)
            + (sensorPlausibility * 0.15)
            + (verificationCoverage * 0.20);

        double overall = ClampPercent(Math.Min(baseWeighted, 100.0 - severityDeduction));

        // ECSS-Q-ST-80C Flight-Readiness Safety Gates:
        // Any Critical fault prevents "Flight Ready" (max 68 / C); >=2 Critical faults caps at <= 45 (F).
        if (criticalCount >= 2)
        {
            overall = Math.Min(overall, 42.0);
        }
        else if (criticalCount == 1)
        {
            overall = Math.Min(overall, 68.0);
        }
        else if (majorCount >= 3)
        {
            overall = Math.Min(overall, 65.0);
        }

        overall = Math.Round(overall, 1);

        string grade = overall switch
        {
            >= 95.0 when criticalCount == 0 && majorCount == 0 => "A+ (Uçuşa Hazır)",
            >= 85.0 when criticalCount == 0 => "A (Yüksek Güvence)",
            >= 70.0 when criticalCount == 0 => "B (Koşullu Kabul)",
            >= 50.0 => "C (İnceleme Gerekli)",
            _ => "F (Uçuşa Uygun Değil)"
        };

        return new MissionQualityMetrics(
            Math.Round(reliability, 1),
            Math.Round(integrity, 1),
            Math.Round(timeliness, 1),
            Math.Round(sensorPlausibility, 1),
            Math.Round(verificationCoverage, 1),
            overall,
            grade);
    }

    private static double ClampPercent(double value)
    {
        return Math.Clamp(value, 0.0, 100.0);
    }
}
