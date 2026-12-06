using System.Globalization;
using Luna.Core.Models;

namespace Luna.Core.Protocol;

/// <summary>
/// Parses and serializes 17-field Luna/STM32 CSV telemetry packets with optional CRC-16/CCITT-FALSE
/// (either as an 18th comma-separated field or a NMEA-style *XXXX suffix).
/// </summary>
public static class TelemetryPacketParser
{
    public const int BaseFieldCount = 17;
    public const int ExtendedFieldCountWithCrc = 18;
    public const int MaxLineLength = 2048;

    public static bool IsControlAckLine(string line)
    {
        if (string.IsNullOrWhiteSpace(line))
        {
            return false;
        }

        string trimmed = line.Trim();
        return trimmed.StartsWith("S2D_ACK:", StringComparison.Ordinal)
            || string.Equals(trimmed, "SEP_ACK:1", StringComparison.Ordinal)
            || string.Equals(trimmed, "APAM_ACK:1", StringComparison.Ordinal);
    }

    public static bool TryParse(
        string line,
        int timeSeconds,
        double replayTimeSeconds,
        int receiveDelayMs,
        out TelemetryPacket packet)
    {
        packet = new TelemetryPacket
        {
            TimeSeconds = timeSeconds,
            ReplayTimeSeconds = replayTimeSeconds,
            ReceiveDelayMs = receiveDelayMs,
            IsStructurallyValid = false,
            RawLine = line ?? string.Empty
        };

        if (string.IsNullOrWhiteSpace(line) || line.Length > MaxLineLength)
        {
            return false;
        }

        string trimmed = line.Trim();
        string payloadWithoutStar = trimmed;
        bool hasCrc = false;
        string? providedCrc = null;

        int starIndex = trimmed.LastIndexOf('*');
        if (starIndex > 0)
        {
            payloadWithoutStar = trimmed[..starIndex];
            providedCrc = trimmed[(starIndex + 1)..].Trim();
            hasCrc = true;
        }

        string[] fields = payloadWithoutStar.Split(',');
        string crcPayload = payloadWithoutStar;

        if (!hasCrc && fields.Length == ExtendedFieldCountWithCrc)
        {
            hasCrc = true;
            providedCrc = fields[17].Trim();
            int lastComma = payloadWithoutStar.LastIndexOf(',');
            crcPayload = payloadWithoutStar[..lastComma];
            fields = fields[..BaseFieldCount];
        }

        if (fields.Length != BaseFieldCount)
        {
            return false;
        }

        if (!TryReadInt(fields[0], out int packetNo) || packetNo < 0
            || !TryReadInt(fields[1], out int stateRaw)
            || !TryReadDouble(fields[4], out double pressure)
            || !TryReadDouble(fields[5], out double altitude)
            || !TryReadDouble(fields[6], out double speed)
            || !TryReadDouble(fields[7], out double temperature)
            || !TryReadDouble(fields[8], out double batteryVoltage)
            || !TryReadDouble(fields[9], out double gpsLat)
            || !TryReadDouble(fields[10], out double gpsLon)
            || !TryReadDouble(fields[11], out double gpsAlt)
            || !TryReadDouble(fields[12], out double pitch)
            || !TryReadDouble(fields[13], out double roll)
            || !TryReadDouble(fields[14], out double yaw)
            || !TryReadInt(fields[16], out int teamId))
        {
            return false;
        }

        if (!Enum.IsDefined(typeof(SatelliteState), stateRaw))
        {
            return false;
        }

        bool crcValid = !hasCrc || Crc16Ccitt.VerifyHex(crcPayload, providedCrc);

        packet = new TelemetryPacket
        {
            PacketNumber = packetNo,
            SatelliteState = (SatelliteState)stateRaw,
            ErrorCode = fields[2].Trim(),
            MissionClock = fields[3].Trim(),
            PressurePa = pressure,
            AltitudeM = altitude,
            VerticalSpeedMs = speed,
            TemperatureC = temperature,
            BatteryVoltageV = batteryVoltage,
            GpsLatitude = gpsLat,
            GpsLongitude = gpsLon,
            GpsAltitudeM = gpsAlt,
            PitchDeg = pitch,
            RollDeg = roll,
            YawDeg = yaw,
            RhrhrhCode = fields[15].Trim(),
            TeamId = teamId,
            HasCrc = hasCrc,
            ProvidedCrcHex = providedCrc,
            CrcValid = crcValid,
            TimeSeconds = timeSeconds,
            ReplayTimeSeconds = replayTimeSeconds,
            ReceiveDelayMs = receiveDelayMs,
            IsStructurallyValid = true,
            RawLine = trimmed
        };

        return true;
    }

    public static string Serialize(TelemetryPacket packet, bool includeCrc = true)
    {
        ArgumentNullException.ThrowIfNull(packet);

        string payload = string.Create(
            CultureInfo.InvariantCulture,
            $"{packet.PacketNumber},{(int)packet.SatelliteState},{packet.ErrorCode},{packet.MissionClock}," +
            $"{packet.PressurePa:F1},{packet.AltitudeM:F2},{packet.VerticalSpeedMs:F2},{packet.TemperatureC:F2}," +
            $"{packet.BatteryVoltageV:F2},{packet.GpsLatitude:F6},{packet.GpsLongitude:F6},{packet.GpsAltitudeM:F2}," +
            $"{packet.PitchDeg:F2},{packet.RollDeg:F2},{packet.YawDeg:F2},{packet.RhrhrhCode},{packet.TeamId}");

        if (!includeCrc)
        {
            return payload;
        }

        string crcHex = string.IsNullOrWhiteSpace(packet.ProvidedCrcHex)
            ? Crc16Ccitt.ComputeHex(payload)
            : packet.ProvidedCrcHex;

        return $"{payload},{crcHex}";
    }

    private static bool TryReadInt(string raw, out int value)
    {
        return int.TryParse(raw.Trim(), NumberStyles.Integer, CultureInfo.InvariantCulture, out value);
    }

    private static bool TryReadDouble(string raw, out double value)
    {
        return double.TryParse(raw.Trim(), NumberStyles.Float, CultureInfo.InvariantCulture, out value)
            && !double.IsNaN(value)
            && !double.IsInfinity(value);
    }
}
