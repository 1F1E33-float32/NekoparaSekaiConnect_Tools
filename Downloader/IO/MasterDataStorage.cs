using Downloader.Crypto;
using Downloader.IO.Models;

namespace Downloader.IO
{
    internal static class MasterDataStorage
    {
        public static void SaveEncrypted(MasterDataDownloadItem item, byte[] raw)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(item.LocalPath) ?? ".");
            var encrypted = raw.ToArray();
            ResourceCryptoUtility.XorDecrypt(encrypted, CreateKey(item.Name, item.Revision));
            File.WriteAllBytes(item.LocalPath, encrypted);
        }

        public static byte[] CreateKey(string tableName, string revision)
        {
            return ResourceCryptoUtility.GenerateXorKey(tableName + revision);
        }
    }
}
