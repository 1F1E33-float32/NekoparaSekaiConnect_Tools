namespace Downloader.IO.Models
{
    internal enum ResourceKind
    {
        File,
        AssetBundle,
        MasterData
    }

    internal sealed record ResourceDownloadItem(
        ResourceKind Kind,
        string Name,
        string Language,
        string Revision,
        string CryptoKey,
        long ExpectedSize,
        string RemoteUrl,
        string LocalPath);

    internal sealed record MasterDataDownloadItem(
        ResourceKind Kind,
        string Name,
        string Language,
        string Revision,
        long ExpectedSize,
        string LocalPath);

    internal sealed record LocalResourceState(
        string Name,
        string Language,
        string Revision,
        string CryptoKey);

    internal sealed record LocalResourceRecord(
        ResourceKind Kind,
        string Id,
        string Name,
        string Language,
        string Revision,
        string CryptoKey);

    internal sealed record ResourceValidationResult(
        ResourceDownloadItem Item,
        bool IsValid,
        string Reason,
        long? ActualSize);

    internal sealed record RemoteResourceSize(
        bool Exists,
        long? ContentLength);

    internal sealed record MasterDataValidationResult(
        MasterDataDownloadItem Item,
        bool IsValid,
        string Reason,
        long? ActualSize);

    internal sealed record ResourceUpdatePlan(
        ResourceValidationResult[] Results,
        MasterDataValidationResult[] MasterDataResults)
    {
        public ResourceDownloadItem[] DownloadItems { get; } = Results
            .Where(static result => !result.IsValid)
            .Select(static result => result.Item)
            .ToArray();

        public MasterDataDownloadItem[] MasterDataDownloadItems { get; } = MasterDataResults
            .Where(static result => !result.IsValid)
            .Select(static result => result.Item)
            .ToArray();

        public int VerifiedCount { get; } =
            Results.Count(static result => result.IsValid) +
            MasterDataResults.Count(static result => result.IsValid);

        public int DownloadCount => DownloadItems.Length + MasterDataDownloadItems.Length;
    }
}
