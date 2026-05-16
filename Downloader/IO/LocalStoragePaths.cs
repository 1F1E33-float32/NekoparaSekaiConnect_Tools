using Downloader.Crypto;

namespace Downloader.IO
{
    internal static class LocalStoragePaths
    {
        public static Dictionary<string, string> BuildDirMap()
        {
            var names = new[] { "LocalStorage", "Resources", "AssetBundles", "Files", "MasterData", "SQLite", "Temp" };
            return names.ToDictionary(name => HashUtility.ConvertToHashDirName(name), name => name);
        }

        public static string RecoverPath(string relativePath, Dictionary<string, string> dirMap)
        {
            var parts = relativePath.Split(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar);
            return Path.Combine(parts.Select(part => dirMap.TryGetValue(part, out var name) ? name : part).ToArray());
        }

        public static string ResolveLocalStorageDirectory(string inputPath)
        {
            if (!Directory.Exists(inputPath))
            {
                throw new DirectoryNotFoundException(inputPath);
            }

            var localStorageHash = HashUtility.ConvertToHashDirName("LocalStorage");
            var candidate = Path.Combine(inputPath, localStorageHash);
            return Directory.Exists(candidate) ? candidate : inputPath;
        }

        public static string EnsureDataRootDirectory(string dataRootPath)
        {
            Directory.CreateDirectory(dataRootPath);
            return Path.GetFullPath(dataRootPath);
        }

        public static string EnsureLocalStorageDirectory(string dataRootPath)
        {
            var dataRoot = EnsureDataRootDirectory(dataRootPath);
            var localStorageDir = Path.Combine(dataRoot, HashUtility.ConvertToHashDirName("LocalStorage"));
            Directory.CreateDirectory(localStorageDir);
            return localStorageDir;
        }

        public static string EnsureResourceRootDirectory(string dataRootPath)
        {
            var resourceRoot = Path.Combine(EnsureLocalStorageDirectory(dataRootPath), HashUtility.ConvertToHashDirName("Resources"));
            Directory.CreateDirectory(resourceRoot);
            return resourceRoot;
        }

        public static string EnsureResourceFileDirectory(string dataRootPath)
        {
            var directory = Path.Combine(EnsureResourceRootDirectory(dataRootPath), HashUtility.ConvertToHashDirName("Files"));
            Directory.CreateDirectory(directory);
            return directory;
        }

        public static string EnsureResourceAssetBundleDirectory(string dataRootPath)
        {
            var directory = Path.Combine(EnsureResourceRootDirectory(dataRootPath), HashUtility.ConvertToHashDirName("AssetBundles"));
            Directory.CreateDirectory(directory);
            return directory;
        }

        public static string EnsureMasterDataDirectory(string dataRootPath)
        {
            var directory = Path.Combine(EnsureResourceRootDirectory(dataRootPath), HashUtility.ConvertToHashDirName("MasterData"));
            Directory.CreateDirectory(directory);
            return directory;
        }

        public static string EnsureSqliteDirectory(string dataRootPath)
        {
            var directory = Path.Combine(EnsureLocalStorageDirectory(dataRootPath), HashUtility.ConvertToHashDirName("SQLite"));
            Directory.CreateDirectory(directory);
            return directory;
        }

        public static string ResolveResourceRootDirectory(string inputPath)
        {
            return Path.Combine(ResolveLocalStorageDirectory(inputPath), HashUtility.ConvertToHashDirName("Resources"));
        }

        public static string ResolveResourceFileDirectory(string inputPath)
        {
            return Path.Combine(ResolveResourceRootDirectory(inputPath), HashUtility.ConvertToHashDirName("Files"));
        }

        public static string ResolveResourceAssetBundleDirectory(string inputPath)
        {
            return Path.Combine(ResolveResourceRootDirectory(inputPath), HashUtility.ConvertToHashDirName("AssetBundles"));
        }

        public static string ResolveMasterDataDirectory(string inputPath)
        {
            return Path.Combine(ResolveResourceRootDirectory(inputPath), HashUtility.ConvertToHashDirName("MasterData"));
        }

        public static string ResolveSqliteDirectory(string inputPath)
        {
            var direct = inputPath;
            if (Directory.Exists(direct) && Directory.EnumerateFiles(direct).Any())
            {
                if (Path.GetFileName(direct).Equals("SQLite", StringComparison.OrdinalIgnoreCase))
                {
                    return direct;
                }

                if (Directory.EnumerateFiles(direct).Any(IsLikelySqliteStorageFile))
                {
                    return direct;
                }
            }

            var localStorageDir = ResolveLocalStorageDirectory(inputPath);
            var sqliteHash = HashUtility.ConvertToHashDirName("SQLite");
            var sqliteDir = Path.Combine(localStorageDir, sqliteHash);
            if (!Directory.Exists(sqliteDir))
            {
                throw new DirectoryNotFoundException($"SQLite storage directory not found at {sqliteDir}");
            }

            return sqliteDir;
        }

        private static bool IsLikelySqliteStorageFile(string path)
        {
            return Path.GetFileName(path).Length > 0 && !Directory.Exists(path);
        }
    }
}