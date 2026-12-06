using System.Globalization;
using Luna.Core.Models;
using Luna.Core.Protocol;

namespace Luna.Core.Simulation;

/// <summary>
/// Deterministic physics-based rocket / model satellite mission telemetry simulator
/// with ISA atmospheric modeling and ECSS/ISO fault injection.
/// </summary>
public static class MissionSimulator
{
    private const double SeaLevelPressurePa = 101325.0;
    private const double SeaLevelTempC = 22.0;
    private const double BaseLat = 40.991200; // Istanbul Kultur University / Atakoy reference
    private const double BaseLon = 28.832100;

    public static string GetScenarioDisplayName(MissionScenarioPreset preset)
    {
        return preset switch
        {
            MissionScenarioPreset.Normal => "Normal",
            MissionScenarioPreset.PacketLoss => "Paket kaybı",
            MissionScenarioPreset.HighLatency => "Gecikme",
            MissionScenarioPreset.CorruptedFrame => "Bozuk paket",
            MissionScenarioPreset.OutOfOrder => "Sıra hatası",
            MissionScenarioPreset.TemperatureSensorFault => "Sensör arızası (Sıcaklık)",
            MissionScenarioPreset.CrcMismatch => "CRC-16 bütünlük hatası",
            MissionScenarioPreset.BaroGpsMismatch => "Baro-GPS irtifa sapması",
            MissionScenarioPreset.BatteryCritical => "Kritik pil gerilimi",
            MissionScenarioPreset.CombinedMultiFault => "Çoklu karma arıza",
            _ => "Özel senaryo"
        };
    }

    public static FaultInjectionConfig CreatePresetConfig(MissionScenarioPreset preset)
    {
        MissionFaults flags = preset switch
        {
            MissionScenarioPreset.Normal => MissionFaults.None,
            MissionScenarioPreset.PacketLoss => MissionFaults.PacketLoss,
            MissionScenarioPreset.HighLatency => MissionFaults.HighLatency,
            MissionScenarioPreset.CorruptedFrame => MissionFaults.CorruptedFrame,
            MissionScenarioPreset.OutOfOrder => MissionFaults.OutOfOrder,
            MissionScenarioPreset.TemperatureSensorFault => MissionFaults.TemperatureSensorFault,
            MissionScenarioPreset.CrcMismatch => MissionFaults.CrcMismatch,
            MissionScenarioPreset.BaroGpsMismatch => MissionFaults.BaroGpsAltitudeMismatch,
            MissionScenarioPreset.BatteryCritical => MissionFaults.BatteryCritical,
            MissionScenarioPreset.CombinedMultiFault =>
                MissionFaults.PacketLoss
                | MissionFaults.HighLatency
                | MissionFaults.CrcMismatch
                | MissionFaults.TemperatureSensorFault
                | MissionFaults.BaroGpsAltitudeMismatch
                | MissionFaults.BatteryCritical,
            _ => MissionFaults.None
        };

        return new FaultInjectionConfig { ActiveFaults = flags };
    }

    public static IReadOnlyList<TelemetryPacket> Simulate(MissionScenarioPreset preset)
    {
        return Simulate(CreatePresetConfig(preset));
    }

    public static IReadOnlyList<TelemetryPacket> Simulate(FaultInjectionConfig config)
    {
        ArgumentNullException.ThrowIfNull(config);

        int duration = Math.Clamp(config.DurationSeconds, 10, 600);
        double peakAltitude = Math.Clamp(config.PeakAltitudeM, 50.0, 5000.0);
        List<TelemetryPacket> frames = new(duration + 1);

        for (int second = 0; second <= duration; second++)
        {
            double normalized = (double)second / duration;
            double altitude = Math.Max(0.0, peakAltitude * Math.Sin(Math.PI * normalized));
            double velocity = (second == 0 || second == duration)
                ? 0.0
                : peakAltitude * Math.PI / duration * Math.Cos(Math.PI * normalized);

            // ISA tropospheric pressure and temperature approximation
            double pressurePa = SeaLevelPressurePa * Math.Pow(1.0 - (2.25577e-5 * altitude), 5.25588);
            double temperatureC = SeaLevelTempC - (0.0065 * altitude);

            // Realistic 2S LiPo discharge (8.25V -> 7.65V across mission)
            double batteryV = 8.25 - (0.60 * normalized);

            // Mild deterministic GPS drift + baro-consistent altitude (non-negative on ground)
            double gpsLat = BaseLat + (0.00018 * Math.Sin(Math.PI * normalized));
            double gpsLon = BaseLon + (0.00022 * normalized);
            double gpsAlt = (second == 0 || second == duration)
                ? 0.0
                : Math.Max(0.0, altitude + (1.8 * Math.Sin(second * 0.5)));

            // BNO055 Euler angles physically coupled to flight phase & vertical velocity
            SatelliteState state = DetermineFlightPhase(second, duration, altitude, velocity);
            (double pitch, double roll, double yaw) = ComputePhaseCoherentAttitude(second, duration, state, velocity);
            string clock = TimeSpan.FromSeconds(second).ToString(@"hh\:mm\:ss", CultureInfo.InvariantCulture);

            TelemetryPacket packet = new()
            {
                PacketNumber = second + 1,
                SatelliteState = state,
                ErrorCode = "0000",
                MissionClock = clock,
                PressurePa = Math.Round(pressurePa, 1),
                AltitudeM = Math.Round(altitude, 2),
                VerticalSpeedMs = Math.Round(velocity, 2),
                TemperatureC = Math.Round(temperatureC, 2),
                BatteryVoltageV = Math.Round(batteryV, 2),
                GpsLatitude = Math.Round(gpsLat, 6),
                GpsLongitude = Math.Round(gpsLon, 6),
                GpsAltitudeM = Math.Round(gpsAlt, 2),
                PitchDeg = Math.Round(pitch, 2),
                RollDeg = Math.Round(roll, 2),
                YawDeg = Math.Round(yaw, 2),
                RhrhrhCode = state >= SatelliteState.Separation ? "1R2G" : "0G0G",
                TeamId = 885855,
                TimeSeconds = second,
                ReplayTimeSeconds = second,
                ReceiveDelayMs = 80,
                IsStructurallyValid = true,
                HasCrc = config.IncludeCrc,
                CrcValid = true
            };

            string serialized = TelemetryPacketParser.Serialize(packet, config.IncludeCrc);
            packet.RawLine = serialized;
            if (config.IncludeCrc)
            {
                int lastComma = serialized.LastIndexOf(',');
                packet.ProvidedCrcHex = serialized[(lastComma + 1)..];
            }

            frames.Add(packet);
        }

        ApplyFaults(frames, config);
        return frames;
    }

    private static SatelliteState DetermineFlightPhase(int second, int duration, double altitude, double velocity)
    {
        if (second == 0)
        {
            return SatelliteState.Idle;
        }

        if (second == duration)
        {
            return SatelliteState.Recovery;
        }

        double progress = (double)second / duration;
        if (velocity > 0.5)
        {
            return SatelliteState.Ascent;
        }

        // Apogee (~650m) -> ~460m: Carrier + Payload descend together under parachute
        if (progress < 0.75)
        {
            return SatelliteState.ModelDescent;
        }

        // ~450m -> ~400m: Official separation window
        if (progress < 0.80)
        {
            return SatelliteState.Separation;
        }

        // <400m -> touchdown: Active payload controlled descent
        return altitude > 5.0 ? SatelliteState.PayloadDescent : SatelliteState.Recovery;
    }

    private static (double Pitch, double Roll, double Yaw) ComputePhaseCoherentAttitude(
        int second,
        int duration,
        SatelliteState state,
        double velocity)
    {
        double progress = (double)second / duration;
        double yaw = (second * 6.0) % 360.0;

        switch (state)
        {
            case SatelliteState.Boot:
            case SatelliteState.Idle:
                return (0.0, 0.0, 0.0);

            case SatelliteState.Ascent:
                {
                    // Nose-up pitch proportional to climb velocity (+26 deg max, tapering smoothly to 0 deg at apogee)
                    double climbFactor = Math.Clamp(velocity / 34.0, 0.0, 1.0);
                    double pitch = 26.0 * Math.Sin(climbFactor * Math.PI * 0.5);
                    double roll = 7.0 * Math.Sin(second * 0.45);
                    return (pitch, roll, yaw);
                }

            case SatelliteState.ModelDescent:
                {
                    // Gentle nose-down descent (-5..-14 deg) with smooth parachute pendulum sway
                    double pitch = -9.5 - (4.5 * Math.Sin((second - 30) * 0.55));
                    double roll = 11.0 * Math.Sin((second - 30) * 0.65);
                    return (pitch, roll, yaw);
                }

            case SatelliteState.Separation:
                {
                    // Distinct separation impulse disturbance (~400m release kick)
                    double sepPhase = Math.Clamp((progress - 0.75) / 0.05, 0.0, 1.0);
                    double pitch = -18.0 + (4.0 * sepPhase);
                    double roll = 19.0 * Math.Cos(sepPhase * Math.PI * 0.5);
                    return (pitch, roll, yaw);
                }

            case SatelliteState.PayloadDescent:
                {
                    // Active 4-rotor damping smoothly leveling pitch & roll toward 0 deg before touchdown
                    double damp = Math.Clamp(1.0 - ((progress - 0.80) / 0.20), 0.0, 1.0);
                    double pitch = -14.0 * damp * Math.Cos((second - 48) * 0.5);
                    double roll = 14.0 * damp * Math.Sin((second - 48) * 0.6);
                    return (pitch, roll, yaw);
                }

            case SatelliteState.Recovery:
            default:
                // Flat & level on ground pad after touchdown
                return (0.0, 0.0, yaw);
        }
    }

    private static void ApplyFaults(List<TelemetryPacket> frames, FaultInjectionConfig config)
    {
        if (frames.Count < 5 || config.ActiveFaults == MissionFaults.None)
        {
            return;
        }

        int baseIndex = Math.Clamp(config.TargetPacketIndex, 2, frames.Count - 3);
        int offset = config.ActiveFaults.HasFlag(MissionFaults.PacketLoss) ? 2 : 0;

        int NextIndex()
        {
            int idx = Math.Clamp(baseIndex + offset, 2, frames.Count - 2);
            offset += 2;
            return idx;
        }

        if (config.ActiveFaults.HasFlag(MissionFaults.HighLatency))
        {
            frames[NextIndex()].ReceiveDelayMs = config.HighLatencyMs;
        }

        if (config.ActiveFaults.HasFlag(MissionFaults.CorruptedFrame))
        {
            int idx = NextIndex();
            frames[idx].IsStructurallyValid = false;
            frames[idx].RawLine = "CORRUPT,FRAME,ERR";
        }

        if (config.ActiveFaults.HasFlag(MissionFaults.TemperatureSensorFault))
        {
            int idx = NextIndex();
            frames[idx].TemperatureC = config.FaultyTemperatureC;
            RecomputeWireAndCrc(frames[idx], config.IncludeCrc);
        }

        if (config.ActiveFaults.HasFlag(MissionFaults.CrcMismatch))
        {
            int idx = NextIndex();
            frames[idx].HasCrc = true;
            frames[idx].ProvidedCrcHex = "DEAD";
            frames[idx].CrcValid = false;
        }

        if (config.ActiveFaults.HasFlag(MissionFaults.BaroGpsAltitudeMismatch))
        {
            int idx = NextIndex();
            frames[idx].GpsAltitudeM = Math.Round(frames[idx].AltitudeM + config.BaroGpsOffsetM, 2);
            RecomputeWireAndCrc(frames[idx], config.IncludeCrc);
        }

        if (config.ActiveFaults.HasFlag(MissionFaults.BatteryCritical))
        {
            int idx = NextIndex();
            frames[idx].BatteryVoltageV = config.FaultyBatteryVoltageV;
            RecomputeWireAndCrc(frames[idx], config.IncludeCrc);
        }

        if (config.ActiveFaults.HasFlag(MissionFaults.PressureSensorFault))
        {
            int idx = NextIndex();
            frames[idx].PressurePa = config.FaultyPressurePa;
            RecomputeWireAndCrc(frames[idx], config.IncludeCrc);
        }

        if (config.ActiveFaults.HasFlag(MissionFaults.VelocitySpike))
        {
            int idx = NextIndex();
            frames[idx].VerticalSpeedMs = 185.0;
            RecomputeWireAndCrc(frames[idx], config.IncludeCrc);
        }

        if (config.ActiveFaults.HasFlag(MissionFaults.OnboardErrorFlag))
        {
            int idx = NextIndex();
            frames[idx].ErrorCode = "1010";
            RecomputeWireAndCrc(frames[idx], config.IncludeCrc);
        }

        if (config.ActiveFaults.HasFlag(MissionFaults.OutOfOrder))
        {
            int idx = Math.Clamp(baseIndex, 1, frames.Count - 2);
            (frames[idx], frames[idx + 1]) = (frames[idx + 1], frames[idx]);
        }

        if (config.ActiveFaults.HasFlag(MissionFaults.PacketLoss))
        {
            int targetPacketNumber = baseIndex + 1;
            int removeIdx = frames.FindIndex(f => f.PacketNumber == targetPacketNumber);
            if (removeIdx >= 0)
            {
                frames.RemoveAt(removeIdx);
            }
        }
    }

    private static void RecomputeWireAndCrc(TelemetryPacket packet, bool includeCrc)
    {
        packet.ProvidedCrcHex = null;
        string serialized = TelemetryPacketParser.Serialize(packet, includeCrc);
        packet.RawLine = serialized;
        if (includeCrc)
        {
            int lastComma = serialized.LastIndexOf(',');
            packet.ProvidedCrcHex = serialized[(lastComma + 1)..];
            packet.CrcValid = true;
        }
    }
}
