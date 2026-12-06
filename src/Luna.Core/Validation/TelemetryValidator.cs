using System.Globalization;
using Luna.Core.Models;

namespace Luna.Core.Validation;

/// <summary>
/// ECSS-E-ST-40C / ECSS-Q-ST-80C telemetry validator implementing 11 traceable verification rules
/// covering packet loss, ordering, latency, framing, CRC-16, BMP280/GPS/Power plausibility, and fault flags.
/// </summary>
public static class TelemetryValidator
{
    public const int MaxAllowedDelayMs = 500;
    public const double MinTemperatureC = -40.0;
    public const double MaxTemperatureC = 85.0;
    public const double MinPressurePa = 30000.0;
    public const double MaxPressurePa = 110000.0;
    public const double MaxBaroGpsDiffM = 35.0;
    public const double MaxVerticalSpeedMs = 120.0;
    public const double BatteryWarningV = 6.6;
    public const double BatteryCriticalV = 6.0;

    public static MissionValidationSummary ValidateMission(
        IReadOnlyList<TelemetryPacket> frames,
        string scenarioName = "Simülasyon")
    {
        ArgumentNullException.ThrowIfNull(frames);

        HashSet<int> receivedNumbers = frames.Select(f => f.PacketNumber).ToHashSet();
        List<PacketValidationResult> results = new(frames.Count);

        int highestSequence = frames.Count == 0 ? 0 : frames[0].PacketNumber - 1;
        int missingCount = 0;
        int crcErrors = 0;
        int sensorAnomalies = 0;
        int latencyViolations = 0;
        int orderingViolations = 0;

        for (int i = 0; i < frames.Count; i++)
        {
            TelemetryPacket frame = frames[i];
            List<ValidationIssue> issues = new();

            // VAL-01: Packet loss / sequence gap detection
            long gap = (long)frame.PacketNumber - highestSequence - 1;
            if (gap > 100)
            {
                int missing = (int)(gap - receivedNumbers.Count(seq => seq > highestSequence && seq < frame.PacketNumber));
                if (missing > 0)
                {
                    missingCount += missing;
                    issues.Add(new ValidationIssue(
                        "VAL-01",
                        "REQ-VAL-001",
                        "Paket kaybı",
                        string.Create(CultureInfo.InvariantCulture, $"Paket kaybı ({missing})"),
                        AnomalySeverity.Major));
                }
            }
            else if (gap > 0)
            {
                for (long seq = highestSequence + 1; seq < frame.PacketNumber; seq++)
                {
                    if (!receivedNumbers.Contains((int)seq))
                    {
                        missingCount++;
                        issues.Add(new ValidationIssue(
                            "VAL-01",
                            "REQ-VAL-001",
                            "Paket kaybı",
                            string.Create(CultureInfo.InvariantCulture, $"Paket kaybı #{seq}"),
                            AnomalySeverity.Major));
                    }
                }
            }

            // VAL-02: Out-of-order / duplicate sequence detection
            if (frame.PacketNumber <= highestSequence)
            {
                orderingViolations++;
                issues.Add(new ValidationIssue(
                    "VAL-02",
                    "REQ-VAL-002",
                    "Sıra hatası",
                    "Sıra hatası",
                    AnomalySeverity.Minor));
            }

            // VAL-03: Communication latency violation
            if (frame.ReceiveDelayMs > MaxAllowedDelayMs)
            {
                latencyViolations++;
                issues.Add(new ValidationIssue(
                    "VAL-03",
                    "REQ-VAL-003",
                    "Gecikme",
                    string.Create(CultureInfo.InvariantCulture, $"Gecikme ({frame.ReceiveDelayMs} ms)"),
                    AnomalySeverity.Minor));
            }

            // VAL-04: Corrupted / malformed frame
            if (!frame.IsStructurallyValid)
            {
                issues.Add(new ValidationIssue(
                    "VAL-04",
                    "REQ-VAL-004",
                    "Bozuk paket",
                    "Bozuk paket",
                    AnomalySeverity.Critical));
            }

            // VAL-05: CRC-16/CCITT-FALSE integrity check
            if (frame.IsStructurallyValid && frame.HasCrc && !frame.CrcValid)
            {
                crcErrors++;
                issues.Add(new ValidationIssue(
                    "VAL-05",
                    "REQ-VAL-005",
                    "CRC hatası",
                    "CRC-16 bütünlük hatası",
                    AnomalySeverity.Critical));
            }

            if (frame.IsStructurallyValid)
            {
                // VAL-06: BMP280 Temperature sensor operating range (-40..+85 C)
                if (frame.TemperatureC < MinTemperatureC || frame.TemperatureC > MaxTemperatureC)
                {
                    sensorAnomalies++;
                    issues.Add(new ValidationIssue(
                        "VAL-06",
                        "REQ-VAL-006",
                        "Sensör arızası",
                        string.Create(CultureInfo.InvariantCulture, $"Sıcaklık sınır dışı ({frame.TemperatureC:F1} °C)"),
                        AnomalySeverity.Major));
                }

                // VAL-07: BMP280 Pressure operating range (30000..110000 Pa)
                if (frame.PressurePa < MinPressurePa || frame.PressurePa > MaxPressurePa)
                {
                    sensorAnomalies++;
                    issues.Add(new ValidationIssue(
                        "VAL-07",
                        "REQ-VAL-007",
                        "Sensör arızası",
                        string.Create(CultureInfo.InvariantCulture, $"Basınç sınır dışı ({frame.PressurePa:F0} Pa)"),
                        AnomalySeverity.Major));
                }

                // VAL-08: Barometric vs GPS altitude cross-sensor plausibility
                double altitudeDiff = Math.Abs(frame.AltitudeM - frame.GpsAltitudeM);
                if (altitudeDiff > MaxBaroGpsDiffM)
                {
                    sensorAnomalies++;
                    issues.Add(new ValidationIssue(
                        "VAL-08",
                        "REQ-VAL-008",
                        "Sensör tutarlılığı",
                        string.Create(CultureInfo.InvariantCulture, $"Baro-GPS irtifa sapması ({altitudeDiff:F1} m)"),
                        AnomalySeverity.Major));
                }

                // VAL-09: Physical vertical speed / spike plausibility
                if (Math.Abs(frame.VerticalSpeedMs) > MaxVerticalSpeedMs)
                {
                    sensorAnomalies++;
                    issues.Add(new ValidationIssue(
                        "VAL-09",
                        "REQ-VAL-009",
                        "Hız anomalisi",
                        string.Create(CultureInfo.InvariantCulture, $"Dikey hız sıçraması ({frame.VerticalSpeedMs:F1} m/s)"),
                        AnomalySeverity.Major));
                }

                // VAL-10: Power subsystem battery voltage check
                if (frame.BatteryVoltageV < BatteryCriticalV)
                {
                    sensorAnomalies++;
                    issues.Add(new ValidationIssue(
                        "VAL-10",
                        "REQ-VAL-010",
                        "Güç anomalisi",
                        string.Create(CultureInfo.InvariantCulture, $"Kritik pil gerilimi ({frame.BatteryVoltageV:F2} V)"),
                        AnomalySeverity.Critical));
                }
                else if (frame.BatteryVoltageV < BatteryWarningV)
                {
                    sensorAnomalies++;
                    issues.Add(new ValidationIssue(
                        "VAL-10",
                        "REQ-VAL-010",
                        "Güç uyarısı",
                        string.Create(CultureInfo.InvariantCulture, $"Düşük pil gerilimi ({frame.BatteryVoltageV:F2} V)"),
                        AnomalySeverity.Minor));
                }

                // VAL-11: Onboard STM32 hardware error code flag
                if (!string.IsNullOrWhiteSpace(frame.ErrorCode)
                    && !frame.ErrorCode.All(c => c == '0'))
                {
                    issues.Add(new ValidationIssue(
                        "VAL-11",
                        "REQ-VAL-011",
                        "Kart hata kodu",
                        $"STM32 hata bayrağı ({frame.ErrorCode})",
                        AnomalySeverity.Major));
                }
            }

            results.Add(new PacketValidationResult
            {
                PacketIndex = i,
                PacketNumber = frame.PacketNumber,
                TimeSeconds = frame.TimeSeconds,
                Issues = issues
            });

            highestSequence = Math.Max(highestSequence, frame.PacketNumber);
        }

        TelemetryPacket[] validPackets = frames.Where(f => f.IsStructurallyValid).ToArray();
        double maxAltitude = validPackets.Length == 0 ? 0.0 : validPackets.Max(f => f.AltitudeM);
        double maxSpeed = validPackets.Length == 0 ? 0.0 : validPackets.Max(f => Math.Abs(f.VerticalSpeedMs));
        double minBattery = validPackets.Length == 0 ? 0.0 : validPackets.Min(f => f.BatteryVoltageV);

        return new MissionValidationSummary
        {
            ScenarioName = scenarioName,
            TotalPackets = frames.Count,
            ValidPackets = validPackets.Length,
            AnomalousPackets = results.Count(r => !r.IsNormal),
            TotalIssues = results.Sum(r => r.Issues.Count),
            MissingPacketCount = missingCount,
            CrcErrorCount = crcErrors,
            SensorAnomalyCount = sensorAnomalies,
            LatencyViolationCount = latencyViolations,
            OrderingViolationCount = orderingViolations,
            MaxAltitudeM = maxAltitude,
            MaxAbsVelocityMs = maxSpeed,
            MinBatteryVoltageV = minBattery,
            PacketResults = results
        };
    }
}
