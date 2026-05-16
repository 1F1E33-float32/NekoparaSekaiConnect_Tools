using MessagePack;

namespace Downloader.Crypto.Models
{
    public sealed class PokkeRawPayload
    {
        public string? Ctag { get; set; }
        public int Status { get; set; }
        public PokkeRawError[]? Errors { get; set; }
        public byte[]? Payload { get; set; }
    }

    [MessagePackObject(true)]
    public sealed class PokkeRawError
    {
        public int code { get; set; }
        public string? message { get; set; }
    }
}
