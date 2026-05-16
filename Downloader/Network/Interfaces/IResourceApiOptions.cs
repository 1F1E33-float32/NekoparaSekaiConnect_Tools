namespace Downloader.Network.Interfaces
{
    internal interface IResourceApiOptions
    {
        string Language { get; }
        string Platform { get; }
        string? Uuid { get; }
        long UserId { get; }
        string? SessionId { get; }
        string? ActionToken { get; }
        string? Ctag { get; }
        long? ActionTime { get; }
    }
}
