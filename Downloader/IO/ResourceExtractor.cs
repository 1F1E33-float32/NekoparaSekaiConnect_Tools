using Downloader.Crypto;
using Downloader.IO.Models;
using Downloader.Logging.Interfaces;
using MessagePack;

namespace Downloader.IO
{
    internal sealed class ResourceExtractor
    {
        private const int BufferSize = 128 * 1024;

        private readonly ILogger logger;

        public ResourceExtractor(ILogger logger)
        {
            this.logger = logger;
        }

        public int Extract(string dataRootPath, string outputRootPath, IEnumerable<LocalResourceRecord> records)
        {
            var count = 0;
            foreach (var record in records)
            {
                var sourcePath = BuildSourcePath(dataRootPath, record);
                if (!File.Exists(sourcePath))
                {
                    logger.Warning($"Missing local resource: {record.Kind} {record.Name}");
                    continue;
                }

                var outputPath = BuildOutputPath(outputRootPath, record);
                Directory.CreateDirectory(Path.GetDirectoryName(outputPath) ?? outputRootPath);
                ExtractOne(sourcePath, outputPath, record);
                count++;
            }

            return count;
        }

        private static void ExtractOne(string sourcePath, string outputPath, LocalResourceRecord record)
        {
            var tempPath = outputPath + ".extract";
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }

            try
            {
                {
                    using var input = File.OpenRead(sourcePath);
                    using var output = File.Create(tempPath);
                    var buffer = new byte[BufferSize];
                    var position = 0L;
                    var key = CreateDecryptKey(record);

                    while (true)
                    {
                        var read = input.Read(buffer, 0, buffer.Length);
                        if (read == 0)
                        {
                            break;
                        }

                        if (key is not null)
                        {
                            var chunk = buffer.AsSpan(0, read).ToArray();
                            ResourceCryptoUtility.XorDecrypt(chunk, key, position);
                            output.Write(chunk, 0, chunk.Length);
                        }
                        else
                        {
                            output.Write(buffer, 0, read);
                        }

                        position += read;
                    }
                }

                File.Move(tempPath, outputPath, overwrite: true);

                if (record.Kind == ResourceKind.MasterData)
                {
                    ConvertMasterDataToJson(outputPath);
                }
            }
            catch
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }

                throw;
            }
        }

        private static void ConvertMasterDataToJson(string outputPath)
        {
            var data = File.ReadAllBytes(outputPath);
            var json = MessagePackSerializer.ConvertToJson(data);
            var jsonPath = outputPath + ".json";
            File.WriteAllText(jsonPath, json);
            File.Delete(outputPath);
        }

        private static byte[]? CreateDecryptKey(LocalResourceRecord record)
        {
            if (record.Kind == ResourceKind.MasterData)
            {
                return MasterDataStorage.CreateKey(record.Name, record.Revision);
            }

            return string.IsNullOrEmpty(record.CryptoKey)
                ? null
                : ResourceCryptoUtility.GenerateXorKey(record.Name + record.CryptoKey);
        }

        private static string BuildSourcePath(string dataRootPath, LocalResourceRecord record)
        {
            if (record.Kind == ResourceKind.MasterData)
            {
                var tableDirName = HashUtility.ConvertToHash(record.Name);
                return Path.Combine(LocalStoragePaths.ResolveMasterDataDirectory(dataRootPath), tableDirName, record.Revision);
            }

            var categoryRoot = record.Kind == ResourceKind.File
                ? LocalStoragePaths.ResolveResourceFileDirectory(dataRootPath)
                : LocalStoragePaths.ResolveResourceAssetBundleDirectory(dataRootPath);
            var hashedName = HashUtility.ConvertToHashWithSplitSlash(record.Name, HashUtility.ResourceHashSalt);
            var parts = hashedName.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
            return Path.Combine([categoryRoot, .. parts]);
        }

        private static string BuildOutputPath(string outputRootPath, LocalResourceRecord record)
        {
            var category = record.Kind switch
            {
                ResourceKind.File => "Files",
                ResourceKind.AssetBundle => "AssetBundles",
                ResourceKind.MasterData => "MasterData",
                _ => throw new InvalidOperationException($"Unknown resource kind: {record.Kind}")
            };
            var name = record.Name.Replace('/', Path.DirectorySeparatorChar).Replace('\\', Path.DirectorySeparatorChar);
            return Path.Combine(outputRootPath, category, name);
        }
    }
}
