using Downloader.Network.Interfaces;
using Downloader.Network.Models;

namespace Downloader.Network
{
    internal static class PokkeRequestFactory
    {
        public static PokkeReqContainer<T> Create<T>(T payload, IResourceApiOptions options)
        {
            return new PokkeReqContainer<T>
            {
                uuid = options.Uuid,
                userId = options.UserId,
                sessionId = options.SessionId,
                actionToken = options.ActionToken,
                ctag = options.Ctag,
                actionTime = options.ActionTime ?? DateTimeOffset.UtcNow.ToFileTime(),
                payload = payload
            };
        }
    }
}
