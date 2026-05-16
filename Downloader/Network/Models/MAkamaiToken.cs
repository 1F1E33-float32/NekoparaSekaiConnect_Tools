namespace Downloader.Network.Models
{
    internal sealed record AkamaiToken(
        string Name,
        int St,
        int Exp,
        string Acl,
        string Hmac);
}