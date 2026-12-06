using System.Globalization;
using System.Text;

namespace Luna.Core.Protocol;

/// <summary>
/// CRC-16/CCITT-FALSE (polynomial 0x1021, initial value 0xFFFF, no reflection, no final XOR).
/// Matches the onboard STM32 C11 implementation (firmware/src/luna_crc16.c) bit-for-bit.
/// Standard check value: ASCII "123456789" =&gt; 0x29B1.
/// </summary>
public static class Crc16Ccitt
{
    private const ushort Polynomial = 0x1021;
    private const ushort InitialValue = 0xFFFF;

    public static ushort Compute(ReadOnlySpan<byte> data)
    {
        ushort crc = InitialValue;
        for (int i = 0; i < data.Length; i++)
        {
            crc ^= (ushort)(data[i] << 8);
            for (int bit = 0; bit < 8; bit++)
            {
                if ((crc & 0x8000) != 0)
                {
                    crc = (ushort)((crc << 1) ^ Polynomial);
                }
                else
                {
                    crc <<= 1;
                }
            }
        }

        return crc;
    }

    public static ushort ComputeAscii(string payload)
    {
        ArgumentNullException.ThrowIfNull(payload);
        byte[] bytes = Encoding.ASCII.GetBytes(payload);
        return Compute(bytes);
    }

    public static string ComputeHex(string payload)
    {
        ushort value = ComputeAscii(payload);
        return value.ToString("X4", CultureInfo.InvariantCulture);
    }

    public static bool VerifyHex(string payload, string? expectedHex)
    {
        if (string.IsNullOrWhiteSpace(expectedHex) || expectedHex.Trim().Length != 4)
        {
            return false;
        }

        if (!ushort.TryParse(expectedHex.Trim(), NumberStyles.HexNumber, CultureInfo.InvariantCulture, out ushort provided))
        {
            return false;
        }

        return ComputeAscii(payload) == provided;
    }
}
