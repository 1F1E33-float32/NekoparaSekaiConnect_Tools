using Microsoft.Data.Sqlite;
using Downloader.Crypto;
using Downloader.IO.Models;
using Downloader.Network.Models;

namespace Downloader.IO
{
    internal sealed class ResourceUpdateSqliteStore
    {
        private const string FileDatabaseName = "LocalResourceFileMst.db";
        private const string AssetBundleDatabaseName = "LocalResourceAssetBundleMst.db";
        private const string MasterDataDatabaseName = "LocalResourceMasterDataMst.db";

        private const string FileTable = "LocalResourceFileMstRecord";
        private const string AssetBundleTable = "LocalResourceAssetBundleMstRecord";
        private const string MasterDataTable = "LocalResourceMasterDataMstRecord";

        public string EnsureSqliteDirectory(string dataRootPath)
        {
            return LocalStoragePaths.EnsureSqliteDirectory(dataRootPath);
        }

        public Dictionary<string, LocalResourceState> LoadFileRecords(string sqliteDir)
        {
            using var connection = OpenDatabase(sqliteDir, FileDatabaseName);
            EnsureLocalResourceTable(connection, FileTable, includeCryptoKey: true, includeExpire: true);
            return LoadLocalResourceRecords(connection, FileTable);
        }

        public Dictionary<string, LocalResourceState> LoadAssetBundleRecords(string sqliteDir)
        {
            using var connection = OpenDatabase(sqliteDir, AssetBundleDatabaseName);
            EnsureLocalResourceTable(connection, AssetBundleTable, includeCryptoKey: true, includeExpire: true);
            return LoadLocalResourceRecords(connection, AssetBundleTable);
        }

        public Dictionary<string, LocalResourceState> LoadMasterDataRecords(string sqliteDir)
        {
            using var connection = OpenDatabase(sqliteDir, MasterDataDatabaseName);
            EnsureLocalResourceTable(connection, MasterDataTable, includeCryptoKey: false, includeExpire: false);
            return LoadLocalResourceRecords(connection, MasterDataTable, includeCryptoKey: false);
        }

        public LocalResourceRecord[] LoadAllResourceRecords(string sqliteDir)
        {
            using var fileConnection = OpenDatabase(sqliteDir, FileDatabaseName);
            EnsureLocalResourceTable(fileConnection, FileTable, includeCryptoKey: true, includeExpire: true);
            var fileRecords = LoadLocalResourceRecordList(fileConnection, FileTable, ResourceKind.File);

            using var assetBundleConnection = OpenDatabase(sqliteDir, AssetBundleDatabaseName);
            EnsureLocalResourceTable(assetBundleConnection, AssetBundleTable, includeCryptoKey: true, includeExpire: true);
            var assetBundleRecords = LoadLocalResourceRecordList(assetBundleConnection, AssetBundleTable, ResourceKind.AssetBundle);

            using var masterDataConnection = OpenDatabase(sqliteDir, MasterDataDatabaseName);
            EnsureLocalResourceTable(masterDataConnection, MasterDataTable, includeCryptoKey: false, includeExpire: false);
            var masterDataRecords = LoadLocalResourceRecordList(
                masterDataConnection,
                MasterDataTable,
                ResourceKind.MasterData,
                includeCryptoKey: false);

            return fileRecords.Concat(assetBundleRecords).Concat(masterDataRecords).ToArray();
        }

        public void UpsertDownloadedResources(string sqliteDir, IEnumerable<ResourceDownloadItem> items)
        {
            var groups = items.GroupBy(static item => item.Kind).ToDictionary(static group => group.Key, static group => group.ToArray());
            if (groups.TryGetValue(ResourceKind.File, out var fileItems))
            {
                using var connection = OpenDatabase(sqliteDir, FileDatabaseName);
                EnsureLocalResourceTable(connection, FileTable, includeCryptoKey: true, includeExpire: true);
                UpsertFileOrAssetBundleRecords(connection, FileTable, fileItems.Select(ToLocalResourceRecord));
            }

            if (groups.TryGetValue(ResourceKind.AssetBundle, out var assetBundleItems))
            {
                using var connection = OpenDatabase(sqliteDir, AssetBundleDatabaseName);
                EnsureLocalResourceTable(connection, AssetBundleTable, includeCryptoKey: true, includeExpire: true);
                UpsertFileOrAssetBundleRecords(connection, AssetBundleTable, assetBundleItems.Select(ToLocalResourceRecord));
            }
        }

        public DownloadedResourceRecordWriter CreateDownloadedResourceRecordWriter(string sqliteDir)
        {
            return new DownloadedResourceRecordWriter(sqliteDir);
        }

        public void ReplaceMasterDataRecords(string sqliteDir, string language, IReadOnlyList<ResourceMasterDataMstRecord> records)
        {
            using var connection = OpenDatabase(sqliteDir, MasterDataDatabaseName);
            EnsureLocalResourceTable(connection, MasterDataTable, includeCryptoKey: false, includeExpire: false);
            ReplaceMasterDataRecords(connection, records.Select(record =>
            {
                var name = record.name ?? string.Empty;
                return new LocalResourceDbRecord(
                    name,
                    language,
                    name,
                    record.revision ?? string.Empty,
                    string.Empty);
            }));
        }

        public void UpsertMasterDataRecord(string sqliteDir, MasterDataDownloadItem item)
        {
            using var connection = OpenDatabase(sqliteDir, MasterDataDatabaseName);
            EnsureLocalResourceTable(connection, MasterDataTable, includeCryptoKey: false, includeExpire: false);
            UpsertMasterDataRecords(connection, [
                new LocalResourceDbRecord(
                    item.Name,
                    item.Language,
                    item.Name,
                    item.Revision,
                    string.Empty)
            ]);
        }

        private static SqliteConnection OpenDatabase(string sqliteDir, string originalDatabaseName)
        {
            Directory.CreateDirectory(sqliteDir);
            var hashedName = HashUtility.ConvertToHash(originalDatabaseName);
            var path = Path.Combine(sqliteDir, hashedName);
            var exists = File.Exists(path);
            var connection = new SqliteConnection($"Data Source={path}");
            connection.Open();
            SqliteHelpers.ExecuteNonQuery(connection, $"PRAGMA key = '{HashUtility.GetSqlCipherPassword(hashedName)}';");
            if (!exists)
            {
                SqliteHelpers.ExecuteNonQuery(connection, "PRAGMA cipher_compatibility = 4;");
            }

            SqliteHelpers.ExecuteScalar(connection, "SELECT count(*) FROM sqlite_master;");
            return connection;
        }

        private static void EnsureLocalResourceTable(SqliteConnection connection, string table, bool includeCryptoKey, bool includeExpire)
        {
            SqliteHelpers.ExecuteNonQuery(connection, $"""
                                                       CREATE TABLE IF NOT EXISTS {SqliteHelpers.QuoteIdentifier(table)} (
                                                           id TEXT PRIMARY KEY NOT NULL,
                                                           language TEXT NOT NULL,
                                                           name TEXT NOT NULL,
                                                           revision TEXT NOT NULL
                                                       );
                                                       """);

            var columns = SqliteHelpers.GetColumnNames(connection, table).ToHashSet(StringComparer.OrdinalIgnoreCase);
            if (includeCryptoKey && !columns.Contains("cryptoKey"))
            {
                SqliteHelpers.ExecuteNonQuery(
                    connection,
                    $"ALTER TABLE {SqliteHelpers.QuoteIdentifier(table)} ADD COLUMN cryptoKey TEXT NOT NULL DEFAULT '';");
            }

            if (includeExpire && !columns.Contains("expire"))
            {
                SqliteHelpers.ExecuteNonQuery(
                    connection,
                    $"ALTER TABLE {SqliteHelpers.QuoteIdentifier(table)} ADD COLUMN expire TEXT;");
            }
        }

        private static Dictionary<string, LocalResourceState> LoadLocalResourceRecords(
            SqliteConnection connection,
            string table,
            bool includeCryptoKey = true)
        {
            var result = new Dictionary<string, LocalResourceState>(StringComparer.Ordinal);
            using var command = connection.CreateCommand();
            command.CommandText = includeCryptoKey
                ? $"""
                   SELECT id, language, name, revision, cryptoKey
                   FROM {SqliteHelpers.QuoteIdentifier(table)};
                   """
                : $"""
                   SELECT id, language, name, revision
                   FROM {SqliteHelpers.QuoteIdentifier(table)};
                   """;
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var id = reader.GetString(0);
                var state = new LocalResourceState(
                    reader.GetString(2),
                    reader.GetString(1),
                    reader.GetString(3),
                    includeCryptoKey ? reader.GetString(4) : string.Empty);
                if (!string.IsNullOrWhiteSpace(id))
                {
                    result[id] = state;
                }
            }

            return result;
        }

        private static LocalResourceRecord[] LoadLocalResourceRecordList(
            SqliteConnection connection,
            string table,
            ResourceKind kind,
            bool includeCryptoKey = true)
        {
            var result = new List<LocalResourceRecord>();
            using var command = connection.CreateCommand();
            command.CommandText = includeCryptoKey
                ? $"""
                   SELECT id, language, name, revision, cryptoKey
                   FROM {SqliteHelpers.QuoteIdentifier(table)};
                   """
                : $"""
                   SELECT id, language, name, revision
                   FROM {SqliteHelpers.QuoteIdentifier(table)};
                   """;
            using var reader = command.ExecuteReader();
            while (reader.Read())
            {
                var id = reader.GetString(0);
                if (string.IsNullOrWhiteSpace(id))
                {
                    continue;
                }

                result.Add(new LocalResourceRecord(
                    kind,
                    id,
                    reader.GetString(2),
                    reader.GetString(1),
                    reader.GetString(3),
                    includeCryptoKey ? reader.GetString(4) : string.Empty));
            }

            return result.ToArray();
        }

        private static void UpsertFileOrAssetBundleRecords(
            SqliteConnection connection,
            string table,
            IEnumerable<LocalResourceDbRecord> records)
        {
            using var transaction = connection.BeginTransaction();
            foreach (var record in records.Where(static record => !string.IsNullOrWhiteSpace(record.Id)))
            {
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = $"""
                                       INSERT OR REPLACE INTO {SqliteHelpers.QuoteIdentifier(table)}
                                           (id, language, name, revision, cryptoKey, expire)
                                       VALUES
                                           ($id, $language, $name, $revision, $cryptoKey, $expire);
                                       """;
                command.Parameters.AddWithValue("$id", record.Id);
                command.Parameters.AddWithValue("$language", record.Language);
                command.Parameters.AddWithValue("$name", record.Name);
                command.Parameters.AddWithValue("$revision", record.Revision);
                command.Parameters.AddWithValue("$cryptoKey", record.CryptoKey);
                command.Parameters.AddWithValue("$expire", DateTimeOffset.MaxValue.ToString("O"));
                command.ExecuteNonQuery();
            }

            transaction.Commit();
        }

        private static void ReplaceMasterDataRecords(
            SqliteConnection connection,
            IEnumerable<LocalResourceDbRecord> records)
        {
            using var transaction = connection.BeginTransaction();
            SqliteHelpers.ExecuteNonQuery(connection, $"DELETE FROM {SqliteHelpers.QuoteIdentifier(MasterDataTable)};");
            UpsertMasterDataRecords(connection, records, transaction);

            transaction.Commit();
        }

        private static void UpsertMasterDataRecords(
            SqliteConnection connection,
            IEnumerable<LocalResourceDbRecord> records,
            SqliteTransaction? transaction = null)
        {
            foreach (var record in records.Where(static record => !string.IsNullOrWhiteSpace(record.Id)))
            {
                using var command = connection.CreateCommand();
                command.Transaction = transaction;
                command.CommandText = $"""
                                       INSERT OR REPLACE INTO {SqliteHelpers.QuoteIdentifier(MasterDataTable)}
                                           (id, language, name, revision)
                                       VALUES
                                           ($id, $language, $name, $revision);
                                       """;
                command.Parameters.AddWithValue("$id", record.Id);
                command.Parameters.AddWithValue("$language", record.Language);
                command.Parameters.AddWithValue("$name", record.Name);
                command.Parameters.AddWithValue("$revision", record.Revision);
                command.ExecuteNonQuery();
            }
        }

        private sealed record LocalResourceDbRecord(
            string Id,
            string Language,
            string Name,
            string Revision,
            string CryptoKey);

        private static LocalResourceDbRecord ToLocalResourceRecord(ResourceDownloadItem item)
        {
            return new LocalResourceDbRecord(
                item.Name,
                item.Language,
                item.Name,
                item.Revision,
                item.CryptoKey);
        }

        internal sealed class DownloadedResourceRecordWriter : IDisposable
        {
            private readonly object syncRoot = new();
            private readonly SqliteConnection fileConnection;
            private readonly SqliteConnection assetBundleConnection;

            public DownloadedResourceRecordWriter(string sqliteDir)
            {
                fileConnection = OpenDatabase(sqliteDir, FileDatabaseName);
                EnsureLocalResourceTable(fileConnection, FileTable, includeCryptoKey: true, includeExpire: true);

                assetBundleConnection = OpenDatabase(sqliteDir, AssetBundleDatabaseName);
                EnsureLocalResourceTable(assetBundleConnection, AssetBundleTable, includeCryptoKey: true, includeExpire: true);
            }

            public void Upsert(ResourceDownloadItem item)
            {
                lock (syncRoot)
                {
                    switch (item.Kind)
                    {
                        case ResourceKind.File:
                            UpsertFileOrAssetBundleRecords(fileConnection, FileTable, [ToLocalResourceRecord(item)]);
                            break;
                        case ResourceKind.AssetBundle:
                            UpsertFileOrAssetBundleRecords(assetBundleConnection, AssetBundleTable, [ToLocalResourceRecord(item)]);
                            break;
                        case ResourceKind.MasterData:
                            throw new InvalidOperationException("MasterData records are not handled by the File/AssetBundle record writer.");
                        default:
                            throw new ArgumentOutOfRangeException(nameof(item), item.Kind, "Unknown resource kind.");
                    }
                }
            }

            public void Dispose()
            {
                fileConnection.Dispose();
                assetBundleConnection.Dispose();
            }
        }
    }
}
