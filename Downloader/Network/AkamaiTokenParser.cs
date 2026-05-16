using Downloader.Network.Models;

namespace Downloader.Network
{
    internal static class AkamaiTokenParser
    {
        private const char TokenNameSeparator = '=';
        private const char TokenPartSeparator = '~';

        public static AkamaiToken Parse(string token)
        {
            if (string.IsNullOrWhiteSpace(token))
            {
                throw new ArgumentException("Akamai token is empty.", nameof(token));
            }

            var nameSeparatorIndex = token.IndexOf(TokenNameSeparator, StringComparison.Ordinal);
            if (nameSeparatorIndex <= 0 || nameSeparatorIndex == token.Length - 1)
            {
                throw new FormatException("Akamai token does not contain a valid token name.");
            }

            var name = token[..nameSeparatorIndex];
            var values = ParseValues(token[(nameSeparatorIndex + 1)..]);
            return new AkamaiToken(
                name,
                RequireInt(values, "st"),
                RequireInt(values, "exp"),
                RequireString(values, "acl"),
                RequireString(values, "hmac"));
        }

        public static bool IsExpired(AkamaiToken token, int preExpireDurationSeconds)
        {
            return DateTimeOffset.UtcNow.ToUnixTimeSeconds() >= token.Exp - preExpireDurationSeconds;
        }

        public static string Format(AkamaiToken token)
        {
            return $"{token.Name}=st={token.St}~exp={token.Exp}~acl={token.Acl}~hmac={token.Hmac}";
        }

        private static Dictionary<string, string> ParseValues(string body)
        {
            var values = new Dictionary<string, string>(StringComparer.Ordinal);
            foreach (var part in body.Split(TokenPartSeparator, StringSplitOptions.None))
            {
                var separatorIndex = part.IndexOf(TokenNameSeparator, StringComparison.Ordinal);
                if (separatorIndex <= 0 || separatorIndex == part.Length - 1)
                {
                    continue;
                }

                values[part[..separatorIndex]] = part[(separatorIndex + 1)..];
            }

            return values;
        }

        private static int RequireInt(IReadOnlyDictionary<string, string> values, string key)
        {
            var value = RequireString(values, key);
            return int.TryParse(value, out var parsed)
                ? parsed
                : throw new FormatException($"Akamai token field '{key}' is not an integer.");
        }

        private static string RequireString(IReadOnlyDictionary<string, string> values, string key)
        {
            if (!values.TryGetValue(key, out var value) || string.IsNullOrEmpty(value))
            {
                throw new FormatException($"Akamai token field '{key}' is missing.");
            }

            return value;
        }
    }
}