using Downloader.Crypto;
using Downloader.IO;
using Downloader.IO.Models;
using Downloader.Network.Models;

namespace Downloader.Network
{
    internal sealed class ResourceUrlBuilder
    {
        private readonly string webResourcesUrl;
        private readonly string webResourcesRootPath;
        private readonly string languageHash;
        private readonly string platform;

        public ResourceUrlBuilder(ResourceConfigData config, string language, string platform)
        {
            webResourcesUrl = config.webResourcesUrl ?? throw new InvalidOperationException("get_config response did not contain config.webResourcesUrl.");
            webResourcesRootPath = config.webResourcesRootPath ?? string.Empty;
            languageHash = HashUtility.ConvertToHashDirName(language);
            this.platform = platform;
        }

        public ResourceDownloadItem BuildFileItem(string inputPath, ResourceFileMstRecord record)
        {
            var name = RequireName(record.name);
            var revision = record.revision ?? string.Empty;
            return new ResourceDownloadItem(
                ResourceKind.File,
                name,
                record.language ?? string.Empty,
                revision,
                record.cryptoKey ?? string.Empty,
                record.size,
                BuildFileUrl(name, record.isRenamedName, revision),
                BuildLocalPath(LocalStoragePaths.EnsureResourceFileDirectory(inputPath), name));
        }

        public ResourceDownloadItem BuildAssetBundleItem(string inputPath, ResourceAssetBundleMstRecord record)
        {
            var name = RequireName(record.name);
            var revision = record.revision ?? string.Empty;
            return new ResourceDownloadItem(
                ResourceKind.AssetBundle,
                name,
                record.language ?? string.Empty,
                revision,
                record.cryptoKey ?? string.Empty,
                record.size,
                BuildAssetBundleUrl(name, revision),
                BuildLocalPath(LocalStoragePaths.EnsureResourceAssetBundleDirectory(inputPath), name));
        }

        public MasterDataDownloadItem BuildMasterDataItem(string inputPath, string language, ResourceMasterDataMstRecord record)
        {
            var name = RequireName(record.name);
            var revision = record.revision ?? string.Empty;
            return new MasterDataDownloadItem(
                ResourceKind.MasterData,
                name,
                language,
                revision,
                record.size,
                BuildMasterDataLocalPath(inputPath, name, revision));
        }

        private string BuildAssetBundleUrl(string resourceName, string revision)
        {
            return JoinUrl(
                       BuildWebResourcesPrefix(),
                       HashUtility.ConvertToHash("assetbundles"),
                       HashUtility.ConvertToHash(platform.ToLowerInvariant()),
                       HashUtility.ConvertToHashWithSplitSlash(resourceName, HashUtility.ResourceHashSalt).Replace('\\', '/')) +
                   "?key=" + languageHash + revision;
        }

        private string BuildFileUrl(string resourceName, bool isRenamedName, string revision)
        {
            var hashPath = isRenamedName
                ? HashUtility.ConvertToHashWithSplitSlash(resourceName, HashUtility.ResourceHashSalt)
                : HashUtility.ConvertToHashWithoutFileName(resourceName, HashUtility.ResourceHashSalt);

            return JoinUrl(
                       BuildWebResourcesPrefix(),
                       HashUtility.ConvertToHash("files"),
                       hashPath.Replace('\\', '/')) +
                   "?key=" + languageHash + revision;
        }

        private string BuildWebResourcesPrefix()
        {
            return string.IsNullOrEmpty(webResourcesRootPath)
                ? webResourcesUrl
                : JoinUrl(webResourcesUrl, webResourcesRootPath);
        }

        private static string BuildLocalPath(string categoryRoot, string resourceName)
        {
            var hashedName = HashUtility.ConvertToHashWithSplitSlash(resourceName, HashUtility.ResourceHashSalt);
            var parts = hashedName.Split(['/', '\\'], StringSplitOptions.RemoveEmptyEntries);
            return Path.Combine([categoryRoot, .. parts]);
        }

        private static string BuildMasterDataLocalPath(string inputPath, string tableName, string revision)
        {
            var masterDataRoot = LocalStoragePaths.EnsureMasterDataDirectory(inputPath);
            var tableDirName = HashUtility.ConvertToHash(tableName);
            return Path.Combine(masterDataRoot, tableDirName, revision);
        }

        private static string JoinUrl(params string[] parts)
        {
            return string.Join("/", parts.Select((part, index) =>
                index == 0 ? part.TrimEnd('/') : part.Trim('/')));
        }

        private static string RequireName(string? name)
        {
            if (string.IsNullOrWhiteSpace(name))
            {
                throw new InvalidOperationException("Resource record name is empty.");
            }

            return name;
        }
    }
}
