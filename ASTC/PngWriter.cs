using System.Buffers.Binary;
using System.IO.Compression;

namespace ASTC
{
    internal static class PngWriter
    {
        private static readonly byte[] Signature = [137, 80, 78, 71, 13, 10, 26, 10];

        public static void WriteRgba32(string path, int width, int height, ReadOnlySpan<byte> rgba)
        {
            if (width <= 0 || height <= 0)
            {
                throw new ArgumentException("PNG width and height must be positive.");
            }

            var expectedLength = checked(width * height * 4);
            if (rgba.Length != expectedLength)
            {
                throw new ArgumentException($"RGBA data length mismatch: expected {expectedLength}, got {rgba.Length}.");
            }

            using var stream = File.Create(path);
            stream.Write(Signature);
            WriteChunk(stream, "IHDR"u8, CreateIhdr(width, height));
            WriteChunk(stream, "IDAT"u8, CompressScanlines(width, height, rgba));
            WriteChunk(stream, "IEND"u8, ReadOnlySpan<byte>.Empty);
        }

        private static byte[] CreateIhdr(int width, int height)
        {
            var ihdr = new byte[13];
            BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(0, 4), width);
            BinaryPrimitives.WriteInt32BigEndian(ihdr.AsSpan(4, 4), height);
            ihdr[8] = 8;
            ihdr[9] = 6;
            ihdr[10] = 0;
            ihdr[11] = 0;
            ihdr[12] = 0;
            return ihdr;
        }

        private static byte[] CompressScanlines(int width, int height, ReadOnlySpan<byte> rgba)
        {
            var rowBytes = checked(width * 4);
            using var output = new MemoryStream();
            using (var zlib = new ZLibStream(output, CompressionLevel.Optimal, leaveOpen: true))
            {
                for (var y = 0; y < height; y++)
                {
                    zlib.WriteByte(0);
                    zlib.Write(rgba.Slice(y * rowBytes, rowBytes));
                }
            }

            return output.ToArray();
        }

        private static void WriteChunk(Stream stream, ReadOnlySpan<byte> type, ReadOnlySpan<byte> data)
        {
            if (type.Length != 4)
            {
                throw new ArgumentException("PNG chunk type must be four bytes.");
            }

            Span<byte> lengthBytes = stackalloc byte[4];
            BinaryPrimitives.WriteInt32BigEndian(lengthBytes, data.Length);
            stream.Write(lengthBytes);
            stream.Write(type);
            stream.Write(data);

            var crc = Crc32.Calculate(type, data);
            Span<byte> crcBytes = stackalloc byte[4];
            BinaryPrimitives.WriteUInt32BigEndian(crcBytes, crc);
            stream.Write(crcBytes);
        }

        private static class Crc32
        {
            private const uint Polynomial = 0xEDB88320;
            private static readonly uint[] Table = CreateTable();

            public static uint Calculate(ReadOnlySpan<byte> first, ReadOnlySpan<byte> second)
            {
                var crc = 0xFFFFFFFFu;
                crc = Update(crc, first);
                crc = Update(crc, second);
                return crc ^ 0xFFFFFFFFu;
            }

            private static uint Update(uint crc, ReadOnlySpan<byte> data)
            {
                foreach (var value in data)
                {
                    crc = Table[(crc ^ value) & 0xFF] ^ (crc >> 8);
                }

                return crc;
            }

            private static uint[] CreateTable()
            {
                var table = new uint[256];
                for (var i = 0u; i < table.Length; i++)
                {
                    var value = i;
                    for (var bit = 0; bit < 8; bit++)
                    {
                        value = (value & 1) == 1 ? Polynomial ^ (value >> 1) : value >> 1;
                    }

                    table[i] = value;
                }

                return table;
            }
        }
    }
}