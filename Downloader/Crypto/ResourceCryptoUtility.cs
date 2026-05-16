using System.Security.Cryptography;
using System.Text;
using MessagePack;
using Downloader.Crypto.Models;

namespace Downloader.Crypto
{
    internal static class ResourceCryptoUtility
    {
        private const string AppMsgPackCryptKey = "26P36Ffn9ymNSxUt";
        private const string AppHashKeyEncoded = "*0h>%iZAAdrw[R5l(S+nEmzLp?|ld5QC.n(r'$l9JhqAYl#Iq+o5xK3'9m^872WbH@uIG0~6&zujCBC;zigI%o..,p2ZkQAO,iLjJjW;um1c}mrCSLPJ6$WwKS$=YX:<";
        private const string AppHashSaltEncoded = "Q?p%y):^p(N;}{5*";

        private static readonly byte[] AppMsgPackAesKey = Encoding.UTF8.GetBytes(ComputeAppHashString(AppMsgPackCryptKey, 16));

        public static byte[] GenerateXorKey(string keySource)
        {
            var hash1 = SHA512.HashData(Encoding.UTF8.GetBytes(keySource));
            var hash2 = SHA512.HashData(hash1);
            var key = new byte[128];
            hash1.CopyTo(key, 0);
            hash2.CopyTo(key, 64);
            return key;
        }

        public static void XorDecrypt(byte[] data, byte[] key)
        {
            XorDecrypt(data, key, 0);
        }

        public static void XorDecrypt(byte[] data, byte[] key, long position)
        {
            for (var i = 0; i < data.Length; i++)
            {
                data[i] ^= key[(position + i) % key.Length];
            }
        }

        public static byte[] EncodeApiPayload<T>(T payload, MessagePackSerializerOptions options)
        {
            var packed = MessagePackSerializer.Serialize(payload, options);
            return BasicEncrypt(AppMsgPackAesKey, packed);
        }

        public static T DecodeApiPayload<T>(byte[] encrypted, MessagePackSerializerOptions options)
        {
            var packed = BasicDecrypt(AppMsgPackAesKey, encrypted);
            return MessagePackSerializer.Deserialize<T>(packed, options);
        }

        public static PokkeRawPayload DecodeApiRawPayload(byte[] encrypted, MessagePackSerializerOptions options)
        {
            var packed = BasicDecrypt(AppMsgPackAesKey, encrypted);
            var reader = new MessagePackReader(packed);
            var result = new PokkeRawPayload();

            if (reader.TryReadNil())
            {
                return result;
            }

            var mapCount = reader.ReadMapHeader();
            for (var i = 0; i < mapCount; i++)
            {
                var key = reader.ReadString();
                switch (key)
                {
                    case "ctag":
                        result.Ctag = reader.TryReadNil() ? null : reader.ReadString();
                        break;
                    case "status":
                        result.Status = reader.ReadInt32();
                        break;
                    case "errors":
                        result.Errors = ReadValue<PokkeRawError[]>(packed, ref reader, options);
                        break;
                    case "payload":
                        result.Payload = ReadRawValue(packed, ref reader);
                        break;
                    default:
                        reader.Skip();
                        break;
                }
            }

            return result;
        }

        public static byte[] ExtractRawMapValue(byte[] rawMap, string targetKey)
        {
            var reader = new MessagePackReader(rawMap);
            if (reader.TryReadNil())
            {
                throw new InvalidDataException("Raw payload is nil.");
            }

            var mapCount = reader.ReadMapHeader();
            for (var i = 0; i < mapCount; i++)
            {
                var key = reader.ReadString();
                if (string.Equals(key, targetKey, StringComparison.Ordinal))
                {
                    return ReadRawValue(rawMap, ref reader);
                }

                reader.Skip();
            }

            throw new InvalidDataException($"Raw payload does not contain '{targetKey}'.");
        }

        private static string ComputeAppHashString(string text, int maxLength)
        {
            var hashKey = Encoding.UTF8.GetBytes(AppCryptoConfigConvert(AppHashKeyEncoded));
            var salt = AppCryptoConfigConvert(AppHashSaltEncoded);
            using var hmac = new HMACSHA256(hashKey);
            var hash = hmac.ComputeHash(Encoding.UTF8.GetBytes(salt + text));
            if (maxLength > 0 && hash.Length > maxLength)
            {
                var trimmed = new byte[maxLength];
                Array.Copy(hash, (hash.Length - maxLength) / 2, trimmed, 0, maxLength);
                hash = trimmed;
            }

            var base64 = Convert.ToBase64String(hash);
            if (maxLength > 0 && base64.Length > maxLength)
            {
                return base64.Substring((base64.Length - maxLength) / 2, maxLength);
            }

            return base64;
        }

        private static string AppCryptoConfigConvert(string key)
        {
            var chars = new char[key.Length / 2];
            for (var i = 1; i < key.Length; i += 2)
            {
                chars[i / 2] = key[i];
            }

            return new string(chars);
        }

        private static byte[] BasicEncrypt(byte[] cryptoKey, byte[] data)
        {
            using var aes = Aes.Create();
            aes.BlockSize = cryptoKey.Length * 8;
            aes.KeySize = cryptoKey.Length * 8;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;
            aes.GenerateIV();
            aes.Key = cryptoKey;

            var input = new byte[aes.IV.Length + data.Length];
            Buffer.BlockCopy(aes.IV, 0, input, 0, aes.IV.Length);
            Buffer.BlockCopy(data, 0, input, aes.IV.Length, data.Length);

            using var encryptor = aes.CreateEncryptor();
            return encryptor.TransformFinalBlock(input, 0, input.Length);
        }

        private static byte[] BasicDecrypt(byte[] cryptoKey, byte[] data)
        {
            if (data.Length == 0)
            {
                return data;
            }

            var iv = new byte[cryptoKey.Length];
            var encrypted = new byte[data.Length - cryptoKey.Length];
            Buffer.BlockCopy(data, 0, iv, 0, iv.Length);
            Buffer.BlockCopy(data, iv.Length, encrypted, 0, encrypted.Length);

            using var aes = Aes.Create();
            aes.BlockSize = cryptoKey.Length * 8;
            aes.KeySize = cryptoKey.Length * 8;
            aes.IV = iv;
            aes.Key = cryptoKey;
            aes.Mode = CipherMode.CBC;
            aes.Padding = PaddingMode.PKCS7;

            using var decryptor = aes.CreateDecryptor();
            return decryptor.TransformFinalBlock(encrypted, 0, encrypted.Length);
        }

        private static T? ReadValue<T>(byte[] packed, ref MessagePackReader reader, MessagePackSerializerOptions options)
        {
            if (reader.NextMessagePackType == MessagePackType.Nil)
            {
                reader.ReadNil();
                return default;
            }

            var raw = ReadRawValue(packed, ref reader);
            return MessagePackSerializer.Deserialize<T>(raw, options);
        }

        private static byte[] ReadRawValue(byte[] packed, ref MessagePackReader reader)
        {
            var start = checked((int)reader.Consumed);
            reader.Skip();
            var end = checked((int)reader.Consumed);
            var raw = new byte[end - start];
            Buffer.BlockCopy(packed, start, raw, 0, raw.Length);
            return raw;
        }

        public static bool IsKnownPlaintext(byte[] data)
        {
            if (data.Length < 4)
            {
                return false;
            }

            ReadOnlySpan<byte> span = data;
            if (span.Length >= 7 && span[..7].SequenceEqual("UnityFS"u8))
            {
                return true;
            }

            if (span.Length >= 16 && span[..16].SequenceEqual("SQLite format 3\0"u8))
            {
                return true;
            }

            if (span.Length >= 8 && span[..8].SequenceEqual(new byte[] { 0x89, 0x50, 0x4E, 0x47, 0x0D, 0x0A, 0x1A, 0x0A }))
            {
                return true;
            }

            if (span.Length >= 3 && span[..3].SequenceEqual(new byte[] { 0xFF, 0xD8, 0xFF }))
            {
                return true;
            }

            if (span.Length >= 4 && span[..4].SequenceEqual("OggS"u8))
            {
                return true;
            }

            if (span.Length >= 4 && span[..4].SequenceEqual("RIFF"u8))
            {
                return true;
            }

            if (span.Length >= 5 && span[..5].SequenceEqual("<?xml"u8))
            {
                return true;
            }

            if (span.Length >= 3 && span[..3].SequenceEqual(new byte[] { 0x1F, 0x8B, 0x08 }))
            {
                return true;
            }

            if (span.Length >= 2 && span[..2].SequenceEqual("PK"u8))
            {
                return true;
            }

            return span[0] == '{' && span[1..Math.Min(32, span.Length)].ToArray().All(value => value >= 0x09 && value <= 0x7E);
        }
    }
}