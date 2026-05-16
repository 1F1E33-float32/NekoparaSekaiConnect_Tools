using System.Security.Cryptography;
using System.Text;

namespace Downloader.Crypto
{
    internal static class HashUtility
    {
        public const string LocalStorageHashSalt = "";
        public const string ResourceHashSalt = "daee";

        public static string ConvertToHash(string key, string salt = LocalStorageHashSalt)
        {
            var md5 = MD5.HashData(Encoding.UTF8.GetBytes(key + salt));
            return Convert.ToBase64String(md5).TrimEnd('=').Replace('+', '-').Replace('/', '_');
        }

        public static string ConvertToHashDirName(string key)
        {
            return ConvertToHash(key, LocalStorageHashSalt)[..4];
        }

        public static string ConvertToHashWithSplitSlash(string key, string salt)
        {
            return string.Join("/", key.Split('/').Select(part => ConvertToHash(part, salt)));
        }

        public static string ConvertToHashWithoutFileName(string key, string salt)
        {
            var directoryName = Path.GetDirectoryName(key.Replace('/', Path.DirectorySeparatorChar)) ?? string.Empty;
            var fileName = Path.GetFileName(key);
            return Path.Combine(ConvertToHashWithSplitSlash(directoryName.Replace(Path.DirectorySeparatorChar, '/'), salt), fileName)
                .Replace(Path.DirectorySeparatorChar, '/');
        }

        public static string GetSqlCipherPassword(string fileName)
        {
            return Convert.ToHexString(MD5.HashData(Encoding.UTF8.GetBytes(fileName))).ToLowerInvariant();
        }
    }
}