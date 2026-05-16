using Downloader.IO.Models;
using Downloader.Logging.Interfaces;

namespace Downloader.Network
{
    internal sealed class RemoteResourceSizeResolver : IDisposable
    {
        private readonly Dictionary<string, RemoteResourceSize> cache = new(StringComparer.Ordinal);
        private readonly HttpClient httpClient = new();
        private readonly ILogger logger;

        public RemoteResourceSizeResolver(ILogger logger)
        {
            this.logger = logger;
        }

        public RemoteResourceSize GetSize(ResourceDownloadItem item)
        {
            if (cache.TryGetValue(item.RemoteUrl, out var cached))
            {
                return cached;
            }

            var size = RequestSize(item);
            cache[item.RemoteUrl] = size;
            return size;
        }

        private RemoteResourceSize RequestSize(ResourceDownloadItem item)
        {
            try
            {
                using var request = new HttpRequestMessage(HttpMethod.Head, item.RemoteUrl);
                using var response = httpClient.Send(request, HttpCompletionOption.ResponseHeadersRead);
                if (!response.IsSuccessStatusCode)
                {
                    logger.Warning($"HEAD failed for {item.Kind}: {item.Name} HTTP {(int)response.StatusCode}");
                    return new RemoteResourceSize(false, null);
                }

                return new RemoteResourceSize(true, response.Content.Headers.ContentLength);
            }
            catch (Exception ex) when (ex is HttpRequestException or IOException or TaskCanceledException)
            {
                logger.Warning($"HEAD failed for {item.Kind}: {item.Name} ({ex.Message})");
                return new RemoteResourceSize(false, null);
            }
        }

        public void Dispose()
        {
            httpClient.Dispose();
        }
    }
}
