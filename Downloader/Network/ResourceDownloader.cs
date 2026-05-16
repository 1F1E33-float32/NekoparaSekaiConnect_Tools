using Downloader.IO.Models;
using Downloader.Logging.Interfaces;
using System.Collections.Concurrent;

namespace Downloader.Network
{
    internal sealed class ResourceDownloader : IDisposable
    {
        private readonly HttpClient httpClient = new();
        private readonly ILogger logger;

        public ResourceDownloader(ILogger logger)
        {
            this.logger = logger;
            httpClient.Timeout = Timeout.InfiniteTimeSpan;
        }

        public async Task<int> DownloadAsync(
            IEnumerable<ResourceDownloadItem> items,
            int maxConcurrency,
            int maxRetryCount,
            Action<ResourceDownloadItem>? onDownloaded,
            CancellationToken cancellationToken)
        {
            var itemArray = items.ToArray();
            var count = 0;
            var failures = new ConcurrentBag<Exception>();
            await Parallel.ForEachAsync(
                itemArray,
                CreateParallelOptions(maxConcurrency, cancellationToken),
                async (item, token) =>
                {
                    try
                    {
                        var downloadedSize = await RetryAsync(
                            () => DownloadOneAsync(item, token),
                            maxRetryCount,
                            item.Kind.ToString(),
                            item.Name,
                            token);
                        onDownloaded?.Invoke(item);
                        Interlocked.Increment(ref count);
                        logger.Info($"Downloaded {item.Kind}: {item.Name} size={downloadedSize}");
                    }
                    catch (Exception ex)
                    {
                        failures.Add(new InvalidOperationException(
                            $"{item.Kind} download failed after {maxRetryCount} attempt(s): {item.Name} ({ex.Message})",
                            ex));
                        logger.Error($"{item.Kind} download failed after {maxRetryCount} attempt(s): {item.Name} ({ex.Message})");
                    }
                });

            if (!failures.IsEmpty)
            {
                throw new AggregateException("One or more resources failed to download.", failures);
            }

            return count;
        }

        private async Task<long> RetryAsync(
            Func<Task<long>> action,
            int maxRetryCount,
            string kind,
            string name,
            CancellationToken cancellationToken)
        {
            for (var attempt = 1; ; attempt++)
            {
                try
                {
                    return await action();
                }
                catch (Exception ex) when (IsRetryable(ex) && attempt < maxRetryCount)
                {
                    logger.Warning($"{kind} download failed, retry {attempt}/{maxRetryCount}: {name} ({ex.Message})");
                    await Task.Delay(GetRetryDelay(attempt), cancellationToken);
                }
            }
        }

        private async Task<long> DownloadOneAsync(ResourceDownloadItem item, CancellationToken cancellationToken)
        {
            Directory.CreateDirectory(Path.GetDirectoryName(item.LocalPath) ?? ".");
            var tempPath = item.LocalPath + ".download";
            if (File.Exists(tempPath))
            {
                File.Delete(tempPath);
            }

            try
            {
                using var response = await httpClient.GetAsync(item.RemoteUrl, HttpCompletionOption.ResponseHeadersRead, cancellationToken);
                if (!response.IsSuccessStatusCode)
                {
                    throw new HttpRequestException($"HTTP {(int)response.StatusCode} from {item.RemoteUrl}: {response.ReasonPhrase}");
                }

                var contentLength = response.Content.Headers.ContentLength;
                var expectedSize = contentLength ?? item.ExpectedSize;
                if (contentLength.HasValue && contentLength.Value != item.ExpectedSize)
                {
                    logger.Warning(
                        $"{item.Kind} size differs from master: {item.Name} master={item.ExpectedSize} cdn={contentLength.Value}");
                }

                await using (var input = await response.Content.ReadAsStreamAsync(cancellationToken))
                await using (var output = File.Create(tempPath))
                {
                    var buffer = new byte[128 * 1024];
                    long copied = 0;
                    while (true)
                    {
                        var read = await input.ReadAsync(buffer.AsMemory(0, buffer.Length), cancellationToken);
                        if (read == 0)
                        {
                            break;
                        }

                        await output.WriteAsync(buffer.AsMemory(0, read), cancellationToken);
                        copied += read;
                    }

                    if (copied != expectedSize)
                    {
                        throw new InvalidDataException(
                            $"Downloaded size mismatch for {item.Kind} '{item.Name}': expected {expectedSize}, got {copied}.");
                    }
                }

                var tempSize = new FileInfo(tempPath).Length;
                if (tempSize != expectedSize)
                {
                    throw new InvalidDataException(
                        $"Temp file size mismatch for {item.Kind} '{item.Name}': expected {expectedSize}, got {tempSize}.");
                }

                File.Move(tempPath, item.LocalPath, overwrite: true);
                return tempSize;
            }
            catch
            {
                if (File.Exists(tempPath))
                {
                    File.Delete(tempPath);
                }

                throw;
            }
        }

        public void Dispose()
        {
            httpClient.Dispose();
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
