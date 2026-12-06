namespace Luna.Core.Models;

/// <summary>
/// Full 17-field Luna/STM32 telemetry frame with optional CRC-16/CCITT integrity metadata.
/// Aligned with the STM32 (BNO055, BMP280, GPS, LoRa) Interface Control Document (ICD-TEL-01).
/// </summary>
public sealed class TelemetryPacket
{
    public int PacketNumber { get; set; }
    public SatelliteState SatelliteState { get; set; } = SatelliteState.Idle;
    public string ErrorCode { get; set; } = "0000";
    public string MissionClock { get; set; } = "00:00:00";

    // BMP280 Pressure, Barometric Altitude, Vertical Speed, Temperature
    public double PressurePa { get; set; } = 101325.0;
    public double AltitudeM { get; set; }
    public double VerticalSpeedMs { get; set; }
    public double TemperatureC { get; set; } = 20.0;

    // Power subsystem (2S LiPo nominal 7.4V - 8.4V)
    public double BatteryVoltageV { get; set; } = 7.8;

    // GPS module measurements
    public double GpsLatitude { get; set; } = 40.9912;
    public double GpsLongitude { get; set; } = 28.8321;
    public double GpsAltitudeM { get; set; }

    // BNO055 IMU Euler angles (degrees)
    public double PitchDeg { get; set; }
    public double RollDeg { get; set; }
    public double YawDeg { get; set; }

    // Mission command echo and team identification
    public string RhrhrhCode { get; set; } = "0G0G";
    public int TeamId { get; set; } = 885855;

    // Optional CRC-16/CCITT-FALSE checksum (field #18 or *XXXX suffix)
    public bool HasCrc { get; set; }
    public string? ProvidedCrcHex { get; set; }
    public bool CrcValid { get; set; } = true;

    // Ground-station reception & validation metadata
    public int TimeSeconds { get; set; }
    public double ReplayTimeSeconds { get; set; }
    public int ReceiveDelayMs { get; set; } = 80;
    public bool IsStructurallyValid { get; set; } = true;
    public string RawLine { get; set; } = string.Empty;

    public TelemetryPacket Clone()
    {
        return new TelemetryPacket
        {
            PacketNumber = PacketNumber,
            SatelliteState = SatelliteState,
            ErrorCode = ErrorCode,
            MissionClock = MissionClock,
            PressurePa = PressurePa,
            AltitudeM = AltitudeM,
            VerticalSpeedMs = VerticalSpeedMs,
            TemperatureC = TemperatureC,
            BatteryVoltageV = BatteryVoltageV,
            GpsLatitude = GpsLatitude,
            GpsLongitude = GpsLongitude,
            GpsAltitudeM = GpsAltitudeM,
            PitchDeg = PitchDeg,
            RollDeg = RollDeg,
            YawDeg = YawDeg,
            RhrhrhCode = RhrhrhCode,
            TeamId = TeamId,
            HasCrc = HasCrc,
            ProvidedCrcHex = ProvidedCrcHex,
            CrcValid = CrcValid,
            TimeSeconds = TimeSeconds,
            ReplayTimeSeconds = ReplayTimeSeconds,
            ReceiveDelayMs = ReceiveDelayMs,
            IsStructurallyValid = IsStructurallyValid,
            RawLine = RawLine
        };
    }
}
