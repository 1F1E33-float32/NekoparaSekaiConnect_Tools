using Downloader.Cli.Models;
using Downloader.IO;
using Downloader.IO.Models;
using Downloader.Logging.Interfaces;
using Downloader.Network;
using Downloader.Network.Models;
using System.Collections.Concurrent;

namespace Downloader.Cli
{
    internal static class ResourceUpdateTask
    {
        public static async Task<int> RunAsync(ResourceUpdateOptions options, ILogger logger)
        {
            var store = new ResourceUpdateSqliteStore();
            var sqliteDir = store.EnsureSqliteDirectory(options.DataRootPath);
            var revisions = new ResourceRevisionSet
            {
                File = options.RevisionFile ?? string.Empty,
                AssetBundle = options.RevisionAssetBundle ?? string.Empty,
                MasterData = options.RevisionMasterData ?? string.Empty
            };

            logger.Info($"Data root: {Path.GetFullPath(options.DataRootPath)}");
            logger.Info($"SQLite: {sqliteDir}");
            logger.Info($"Mode: {GetMode(options)}");
            logger.Info($"RevisionFile: {revisions.File}");
            logger.Info($"RevisionAssetBundle: {revisions.AssetBundle}");
            logger.Info($"RevisionMasterData: {revisions.MasterData}");

            using var client = new ResourceApiClient(options, logger);
            await client.GetAkamaiTokenAsync(CancellationToken.None);
            logger.Info("Akamai token: resolved");

            var config = await client.GetConfigAsync(CancellationToken.None);
            var urlBuilder = new ResourceUrlBuilder(config, options.Language, options.Platform);
            revisions = ResolveRevisions(options, client.ResourceRevisions);
            logger.Info($"Resolved RevisionFile: {revisions.File}");
            logger.Info($"Resolved RevisionAssetBundle: {revisions.AssetBundle}");
            logger.Info($"Resolved RevisionMasterData: {revisions.MasterData}");

            var assetBundleResult = await client.GetResourceAssetBundleMstListAsync(revisions.AssetBundle, CancellationToken.None);
            var assetBundleRecords = TakeLimit(ResourcePathMapping.Apply(assetBundleResult), options.Limit);
            logger.Info($"AssetBundle master records: {assetBundleRecords.Length}");

            var fileResult = await client.GetResourceFileMstListAsync(revisions.File, CancellationToken.None);
            var fileRecords = TakeLimit(ResourcePathMapping.Apply(fileResult), options.Limit);
            logger.Info($"File master records: {fileRecords.Length}");

            try
            {
                var masterDataResult = await client.GetResourceMasterDataMstListAsync(revisions.MasterData, CancellationToken.None);
                var masterDataRecords = masterDataResult.mstList ?? [];
                logger.Info($"MasterData master records: {masterDataRecords.Length}");
                var masterDataItems = masterDataRecords
                    .Where(static record => !string.IsNullOrWhiteSpace(record.name))
                    .Select(record => urlBuilder.BuildMasterDataItem(options.DataRootPath, options.Language, record))
                    .ToArray();

                if (!options.DryRun)
                {
                    store.ReplaceMasterDataRecords(sqliteDir, options.Language, masterDataRecords);
                }

                var assetBundleItems = assetBundleRecords
                    .Select(record => urlBuilder.BuildAssetBundleItem(options.DataRootPath, record))
                    .ToArray();
                var fileItems = fileRecords
                    .Select(record => urlBuilder.BuildFileItem(options.DataRootPath, record))
                    .ToArray();

                using var sizeResolver = new RemoteResourceSizeResolver(logger);
                var planner = new ResourceUpdatePlanner();
                var plan = planner.CreatePlan(
                    fileItems,
                    store.LoadFileRecords(sqliteDir),
                    assetBundleItems,
                    store.LoadAssetBundleRecords(sqliteDir),
                    masterDataItems,
                    store.LoadMasterDataRecords(sqliteDir),
                    sizeResolver.GetSize);

                await ExecutePlanAsync(options, logger, store, sqliteDir, client, plan);
            }
            catch (HttpRequestException ex)
            {
                logger.Warning($"MasterData master request failed: {ex.Message}");
                var assetBundleItems = assetBundleRecords
                    .Select(record => urlBuilder.BuildAssetBundleItem(options.DataRootPath, record))
                    .ToArray();
                var fileItems = fileRecords
                    .Select(record => urlBuilder.BuildFileItem(options.DataRootPath, record))
                    .ToArray();

                using var sizeResolver = new RemoteResourceSizeResolver(logger);
                var planner = new ResourceUpdatePlanner();
                var plan = planner.CreatePlan(
                    fileItems,
                    store.LoadFileRecords(sqliteDir),
                    assetBundleItems,
                    store.LoadAssetBundleRecords(sqliteDir),
                    [],
                    store.LoadMasterDataRecords(sqliteDir),
                    sizeResolver.GetSize);

                await ExecutePlanAsync(options, logger, store, sqliteDir, client, plan);
            }
            catch (InvalidOperationException ex)
            {
                logger.Warning($"MasterData master request failed: {ex.Message}");
                var assetBundleItems = assetBundleRecords
                    .Select(record => urlBuilder.BuildAssetBundleItem(options.DataRootPath, record))
                    .ToArray();
                var fileItems = fileRecords
                    .Select(record => urlBuilder.BuildFileItem(options.DataRootPath, record))
                    .ToArray();

                using var sizeResolver = new RemoteResourceSizeResolver(logger);
                var planner = new ResourceUpdatePlanner();
                var plan = planner.CreatePlan(
                    fileItems,
                    store.LoadFileRecords(sqliteDir),
                    assetBundleItems,
                    store.LoadAssetBundleRecords(sqliteDir),
                    [],
                    store.LoadMasterDataRecords(sqliteDir),
                    sizeResolver.GetSize);

                await ExecutePlanAsync(options, logger, store, sqliteDir, client, plan);
            }

            logger.Info("Resource master update completed.");
            return 0;
        }

        private static async Task ExecutePlanAsync(
            ResourceUpdateOptions options,
            ILogger logger,
            ResourceUpdateSqliteStore store,
            string sqliteDir,
            ResourceApiClient client,
            ResourceUpdatePlan plan)
        {
            logger.Info($"Verified existing resources: {plan.VerifiedCount}");
            logger.Info($"Resources to download: {plan.DownloadCount}");
            PrintInvalidReasons(plan.Results, logger);
            PrintInvalidReasons(plan.MasterDataResults, logger);

            if (options.DryRun)
            {
                foreach (var item in plan.DownloadItems.Take(10))
                {
                    logger.Info($"{item.Kind}: {item.Name}");
                    logger.Info($"  Size: {item.ExpectedSize}");
                    logger.Info($"  URL: {item.RemoteUrl}");
                    logger.Info($"  Local: {item.LocalPath}");
                }

                foreach (var item in plan.MasterDataDownloadItems.Take(10))
                {
                    logger.Info($"{item.Kind}: {item.Name}");
                    logger.Info($"  Size: {item.ExpectedSize}");
                    logger.Info($"  Local: {item.LocalPath}");
                }

                var previewed = Math.Min(plan.DownloadItems.Length, 10) + Math.Min(plan.MasterDataDownloadItems.Length, 10);
                if (plan.DownloadCount > previewed)
                {
                    logger.Info($"Download preview truncated: {plan.DownloadCount - previewed} more item(s).");
                }
            }
            else
            {
                using var downloader = new ResourceDownloader(logger);
                using var recordWriter = store.CreateDownloadedResourceRecordWriter(sqliteDir);
                var downloaded = await downloader.DownloadAsync(
                    plan.DownloadItems,
                    options.MaxConcurrency,
                    options.MaxRetryCount,
                    recordWriter.Upsert,
                    CancellationToken.None);
                downloaded += await DownloadMasterDataAsync(client, store, sqliteDir, plan.MasterDataDownloadItems, options, logger);
                logger.Info($"Downloaded resources: {downloaded}");
            }
        }

        private static T[] TakeLimit<T>(IEnumerable<T> records, int? limit)
        {
            return (limit.HasValue ? records.Take(limit.Value) : records).ToArray();
        }

        private static string GetMode(ResourceUpdateOptions options)
        {
            if (options.DryRun)
            {
                return "dry-run, preview SQLite update and resource download";
            }

            return "update SQLite and download/verify resources";
        }

        private static ResourceRevisionSet ResolveRevisions(
            ResourceUpdateOptions options,
            ResourceRevisionSet responseHeaderRevisions)
        {
            return new ResourceRevisionSet
            {
                File = options.RevisionFile ?? responseHeaderRevisions.File,
                AssetBundle = options.RevisionAssetBundle ?? responseHeaderRevisions.AssetBundle,
                MasterData = options.RevisionMasterData ?? responseHeaderRevisions.MasterData
            };
        }

        private static void PrintInvalidReasons(IEnumerable<ResourceValidationResult> results, ILogger logger)
        {
            foreach (var group in results.Where(static result => !result.IsValid).GroupBy(static result => result.Reason))
            {
                logger.Info($"  {group.Key}: {group.Count()}");
            }
        }

        private static void PrintInvalidReasons(IEnumerable<MasterDataValidationResult> results, ILogger logger)
        {
            foreach (var group in results.Where(static result => !result.IsValid).GroupBy(static result => result.Reason))
            {
                logger.Info($"  MasterData {group.Key}: {group.Count()}");
            }
        }

        private static async Task<int> DownloadMasterDataAsync(
            ResourceApiClient client,
            ResourceUpdateSqliteStore store,
            string sqliteDir,
            IEnumerable<MasterDataDownloadItem> items,
            ResourceUpdateOptions options,
            ILogger logger)
        {
            var itemArray = items.ToArray();
            var downloadedCount = 0;
            var failures = new ConcurrentBag<Exception>();
            await Parallel.ForEachAsync(
                itemArray,
                CreateParallelOptions(options.MaxConcurrency, CancellationToken.None),
                async (item, token) =>
                {
                    try
                    {
                        await RetryAsync(
                            async () =>
                            {
                                var raw = await client.GetMasterDataRawAsync(item.Name, item.Revision, token);
                                MasterDataStorage.SaveEncrypted(item, raw);
                            },
                            options.MaxRetryCount,
                            item.Name,
                            logger,
                            token);
                        store.UpsertMasterDataRecord(sqliteDir, item);
                        Interlocked.Increment(ref downloadedCount);
                        logger.Info($"Downloaded MasterData: {item.Name}");
                    }
                    catch (Exception ex)
                    {
                        failures.Add(new InvalidOperationException(
                            $"MasterData download failed after {options.MaxRetryCount} attempt(s): {item.Name} ({ex.Message})",
                            ex));
                        logger.Error($"MasterData download failed after {options.MaxRetryCount} attempt(s): {item.Name} ({ex.Message})");
                    }
                });

            if (!failures.IsEmpty)
            {
                throw new AggregateException("One or more MasterData resources failed to download.", failures);
            }

            return downloadedCount;
        }

        private static async Task RetryAsync(
            Func<Task> action,
            int maxRetryCount,
            string name,
            ILogger logger,
            CancellationToken cancellationToken)
        {
            for (var attempt = 1;; attempt++)
            {
                try
                {
                    await action();
                    return;
                }
                catch (Exception ex) when (IsRetryable(ex) && attempt < maxRetryCount)
                {
                    logger.Warning($"MasterData download failed, retry {attempt}/{maxRetryCount}: {name} ({ex.Message})");
                    await Task.Delay(GetRetryDelay(attempt), cancellationToken);
                }
            }
        }

        private static ParallelOptions CreateParallelOptions(int maxConcurrency, CancellationToken cancellationToken)
        {
            return new ParallelOptions
            {
                MaxDegreeOfParallelism = Math.Max(1, maxConcurrency),
                CancellationToken = cancellationToken
            };
        }

        private static bool IsRetryable(Exception ex)
        {
            return ex is HttpRequestException or IOException or InvalidDataException or TaskCanceledException;
        }

        private static TimeSpan GetRetryDelay(int attempt)
        {
            return TimeSpan.FromMilliseconds(Math.Min(1000 * attempt, 5000));
        }
    }
}
