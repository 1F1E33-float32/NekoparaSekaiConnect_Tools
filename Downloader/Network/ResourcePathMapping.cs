using Downloader.Network.Models;

namespace Downloader.Network
{
    internal static class ResourcePathMapping
    {
        public static ResourceFileMstRecord[] Apply(ResourceFileMstListRes response)
        {
            var pathMap = BuildPathMap(response.pathMappingMstList);
            return (response.mstList ?? [])
                .Where(static record => !string.IsNullOrWhiteSpace(record.name))
                .Select(record =>
                {
                    record.name = GetFullName(pathMap, record.pathId, record.name);
                    return record;
                })
                .Where(static record => !record.name!.StartsWith("PC/Image", StringComparison.Ordinal))
                .ToArray();
        }

        public static ResourceAssetBundleMstRecord[] Apply(ResourceAssetBundleMstListRes response)
        {
            var pathMap = BuildPathMap(response.pathMappingMstList);
            return (response.mstList ?? [])
                .Where(static record => !string.IsNullOrWhiteSpace(record.name))
                .Select(record =>
                {
                    record.name = GetFullName(pathMap, record.pathId, record.name);
                    return record;
                })
                .ToArray();
        }

        private static Dictionary<int, string> BuildPathMap(IEnumerable<ResourcePathMappingMstRecord>? records)
        {
            return (records ?? [])
                .GroupBy(static record => record.pathId)
                .ToDictionary(static group => group.Key, static group => group.First().path ?? string.Empty);
        }

        private static string GetFullName(IReadOnlyDictionary<int, string> pathMap, int pathId, string? name)
        {
            pathMap.TryGetValue(pathId, out var path);
            return (path ?? string.Empty) + (name ?? string.Empty);
        }
    }
}
