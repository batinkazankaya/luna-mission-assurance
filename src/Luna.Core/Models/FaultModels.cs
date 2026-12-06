namespace Luna.Core.Models;

/// <summary>
/// Supported mission fault types for ECSS-E-ST-40C / ISO 29119 fault-injection testing.
/// </summary>
[Flags]
public enum MissionFaults
{
    None = 0,
    PacketLoss = 1 << 0,
    HighLatency = 1 << 1,
    CorruptedFrame = 1 << 2,
    OutOfOrder = 1 << 3,
    TemperatureSensorFault = 1 << 4,
    CrcMismatch = 1 << 5,
    BaroGpsAltitudeMismatch = 1 << 6,
    BatteryCritical = 1 << 7,
    PressureSensorFault = 1 << 8,
    VelocitySpike = 1 << 9,
    OnboardErrorFlag = 1 << 10
}

/// <summary>
/// Predefined mission verification scenarios selectable from UI, CLI, and automated tests.
/// </summary>
public enum MissionScenarioPreset
{
    Normal = 0,
    PacketLoss = 1,
    HighLatency = 2,
    CorruptedFrame = 3,
    OutOfOrder = 4,
    TemperatureSensorFault = 5,
    CrcMismatch = 6,
    BaroGpsMismatch = 7,
    BatteryCritical = 8,
    CombinedMultiFault = 9
}

/// <summary>
/// Configurable fault injection parameters for deterministic mission simulation.
/// </summary>
public sealed class FaultInjectionConfig
{
    public MissionFaults ActiveFaults { get; set; } = MissionFaults.None;
    public int DurationSeconds { get; set; } = 60;
    public double PeakAltitudeM { get; set; } = 650.0;
    public int TargetPacketIndex { get; set; } = 20;
    public int HighLatencyMs { get; set; } = 850;
    public double FaultyTemperatureC { get; set; } = 200.0;
    public double FaultyPressurePa { get; set; } = 15000.0;
    public double FaultyBatteryVoltageV { get; set; } = 5.4;
    public double BaroGpsOffsetM { get; set; } = 95.0;
    public bool IncludeCrc { get; set; } = true;
}
