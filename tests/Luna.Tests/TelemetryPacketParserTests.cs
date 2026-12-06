using Luna.Core.Models;
using Luna.Core.Protocol;
using Luna.Core.Simulation;
using Xunit;

namespace Luna.Tests;

public sealed class TelemetryPacketParserTests
{
    [Fact]
    public void TryParse_Valid17FieldLegacyLine_SucceedsWithoutCrc()
    {
        const string line = "12,2,0000,00:00:12,96800.5,382.40,27.50,19.51,8.13,40.991306,28.832144,381.90,23.94,10.91,72.00,0G0G,885855";

        bool ok = TelemetryPacketParser.TryParse(line, 12, 12.0, 80, out TelemetryPacket packet);

        Assert.True(ok);
        Assert.True(packet.IsStructurallyValid);
        Assert.False(packet.HasCrc);
        Assert.True(packet.CrcValid);
        Assert.Equal(12, packet.PacketNumber);
        Assert.Equal(SatelliteState.Ascent, packet.SatelliteState);
        Assert.Equal(96800.5, packet.PressurePa, 1);
        Assert.Equal(382.40, packet.AltitudeM, 2);
        Assert.Equal(8.13, packet.BatteryVoltageV, 2);
        Assert.Equal(885855, packet.TeamId);
    }

    [Fact]
    public void TryParse_Valid18FieldLineWithCrc_VerifiesChecksum()
    {
        TelemetryPacket source = MissionSimulator.Simulate(MissionScenarioPreset.Normal)[15];
        string serialized = TelemetryPacketParser.Serialize(source, includeCrc: true);

        bool ok = TelemetryPacketParser.TryParse(serialized, 15, 15.0, 80, out TelemetryPacket parsed);

        Assert.True(ok);
        Assert.True(parsed.HasCrc);
        Assert.True(parsed.CrcValid);
        Assert.Equal(source.PacketNumber, parsed.PacketNumber);
        Assert.Equal(source.PressurePa, parsed.PressurePa, 1);
        Assert.Equal(source.GpsLatitude, parsed.GpsLatitude, 5);
    }

    [Fact]
    public void TryParse_StarSuffixCrcFormat_VerifiesAndDetectsTampering()
    {
        const string payload = "5,2,0000,00:00:05,99000.0,190.00,32.00,20.80,8.20,40.991250,28.832118,191.20,14.00,8.50,30.00,0G0G,885855";
        string crc = Crc16Ccitt.ComputeHex(payload);

        Assert.True(TelemetryPacketParser.TryParse($"{payload}*{crc}", 5, 5.0, 80, out TelemetryPacket okPacket));
        Assert.True(okPacket.HasCrc);
        Assert.True(okPacket.CrcValid);

        Assert.True(TelemetryPacketParser.TryParse($"{payload}*BEEF", 5, 5.0, 80, out TelemetryPacket badCrcPacket));
        Assert.True(badCrcPacket.HasCrc);
        Assert.False(badCrcPacket.CrcValid);
    }

    [Theory]
    [InlineData("")]
    [InlineData("   ")]
    [InlineData("1,2,3")]
    [InlineData("-1,2,0000,00:00:01,100000,10,1,20,8,40,28,10,0,0,0,0G0G,885855")]
    [InlineData("1,99,0000,00:00:01,100000,10,1,20,8,40,28,10,0,0,0,0G0G,885855")]
    [InlineData("1,2,0000,00:00:01,NaN,10,1,20,8,40,28,10,0,0,0,0G0G,885855")]
    [InlineData("1,2,0000,00:00:01,Infinity,10,1,20,8,40,28,10,0,0,0,0G0G,885855")]
    public void TryParse_InvalidLines_ReturnFalse(string malformed)
    {
        bool ok = TelemetryPacketParser.TryParse(malformed, 0, 0.0, 80, out TelemetryPacket packet);
        Assert.False(ok);
        Assert.False(packet.IsStructurallyValid);
    }

    [Fact]
    public void TryParse_OversizedLine_RejectedForSafety()
    {
        string oversized = new('1', TelemetryPacketParser.MaxLineLength + 10);
        bool ok = TelemetryPacketParser.TryParse(oversized, 0, 0.0, 80, out _);
        Assert.False(ok);
    }

    [Theory]
    [InlineData("S2D_ACK:OK", true)]
    [InlineData("SEP_ACK:1", true)]
    [InlineData("APAM_ACK:1", true)]
    [InlineData("1,2,0000,00:00:01", false)]
    [InlineData("", false)]
    public void IsControlAckLine_IdentifiesAckMessages(string line, bool expected)
    {
        Assert.Equal(expected, TelemetryPacketParser.IsControlAckLine(line));
    }

    [Fact]
    public void PacketClone_CreatesIndependentDeepCopy()
    {
        TelemetryPacket original = MissionSimulator.Simulate(MissionScenarioPreset.Normal)[3];
        TelemetryPacket copy = original.Clone();
        copy.AltitudeM = 999.0;

        Assert.NotEqual(original.AltitudeM, copy.AltitudeM);
        Assert.Equal(original.PacketNumber, copy.PacketNumber);
    }
}
