using Downloader.Network.Interfaces;

namespace Downloader.Cli.Models
{
    internal sealed class ResourceUpdateOptions : IResourceApiOptions
    {
        public required string DataRootPath { get; init; }
        public string Language { get; init; } = "ja-Jpan";
        public string Platform { get; init; } = "iOS";
        public string? Uuid { get; init; }
        public long UserId { get; init; }
        public string? SessionId { get; init; }
        public string? ActionToken { get; init; }
        public string? Ctag { get; init; }
        public long? ActionTime { get; init; }
        public string? RevisionFile { get; init; }
        public string? RevisionAssetBundle { get; init; }
        public string? RevisionMasterData { get; init; }
        public int? Limit { get; init; }
        public int MaxConcurrency { get; init; } = 32;
        public int MaxRetryCount { get; init; } = 10;
        public bool DryRun { get; init; }
    }
}
