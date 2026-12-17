using System;

namespace FluxSwarm
{
    internal static class RunPng
    {
        const int BlockLimit = 65535;
        const uint AdlerMod = 65521u;
        static readonly byte[] Signature = { 137, 80, 78, 71, 13, 10, 26, 10 };
        static readonly uint[] CrcTable = BuildCrcTable();

        // Unity RGB24 stores the bottom row first. PNG scanlines start at the top.
        internal static byte[] EncodeRgb24(byte[] pixels, int width, int height)
        {
            if (pixels == null) throw new ArgumentNullException(nameof(pixels));
            if (width <= 0) throw new ArgumentOutOfRangeException(nameof(width));
            if (height <= 0) throw new ArgumentOutOfRangeException(nameof(height));
            int stride = checked(width * 3);
            if (pixels.Length != checked(stride * height))
                throw new ArgumentException("Invalid RGB24 buffer length.", nameof(pixels));

            int rowSize = checked(stride + 1);
            byte[] rows = new byte[checked(rowSize * height)];
            for (int y = 0; y < height; y++)
            {
                // The first byte of each zero-initialized row selects filter None.
                Buffer.BlockCopy(pixels, (height - 1 - y) * stride,
                    rows, y * rowSize + 1, stride);
            }

            byte[] header = new byte[13];
            int h = 0;
            WriteUInt32(header, ref h, (uint)width);
            WriteUInt32(header, ref h, (uint)height);
            header[8] = 8;
            header[9] = 2;

            byte[] data = StoreZlib(rows);
            // Signature, three chunk envelopes, IHDR payload and IDAT payload.
            byte[] result = new byte[checked(8 + 3 * 12 + header.Length + data.Length)];
            Buffer.BlockCopy(Signature, 0, result, 0, Signature.Length);
            int position = Signature.Length;
            WriteChunk(result, ref position, 0x49484452u, header);
            WriteChunk(result, ref position, 0x49444154u, data);
            WriteChunk(result, ref position, 0x49454e44u, Array.Empty<byte>());
            return result;
        }

        static byte[] StoreZlib(byte[] rows)
        {
            int blocks = 1 + (rows.Length - 1) / BlockLimit;
            byte[] result = new byte[checked(2 + blocks * 5 + rows.Length + 4)];
            int position = 0;
            result[position++] = 0x78;
            result[position++] = 0x01;
            uint a = 1, b = 0;
            int offset = 0;
            while (offset < rows.Length)
            {
                int length = Math.Min(BlockLimit, rows.Length - offset);
                int complement = 0xffff - length;
                // Stored DEFLATE blocks are byte-aligned and use little-endian lengths.
                result[position++] = (byte)(offset + length == rows.Length ? 1 : 0);
                result[position++] = (byte)(length & 255);
                result[position++] = (byte)(length >> 8);
                result[position++] = (byte)(complement & 255);
                result[position++] = (byte)(complement >> 8);
                Buffer.BlockCopy(rows, offset, result, position, length);
                position += length;
                int end = offset + length;
                while (offset < end)
                {
                    a += rows[offset++];
                    if (a >= AdlerMod) a -= AdlerMod;
                    b += a;
                    if (b >= AdlerMod) b -= AdlerMod;
                }
            }
            WriteUInt32(result, ref position, (b << 16) | a);
            return result;
        }

        static void WriteChunk(byte[] target, ref int position, uint type, byte[] data)
        {
            WriteUInt32(target, ref position, (uint)data.Length);
            int start = position;
            WriteUInt32(target, ref position, type);
            if (data.Length > 0)
            {
                Buffer.BlockCopy(data, 0, target, position, data.Length);
                position += data.Length;
            }
            uint crc = 0xffffffffu;
            for (int i = start; i < position; i++)
                crc = CrcTable[(int)((crc ^ target[i]) & 255u)] ^ (crc >> 8);
            WriteUInt32(target, ref position, crc ^ 0xffffffffu);
        }

        static void WriteUInt32(byte[] target, ref int position, uint value)
        {
            target[position++] = (byte)(value >> 24);
            target[position++] = (byte)((value >> 16) & 255u);
            target[position++] = (byte)((value >> 8) & 255u);
            target[position++] = (byte)(value & 255u);
        }

        static uint[] BuildCrcTable()
        {
            uint[] table = new uint[256];
            for (int i = 0; i < table.Length; i++)
            {
                uint crc = (uint)i;
                for (int bit = 0; bit < 8; bit++)
                    crc = (crc & 1u) != 0 ? (crc >> 1) ^ 0xedb88320u : crc >> 1;
                table[i] = crc;
            }
            return table;
        }
    }
}
