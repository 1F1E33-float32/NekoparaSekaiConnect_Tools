using Downloader.Cli.Models;
using Downloader.IO;
using Downloader.IO.Models;
using Downloader.Logging.Interfaces;

namespace Downloader.Cli
{
    internal static class ExtractResourcesTask
    {
        public static Task<int> RunAsync(ExtractResourcesOptions options, ILogger logger)
        {
            var dataRoot = Path.GetFullPath(options.DataRootPath);
            var outputRoot = Path.GetFullPath(options.OutputPath ?? Path.Combine(dataRoot, "ExtractedResources"));

            var store = new ResourceUpdateSqliteStore();
            var sqliteDir = LocalStoragePaths.ResolveSqliteDirectory(dataRoot);
            var records = ApplyLargeResourceLimit(store.LoadAllResourceRecords(sqliteDir), options.Limit);

            logger.Info($"Data root: {dataRoot}");
            logger.Info($"SQLite: {sqliteDir}");
            logger.Info($"Output: {outputRoot}");
            logger.Info($"Resource records: {records.Length}");

            var extractor = new ResourceExtractor(logger);
            var extracted = extractor.Extract(dataRoot, outputRoot, records);
            logger.Info($"Extracted resources: {extracted}");
            return Task.FromResult(0);
        }

        private static LocalResourceRecord[] ApplyLargeResourceLimit(
            IEnumerable<LocalResourceRecord> records,
            int? limit)
        {
            if (!limit.HasValue)
            {
                return records.ToArray();
            }

            return records
                .GroupBy(static record => record.Kind)
                .SelectMany(group => group.Key is ResourceKind.File or ResourceKind.AssetBundle
                    ? group.Take(limit.Value)
                    : group)
                .ToArray();
        }
    }
}
