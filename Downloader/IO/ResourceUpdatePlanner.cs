using Downloader.IO.Models;

namespace Downloader.IO
{
    internal sealed class ResourceUpdatePlanner
    {
        public ResourceUpdatePlan CreatePlan(
            IEnumerable<ResourceDownloadItem> fileItems,
            IReadOnlyDictionary<string, LocalResourceState> localFileRecords,
            IEnumerable<ResourceDownloadItem> assetBundleItems,
            IReadOnlyDictionary<string, LocalResourceState> localAssetBundleRecords,
            IEnumerable<MasterDataDownloadItem> masterDataItems,
            IReadOnlyDictionary<string, LocalResourceState> localMasterDataRecords,
            Func<ResourceDownloadItem, RemoteResourceSize>? getRemoteSize = null)
        {
            var results = fileItems
                .Select(item => Validate(item, localFileRecords, getRemoteSize))
                .Concat(assetBundleItems.Select(item => Validate(item, localAssetBundleRecords, getRemoteSize)))
                .ToArray();
            var masterDataResults = masterDataItems
                .Select(item => Validate(item, localMasterDataRecords))
                .ToArray();

            return new ResourceUpdatePlan(results, masterDataResults);
        }

        private static ResourceValidationResult Validate(
            ResourceDownloadItem item,
            IReadOnlyDictionary<string, LocalResourceState> localRecords,
            Func<ResourceDownloadItem, RemoteResourceSize>? getRemoteSize)
        {
            if (!localRecords.TryGetValue(item.Name, out var localRecord))
            {
                return Invalid(item, "missing local DB record", null);
            }

            if (!File.Exists(item.LocalPath))
            {
                return Invalid(item, "missing local file", null);
            }

            if (!string.Equals(localRecord.Revision, item.Revision, StringComparison.Ordinal))
            {
                return Invalid(item, $"revision mismatch local={localRecord.Revision} remote={item.Revision}", GetSize(item.LocalPath));
            }

            var actualSize = GetSize(item.LocalPath);
            if (actualSize != item.ExpectedSize && item.Kind != ResourceKind.MasterData)
            {
                if (getRemoteSize is not null)
                {
                    var remoteSize = getRemoteSize(item);
                    if (remoteSize.Exists &&
                        remoteSize.ContentLength.HasValue &&
                        actualSize == remoteSize.ContentLength.Value)
                    {
                        return new ResourceValidationResult(
                            item,
                            true,
                            $"valid with CDN size={remoteSize.ContentLength.Value}, master size={item.ExpectedSize}",
                            actualSize);
                    }

                    if (remoteSize.Exists && !remoteSize.ContentLength.HasValue)
                    {
                        return new ResourceValidationResult(
                            item,
                            true,
                            $"valid with existing file; CDN did not return Content-Length, master size={item.ExpectedSize}",
                            actualSize);
                    }
                }

                return Invalid(item, $"size mismatch expected={item.ExpectedSize} actual={actualSize}", actualSize);
            }

            return new ResourceValidationResult(item, true, "valid", actualSize);
        }

        private static ResourceValidationResult Invalid(ResourceDownloadItem item, string reason, long? actualSize)
        {
            return new ResourceValidationResult(item, false, reason, actualSize);
        }

        private static MasterDataValidationResult Validate(
            MasterDataDownloadItem item,
            IReadOnlyDictionary<string, LocalResourceState> localRecords)
        {
            if (!localRecords.TryGetValue(item.Name, out var localRecord))
            {
                return Invalid(item, "missing local DB record", null);
            }

            if (!File.Exists(item.LocalPath))
            {
                return Invalid(item, "missing local file", null);
            }

            if (!string.Equals(localRecord.Revision, item.Revision, StringComparison.Ordinal))
            {
                return Invalid(item, $"revision mismatch local={localRecord.Revision} remote={item.Revision}", GetSize(item.LocalPath));
            }

            return new MasterDataValidationResult(item, true, "valid", GetSize(item.LocalPath));
        }

        private static MasterDataValidationResult Invalid(MasterDataDownloadItem item, string reason, long? actualSize)
        {
            return new MasterDataValidationResult(item, false, reason, actualSize);
        }

        private static long GetSize(string path)
        {
            return new FileInfo(path).Length;
        }
    }
}
