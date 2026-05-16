using Downloader.Cli;
using Downloader.Cli.Models;
using Downloader.Logging;
using Downloader.Logging.Interfaces;

namespace Downloader
{
    internal static class Program
    {
        private static async Task<int> Main(string[] args)
        {
            SQLitePCL.Batteries_V2.Init();
            var logger = new ConsoleLogger();

            if (args.Length == 0 || args[0] is "-h" or "--help" or "help")
            {
                PrintUsage(logger);
                return args.Length == 0 ? 1 : 0;
            }

            try
            {
                return args[0] switch
                {
                    "update-resources" => await ResourceUpdateTask.RunAsync(ParseUpdateOptions(args), logger),
                    "extract-resources" => await ExtractResourcesTask.RunAsync(ParseExtractOptions(args), logger),
                    _ => throw new ArgumentException($"Unknown command '{args[0]}'.")
                };
            }
            catch (ArgumentException ex)
            {
                logger.Error(ex.Message);
                logger.EmptyLine();
                PrintUsage(logger);
                return 1;
            }
        }

        private static ResourceUpdateOptions ParseUpdateOptions(string[] args)
        {
            if (args.Length < 2)
            {
                throw new ArgumentException("Command 'update-resources' requires <data_root_dir>.");
            }

            var values = ParseNamedOptions(args.Skip(2).ToArray());
            return new ResourceUpdateOptions
            {
                DataRootPath = args[1],
                Language = GetOption(values, "language", "NEKOCONNE_LANGUAGE") ?? "ja-Jpan",
                Platform = GetOption(values, "platform", "NEKOCONNE_PLATFORM") ?? "iOS",
                Uuid = GetOption(values, "uuid", "NEKOCONNE_UUID"),
                UserId = TryGetLong(values, "user-id") ?? TryGetLongEnvironment("NEKOCONNE_USER_ID") ?? 0,
                SessionId = GetOption(values, "session-id", "NEKOCONNE_SESSION_ID"),
                ActionToken = GetOption(values, "action-token", "NEKOCONNE_ACTION_TOKEN"),
                Ctag = GetOption(values, "ctag", "NEKOCONNE_CTAG"),
                ActionTime = TryGetLong(values, "action-time") ?? TryGetLongEnvironment("NEKOCONNE_ACTION_TIME"),
                RevisionFile = GetOption(values, "revision-file", "NEKOCONNE_REVISION_FILE"),
                RevisionAssetBundle = GetOption(values, "revision-asset-bundle", "NEKOCONNE_REVISION_ASSET_BUNDLE"),
                RevisionMasterData = GetOption(values, "revision-master-data", "NEKOCONNE_REVISION_MASTER_DATA"),
                Limit = TryGetInt(values, "limit"),
                MaxConcurrency = TryGetInt(values, "threads") ?? 32,
                MaxRetryCount = TryGetInt(values, "retries") ?? 10,
                DryRun = values.ContainsKey("dry-run")
            };
        }

        private static ExtractResourcesOptions ParseExtractOptions(string[] args)
        {
            if (args.Length < 2)
            {
                throw new ArgumentException("Command 'extract-resources' requires <data_root_dir>.");
            }

            var values = ParseNamedOptions(args.Skip(2).ToArray());
            return new ExtractResourcesOptions
            {
                DataRootPath = args[1],
                OutputPath = GetOption(values, "output", "NEKOCONNE_EXTRACT_OUTPUT"),
                Limit = TryGetInt(values, "limit")
            };
        }

        private static Dictionary<string, string?> ParseNamedOptions(string[] args)
        {
            var values = new Dictionary<string, string?>(StringComparer.OrdinalIgnoreCase);
            for (var i = 0; i < args.Length; i++)
            {
                var arg = args[i];
                if (!arg.StartsWith("--", StringComparison.Ordinal))
                {
                    throw new ArgumentException($"Unexpected argument '{arg}'.");
                }

                var key = arg[2..];
                if (key.Length == 0)
                {
                    throw new ArgumentException("Empty option name.");
                }

                if (key is "dry-run")
                {
                    values[key] = null;
                    continue;
                }

                if (i + 1 >= args.Length || args[i + 1].StartsWith("--", StringComparison.Ordinal))
                {
                    throw new ArgumentException($"Option '{arg}' requires a value.");
                }

                values[key] = args[++i];
            }

            return values;
        }

        private static string? GetOption(IReadOnlyDictionary<string, string?> values, string key, string environmentName)
        {
            return values.TryGetValue(key, out var value) ? value : Environment.GetEnvironmentVariable(environmentName);
        }

        private static int? TryGetInt(IReadOnlyDictionary<string, string?> values, string key)
        {
            if (!values.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            return int.TryParse(value, out var parsed) && parsed > 0
                ? parsed
                : throw new ArgumentException($"Option '--{key}' must be a positive integer.");
        }

        private static long? TryGetLong(IReadOnlyDictionary<string, string?> values, string key)
        {
            if (!values.TryGetValue(key, out var value) || string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            return long.TryParse(value, out var parsed)
                ? parsed
                : throw new ArgumentException($"Option '--{key}' must be a 64-bit integer.");
        }

        private static long? TryGetLongEnvironment(string environmentName)
        {
            var value = Environment.GetEnvironmentVariable(environmentName);
            if (string.IsNullOrWhiteSpace(value))
            {
                return null;
            }

            return long.TryParse(value, out var parsed)
                ? parsed
                : throw new ArgumentException($"Environment variable '{environmentName}' must be a 64-bit integer.");
        }

        private static void PrintUsage(ILogger logger)
        {
            logger.Info("Usage:");
            logger.Info("  Downloader update-resources <data_root_dir> [options]");
            logger.Info("  Downloader extract-resources <data_root_dir> [options]");
            logger.EmptyLine();
            logger.Info("Update options:");
            logger.Info("  --language <tag>       Language-script tag, defaults to ja-Jpan");
            logger.Info("  --platform <name>      Platform string, defaults to iOS");
            logger.Info("  --uuid <value>         Pokke request uuid, defaults to empty");
            logger.Info("  --user-id <value>      Pokke request userId, defaults to 0");
            logger.Info("  --session-id <value>   Pokke request sessionId, defaults to empty");
            logger.Info("  --action-token <value> Pokke request actionToken, defaults to empty");
            logger.Info("  --ctag <value>         Pokke request ctag, defaults to empty");
            logger.Info("  --action-time <value>  Pokke request actionTime, defaults to current FileTime");
            logger.Info("  --limit <count>        Limit File and AssetBundle records only");
            logger.Info("  --threads <count>      Download concurrency, defaults to 32");
            logger.Info("  --retries <count>      Max retry count per resource on network errors, defaults to 10");
            logger.Info("  --revision-file <rev>  Override ResourceManager.RevisionFile");
            logger.Info("  --revision-asset-bundle <rev> Override ResourceManager.RevisionAssetBundle");
            logger.Info("  --revision-master-data <rev> Override ResourceManager.RevisionMasterData");
            logger.Info("  --dry-run              Request API data but do not write SQLite or download files");
            logger.EmptyLine();
            logger.Info("Extract options:");
            logger.Info("  --output <dir>         Output directory, defaults to <data_root_dir>/ExtractedResources");
            logger.Info("  --limit <count>        Limit File and AssetBundle records only");
            logger.EmptyLine();
            logger.Info("The tool updates resource SQLite records and downloads missing/invalid File and AssetBundle resources.");
            logger.Info("The extractor restores original resource names and paths, decrypting files with local cryptoKey values.");
        }
    }
}