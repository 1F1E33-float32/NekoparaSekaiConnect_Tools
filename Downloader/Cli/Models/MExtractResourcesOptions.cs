namespace Downloader.Cli.Models
{
    internal sealed class ExtractResourcesOptions
    {
        public required string DataRootPath { get; init; }
        public string? OutputPath { get; init; }
        public int? Limit { get; init; }
    }
}
