using AstcSharp;
using AstcSharp.Core;
using ASTC.Models;

namespace ASTC
{
    public static class Program
    {
        private const int HeaderSize = 0x10;
        private const byte Magic0 = 0x13;
        private const byte Magic1 = 0xAB;
        private const byte Magic2 = 0xA1;
        private const byte Magic3 = 0x5C;

        public static int Main(string[] args)
        {
            if (args.Length != 2)
            {
                Console.Error.WriteLine("Usage: ASTC <input.astc> <output.png>");
                return 1;
            }

            try
            {
                ConvertToPng(args[0], args[1]);
                Console.WriteLine($"Converted: {args[0]} -> {args[1]}");
                return 0;
            }
            catch (Exception ex) when (ex is IOException or InvalidDataException or ArgumentException)
            {
                Console.Error.WriteLine(ex.Message);
                return 1;
            }
        }

        public static MAstcImage Parse(ReadOnlySpan<byte> data)
        {
            if (data.Length <= HeaderSize - 1)
            {
                throw new InvalidDataException("ASTC data must include a 16-byte header.");
            }

            var blockX = data[4];
            var blockY = data[5];
            var blockZ = data[6];
            var width = ReadUInt24(data, 7);
            var height = ReadUInt24(data, 10);
            var depth = ReadUInt24(data, 13);

            if (!IsAstc(data))
            {
                throw new InvalidDataException("ASTC magic mismatch.");
            }

            if (depth != 1 || blockZ != 1)
            {
                throw new InvalidDataException("Only 2D ASTC textures are supported.");
            }

            if (blockX != blockY)
            {
                throw new InvalidDataException("Only square ASTC block sizes are supported by the game loader.");
            }

            var textureFormat = GetTextureFormat(blockX);
            var paddedWidth = AlignToBlock(width, blockX);
            var paddedHeight = AlignToBlock(height, blockY);
            var rawTextureData = data[HeaderSize..].ToArray();

            return new MAstcImage(
                width,
                height,
                depth,
                blockX,
                blockY,
                blockZ,
                paddedWidth,
                paddedHeight,
                textureFormat,
                rawTextureData);
        }

        public static MAstcImage Parse(byte[] data)
        {
            ArgumentNullException.ThrowIfNull(data);
            return Parse(data.AsSpan());
        }

        public static MAstcImage ParseFile(string path)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(path);
            return Parse(File.ReadAllBytes(path));
        }

        public static void ConvertToPng(string inputPath, string outputPath)
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(inputPath);
            ArgumentException.ThrowIfNullOrWhiteSpace(outputPath);

            if (!File.Exists(inputPath))
            {
                throw new FileNotFoundException("Input ASTC file does not exist.", inputPath);
            }

            var image = ParseFile(inputPath);
            var rgba = DecodeToRgba32(image);
            var outputDirectory = Path.GetDirectoryName(Path.GetFullPath(outputPath));
            if (!string.IsNullOrEmpty(outputDirectory))
            {
                Directory.CreateDirectory(outputDirectory);
            }

            PngWriter.WriteRgba32(outputPath, image.Width, image.Height, rgba);
        }

        public static byte[] DecodeToRgba32(MAstcImage image)
        {
            var expectedBlockCount = checked(
                ((image.Width + image.BlockX - 1) / image.BlockX)
                * ((image.Height + image.BlockY - 1) / image.BlockY));
            var expectedDataLength = expectedBlockCount * 16;
            if (image.RawTextureData.Length != expectedDataLength)
            {
                throw new InvalidDataException(
                    $"ASTC block data length mismatch: expected {expectedDataLength}, got {image.RawTextureData.Length}.");
            }

            var footprint = Footprint.FromFootprintType(GetFootprintType(image.BlockX, image.BlockY));
            return AstcDecoder.DecompressImage(image.RawTextureData, image.Width, image.Height, footprint).ToArray();
        }

        private static bool IsAstc(ReadOnlySpan<byte> data)
        {
            return data[0] == Magic0
                   && data[1] == Magic1
                   && data[2] == Magic2
                   && data[3] == Magic3;
        }

        private static int ReadUInt24(ReadOnlySpan<byte> data, int offset)
        {
            return data[offset] | (data[offset + 1] << 8) | (data[offset + 2] << 16);
        }

        private static int AlignToBlock(int value, int blockSize)
        {
            return value + ((blockSize - (value % blockSize)) % blockSize);
        }

        private static MAstcTextureFormat GetTextureFormat(int blockSize)
        {
            return blockSize switch
            {
                4 => MAstcTextureFormat.ASTC4x4,
                5 => MAstcTextureFormat.ASTC5x5,
                6 => MAstcTextureFormat.ASTC6x6,
                8 => MAstcTextureFormat.ASTC8x8,
                10 => MAstcTextureFormat.ASTC10x10,
                12 => MAstcTextureFormat.ASTC12x12,
                _ => MAstcTextureFormat.ASTC6x6
            };
        }

        private static FootprintType GetFootprintType(int blockX, int blockY)
        {
            return (blockX, blockY) switch
            {
                (4, 4) => FootprintType.Footprint4x4,
                (5, 5) => FootprintType.Footprint5x5,
                (6, 6) => FootprintType.Footprint6x6,
                (8, 8) => FootprintType.Footprint8x8,
                (10, 10) => FootprintType.Footprint10x10,
                (12, 12) => FootprintType.Footprint12x12,
                _ => throw new InvalidDataException($"Unsupported ASTC block footprint: {blockX}x{blockY}.")
            };
        }
    }
}