using Luna.Core.Protocol;
using Xunit;

namespace Luna.Tests;

public sealed class Crc16CcittTests
{
    [Fact]
    public void StandardTestVector_123456789_Returns29B1()
    {
        ushort crc = Crc16Ccitt.ComputeAscii("123456789");
        Assert.Equal((ushort)0x29B1, crc);
        Assert.Equal("29B1", Crc16Ccitt.ComputeHex("123456789"));
    }

    [Fact]
    public void EmptyPayload_ReturnsInitialValueFFFF()
    {
        Assert.Equal((ushort)0xFFFF, Crc16Ccitt.ComputeAscii(string.Empty));
        Assert.Equal("FFFF", Crc16Ccitt.ComputeHex(string.Empty));
    }

    [Fact]
    public void VerifyHex_AcceptsMatchingUpperOrLowerCaseHex()
    {
        const string payload = "1,2,0000,00:00:01,100500.0,68.20,34.00,21.56,8.24,40.991209,28.832104,69.06,2.99,2.00,6.00,0G0G,885855";
        string hex = Crc16Ccitt.ComputeHex(payload);

        Assert.True(Crc16Ccitt.VerifyHex(payload, hex));
        Assert.True(Crc16Ccitt.VerifyHex(payload, hex.ToLowerInvariant()));
        Assert.False(Crc16Ccitt.VerifyHex(payload, "0000"));
        Assert.False(Crc16Ccitt.VerifyHex(payload, "ZZZZ"));
        Assert.False(Crc16Ccitt.VerifyHex(payload, "12"));
        Assert.False(Crc16Ccitt.VerifyHex(payload, null));
    }
}
