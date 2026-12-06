using System.Globalization;
using System.Text;
using Luna.Core.Models;
using Luna.Core.Protocol;

namespace Luna.Core.Reporting;

/// <summary>
/// Handles saving/loading Unity 3D replay CSV files and raw 17/18-field STM32 SIL telemetry logs.
/// </summary>
public static class ReplayCsvService
{
    public const string UnityReplayHeader = "time_s,altitude_m,pitch_deg,roll_deg,yaw_deg";

    public static string BuildUnityReplayCsv(IEnumerable<TelemetryPacket> packets)
    {
        ArgumentNullException.ThrowIfNull(packets);

        StringBuilder sb = new();
        sb.AppendLine(UnityReplayHeader);

        foreach (TelemetryPacket packet in packets.Where(p => p.IsStructurallyValid).OrderBy(p => p.ReplayTimeSeconds))
        {
            sb.AppendLine(string.Create(
                CultureInfo.InvariantCulture,
                $"{packet.ReplayTimeSeconds:R},{packet.AltitudeM:R},{packet.PitchDeg:R},{packet.RollDeg:R},{packet.YawDeg:R}"));
        }

        return sb.ToString();
    }

    public static void WriteUnityReplayFile(string path, IEnumerable<TelemetryPacket> packets)
    {
        string content = BuildUnityReplayCsv(packets);
        File.WriteAllText(path, content, new UTF8Encoding(encoderShouldEmitUTF8Identifier: false));
    }

    public static bool IsValidUnityReplayHeader(string? firstLine)
    {
        return string.Equals(firstLine?.Trim(), UnityReplayHeader, StringComparison.Ordinal);
    }

    public static string BuildRawTelemetryCsv(IEnumerable<TelemetryPacket> packets, bool includeCrc = true)
    {
        ArgumentNullException.ThrowIfNull(packets);

        StringBuilder sb = new();
        foreach (TelemetryPacket packet in packets)
        {
            if (!packet.IsStructurallyValid && !string.IsNullOrWhiteSpace(packet.RawLine))
            {
                sb.AppendLine(packet.RawLine);
            }
            else
            {
                sb.AppendLine(TelemetryPacketParser.Serialize(packet, includeCrc));
            }
        }

        return sb.ToString();
    }

    public static IReadOnlyList<TelemetryPacket> LoadRawTelemetryLines(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        List<TelemetryPacket> packets = new();
        int index = 0;

        foreach (string raw in lines)
        {
            if (string.IsNullOrWhiteSpace(raw))
            {
                continue;
            }

            string trimmed = raw.Trim();
            if (trimmed.StartsWith('#')
                || trimmed.StartsWith("PacketNumber", StringComparison.OrdinalIgnoreCase)
                || trimmed.StartsWith("PaketNo", StringComparison.OrdinalIgnoreCase)
                || TelemetryPacketParser.IsControlAckLine(trimmed))
            {
                continue;
            }

            if (TelemetryPacketParser.TryParse(trimmed, index, index, 80, out TelemetryPacket parsed))
            {
                packets.Add(parsed);
            }
            else
            {
                parsed.PacketNumber = index + 1;
                packets.Add(parsed);
            }

            index++;
        }

        return packets;
    }
}
