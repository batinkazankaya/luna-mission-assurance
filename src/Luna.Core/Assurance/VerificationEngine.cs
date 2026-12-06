using Luna.Core.Models;
using Luna.Core.Protocol;
using Luna.Core.Simulation;
using Luna.Core.Validation;

namespace Luna.Core.Assurance;

/// <summary>
/// Executes ISO/IEC/IEEE 29119 &amp; ECSS-E-ST-40C automated verification test cases
/// and generates a live bidirectional Requirements Traceability Matrix (RTM).
/// </summary>
public static class VerificationEngine
{
    public static IReadOnlyList<TraceabilityRecord> RunVerificationSuite()
    {
        List<TraceabilityRecord> records = new();

        // TC-001: Nominal mission passes with zero anomalies
        MissionValidationSummary normal = TelemetryValidator.ValidateMission(
            MissionSimulator.Simulate(MissionScenarioPreset.Normal), "Normal");
        records.Add(new TraceabilityRecord(
            "REQ-TEL-001",
            "Nominal 17-alan telemetri izleme ve doğrulama",
            "ECSS-E-ST-40C / ISO 29148",
            "TC-001",
            "Test (T)",
            "0 anomali (Normal)",
            normal.TotalIssues == 0 ? "0 anomali (Normal)" : $"{normal.TotalIssues} anomali",
            normal.TotalIssues == 0 && normal.TotalPackets == 61));

        // TC-002: Packet loss detection
        MissionValidationSummary loss = TelemetryValidator.ValidateMission(
            MissionSimulator.Simulate(MissionScenarioPreset.PacketLoss), "Paket kaybı");
        bool lossOk = loss.MissingPacketCount == 1
            && HasRule(loss, "VAL-01");
        records.Add(new TraceabilityRecord(
            "REQ-VAL-001",
            "Kayıp telemetri paketi tespiti",
            "ECSS-E-ST-40C / ISO 29119",
            "TC-002",
            "Test (T)",
            "VAL-01 (1 kayıp paket)",
            lossOk ? "VAL-01 (1 kayıp paket)" : SummarizeRules(loss),
            lossOk));

        // TC-003: Out-of-order detection
        MissionValidationSummary order = TelemetryValidator.ValidateMission(
            MissionSimulator.Simulate(MissionScenarioPreset.OutOfOrder), "Sıra hatası");
        bool orderOk = order.OrderingViolationCount == 1 && HasRule(order, "VAL-02");
        records.Add(new TraceabilityRecord(
            "REQ-VAL-002",
            "Sıra dışı / tekrarlı paket tespiti",
            "ECSS-E-ST-40C / ISO 29119",
            "TC-003",
            "Test (T)",
            "VAL-02 (Sıra hatası)",
            orderOk ? "VAL-02 (Sıra hatası)" : SummarizeRules(order),
            orderOk));

        // TC-004: Latency threshold violation (>500 ms)
        MissionValidationSummary latency = TelemetryValidator.ValidateMission(
            MissionSimulator.Simulate(MissionScenarioPreset.HighLatency), "Gecikme");
        bool latencyOk = latency.LatencyViolationCount == 1 && HasRule(latency, "VAL-03");
        records.Add(new TraceabilityRecord(
            "REQ-VAL-003",
            "İletişim gecikmesi (>500 ms) tespiti",
            "ECSS-E-ST-40C / ISO 29148",
            "TC-004",
            "Test (T)",
            "VAL-03 (Gecikme >500 ms)",
            latencyOk ? "VAL-03 (Gecikme >500 ms)" : SummarizeRules(latency),
            latencyOk));

        // TC-005: Corrupted packet handling
        MissionValidationSummary corrupt = TelemetryValidator.ValidateMission(
            MissionSimulator.Simulate(MissionScenarioPreset.CorruptedFrame), "Bozuk paket");
        bool corruptOk = HasRule(corrupt, "VAL-04");
        records.Add(new TraceabilityRecord(
            "REQ-VAL-004",
            "Bozuk / hatalı çerçeve tespiti",
            "ECSS-Q-ST-80C / ISO 29119",
            "TC-005",
            "Test (T)",
            "VAL-04 (Bozuk paket)",
            corruptOk ? "VAL-04 (Bozuk paket)" : SummarizeRules(corrupt),
            corruptOk));

        // TC-006: CRC-16/CCITT-FALSE integrity validation
        MissionValidationSummary crc = TelemetryValidator.ValidateMission(
            MissionSimulator.Simulate(MissionScenarioPreset.CrcMismatch), "CRC hatası");
        bool crcVectorOk = Crc16Ccitt.ComputeAscii("123456789") == 0x29B1;
        bool crcOk = crcVectorOk && crc.CrcErrorCount == 1 && HasRule(crc, "VAL-05");
        records.Add(new TraceabilityRecord(
            "REQ-VAL-005",
            "CRC-16/CCITT-FALSE veri bütünlüğü doğrulaması",
            "ECSS-Q-ST-80C / ICD-TEL-01",
            "TC-006",
            "Test (T)",
            "0x29B1 + VAL-05 (CRC hatası)",
            crcOk ? "0x29B1 + VAL-05 (CRC hatası)" : SummarizeRules(crc),
            crcOk));

        // TC-007: BMP280 temperature range validation
        MissionValidationSummary temp = TelemetryValidator.ValidateMission(
            MissionSimulator.Simulate(MissionScenarioPreset.TemperatureSensorFault), "Sıcaklık arızası");
        bool tempOk = HasRule(temp, "VAL-06");
        records.Add(new TraceabilityRecord(
            "REQ-VAL-006",
            "BMP280 sıcaklık sensör sınır kontrolü (-40..+85 °C)",
            "ECSS-Q-ST-80C / ISO 29148",
            "TC-007",
            "Test (T)",
            "VAL-06 (Sıcaklık sınır dışı)",
            tempOk ? "VAL-06 (Sıcaklık sınır dışı)" : SummarizeRules(temp),
            tempOk));

        // TC-008: BMP280 pressure range validation
        MissionValidationSummary pressure = TelemetryValidator.ValidateMission(
            MissionSimulator.Simulate(new FaultInjectionConfig { ActiveFaults = MissionFaults.PressureSensorFault }),
            "Basınç arızası");
        bool pressureOk = HasRule(pressure, "VAL-07");
        records.Add(new TraceabilityRecord(
            "REQ-VAL-007",
            "BMP280 basınç sınır kontrolü (30-110 kPa)",
            "ECSS-Q-ST-80C / ISO 29148",
            "TC-008",
            "Test (T)",
            "VAL-07 (Basınç sınır dışı)",
            pressureOk ? "VAL-07 (Basınç sınır dışı)" : SummarizeRules(pressure),
            pressureOk));

        // TC-009: Barometric vs GPS altitude cross-check
        MissionValidationSummary baroGps = TelemetryValidator.ValidateMission(
            MissionSimulator.Simulate(MissionScenarioPreset.BaroGpsMismatch), "Baro-GPS sapması");
        bool baroGpsOk = HasRule(baroGps, "VAL-08");
        records.Add(new TraceabilityRecord(
            "REQ-VAL-008",
            "Barometrik ve GPS irtifa çapraz doğrulaması (>35 m)",
            "ECSS-E-ST-40C / Sensor Fusion",
            "TC-009",
            "Test (T)",
            "VAL-08 (Baro-GPS sapması)",
            baroGpsOk ? "VAL-08 (Baro-GPS sapması)" : SummarizeRules(baroGps),
            baroGpsOk));

        // TC-010: Vertical velocity physical spike check
        MissionValidationSummary velSpike = TelemetryValidator.ValidateMission(
            MissionSimulator.Simulate(new FaultInjectionConfig { ActiveFaults = MissionFaults.VelocitySpike }),
            "Hız sıçraması");
        bool velOk = HasRule(velSpike, "VAL-09");
        records.Add(new TraceabilityRecord(
            "REQ-VAL-009",
            "Fiziksel dikey hız sıçrama kontrolü (>120 m/s)",
            "ECSS-Q-ST-80C / ISO 29119",
            "TC-010",
            "Test (T)",
            "VAL-09 (Dikey hız sıçraması)",
            velOk ? "VAL-09 (Dikey hız sıçraması)" : SummarizeRules(velSpike),
            velOk));

        // TC-011: 2S LiPo critical battery voltage monitoring
        MissionValidationSummary battery = TelemetryValidator.ValidateMission(
            MissionSimulator.Simulate(MissionScenarioPreset.BatteryCritical), "Kritik pil");
        bool batteryOk = HasRule(battery, "VAL-10");
        records.Add(new TraceabilityRecord(
            "REQ-VAL-010",
            "Güç alt sistemi kritik pil gerilimi uyarısı (<6.0 V)",
            "ECSS-Q-ST-80C / Safety",
            "TC-011",
            "Test (T)",
            "VAL-10 (Kritik pil gerilimi)",
            batteryOk ? "VAL-10 (Kritik pil gerilimi)" : SummarizeRules(battery),
            batteryOk));

        // TC-012: STM32 onboard hardware error flag propagation
        MissionValidationSummary errorFlag = TelemetryValidator.ValidateMission(
            MissionSimulator.Simulate(new FaultInjectionConfig { ActiveFaults = MissionFaults.OnboardErrorFlag }),
            "Kart hata bayrağı");
        bool flagOk = HasRule(errorFlag, "VAL-11");
        records.Add(new TraceabilityRecord(
            "REQ-VAL-011",
            "STM32 gömülü hata kodu bayrağı tespiti",
            "ICD-TEL-01 / ECSS-E-ST-40C",
            "TC-012",
            "Test (T)",
            "VAL-11 (STM32 hata bayrağı)",
            flagOk ? "VAL-11 (STM32 hata bayrağı)" : SummarizeRules(errorFlag),
            flagOk));

        // TC-013: Combined multi-fault resilience
        MissionValidationSummary combined = TelemetryValidator.ValidateMission(
            MissionSimulator.Simulate(MissionScenarioPreset.CombinedMultiFault), "Çoklu arıza");
        bool combinedOk = HasRule(combined, "VAL-01")
            && HasRule(combined, "VAL-03")
            && HasRule(combined, "VAL-05")
            && HasRule(combined, "VAL-06")
            && HasRule(combined, "VAL-08")
            && HasRule(combined, "VAL-10");
        records.Add(new TraceabilityRecord(
            "REQ-SAF-001",
            "Eşzamanlı çoklu arıza tespiti ve sınıflandırması",
            "ECSS-Q-ST-80C / ISO 29119",
            "TC-013",
            "Test (T)",
            "6 farklı kural (VAL-01/03/05/06/08/10)",
            combinedOk ? "6/6 kural tespit edildi" : SummarizeRules(combined),
            combinedOk));

        // TC-014: Wire protocol roundtrip (STM32 17-field + CRC-16 + ACK filtering)
        TelemetryPacket sample = MissionSimulator.Simulate(MissionScenarioPreset.Normal)[10];
        string wire = TelemetryPacketParser.Serialize(sample, includeCrc: true);
        bool parsed = TelemetryPacketParser.TryParse(wire, 10, 10.0, 80, out TelemetryPacket roundtrip);
        bool ackIgnored = TelemetryPacketParser.IsControlAckLine("SEP_ACK:1")
            && TelemetryPacketParser.IsControlAckLine("S2D_ACK:OK");
        bool protoOk = parsed && roundtrip.CrcValid && roundtrip.PacketNumber == sample.PacketNumber && ackIgnored;
        records.Add(new TraceabilityRecord(
            "REQ-ICD-001",
            "STM32 17-alan + CRC-16 protokol ve ACK uyumluluğu",
            "ICD-TEL-01 / ECSS-E-ST-40C",
            "TC-014",
            "Test (T)",
            "Çift yönlü ayrıştırma + CRC OK + ACK",
            protoOk ? "Çift yönlü ayrıştırma + CRC OK + ACK" : "Protokol hatası",
            protoOk));

        return records;
    }

    private static bool HasRule(MissionValidationSummary summary, string ruleId)
    {
        return summary.PacketResults.Any(r => r.Issues.Any(i => string.Equals(i.RuleId, ruleId, StringComparison.Ordinal)));
    }

    private static string SummarizeRules(MissionValidationSummary summary)
    {
        string[] rules = summary.PacketResults
            .SelectMany(r => r.Issues)
            .Select(i => i.RuleId)
            .Distinct(StringComparer.Ordinal)
            .ToArray();

        return rules.Length == 0 ? "Normal" : string.Join(", ", rules);
    }
}
