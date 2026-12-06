#ifndef LUNA_CRC16_H
#define LUNA_CRC16_H

#include <stddef.h>
#include <stdint.h>

/**
 * Computes CRC-16/CCITT-FALSE (poly 0x1021, init 0xFFFF, no reflection, no final XOR).
 * Matches Luna.Core.Protocol.Crc16Ccitt bit-for-bit.
 * Check value: "123456789" => 0x29B1.
 */
uint16_t luna_crc16_ccitt(const uint8_t *data, size_t length);

#endif /* LUNA_CRC16_H */
