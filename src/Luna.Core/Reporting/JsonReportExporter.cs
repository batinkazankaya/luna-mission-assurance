using System.Text.Json;
using System.Text.Json.Serialization;
using Luna.Core.Models;

namespace Luna.Core.Reporting;

/// <summary>
/// Exports machine-readable JSON mission assurance audit reports for CI/CD archival and automated review.
/// </summary>
public static class JsonReportExporter
{
    private static readonly JsonSerializerOptions SerializerOptions = new()
    {
        WriteIndented = true,
        Converters = { new JsonStringEnumConverter() }
    };

    public static string Serialize(
        MissionValidationSummary summary,
        IReadOnlyList<TraceabilityRecord> rtmRecords,
        IReadOnlyList<RiskItem> risks,
        IReadOnlyList<SoftwareProblemReport> sprs,
        MissionQualityMetrics metrics)
    {
        ArgumentNullException.ThrowIfNull(summary);
        ArgumentNullException.ThrowIfNull(rtmRecords);
        ArgumentNullException.ThrowIfNull(risks);
        ArgumentNullException.ThrowIfNull(sprs);
        ArgumentNullException.ThrowIfNull(metrics);

        var envelope = new
        {
            SchemaVersion = "2.0.0",
            Platform = "Luna Space Mission Assurance Platform",
            Standards = new[]
            {
                "ECSS-E-ST-40C Rev.1",
                "ECSS-Q-ST-80C Rev.2",
                "ISO/IEC/IEEE 29148:2018",
                "ISO/IEC/IEEE 29119",
                "ISO/IEC 25010"
            },
            GeneratedAtUtc = DateTimeOffset.UtcNow,
            QualityMetrics = metrics,
            ValidationSummary = new
            {
                summary.ScenarioName,
                summary.TotalPackets,
                summary.ValidPackets,
                summary.AnomalousPackets,
                summary.TotalIssues,
                summary.MissingPacketCount,
                summary.CrcErrorCount,
                summary.SensorAnomalyCount,
                summary.LatencyViolationCount,
                summary.OrderingViolationCount,
                summary.MaxAltitudeM,
                summary.MaxAbsVelocityMs,
                summary.MinBatteryVoltageV
            },
            SoftwareProblemReports = sprs,
            RequirementsTraceabilityMatrix = rtmRecords,
            FmecaRisks = risks
        };

        return JsonSerializer.Serialize(envelope, SerializerOptions);
    }
}
