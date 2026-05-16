using MessagePack;

namespace Downloader.Network.Models
{
    [MessagePackObject(true)]
    public sealed class PokkeReqContainer<T>
    {
        public PokkeReqContainer()
        {
        }

        public string? uuid { get; set; }
        public long userId { get; set; }
        public string? sessionId { get; set; }
        public string? actionToken { get; set; }
        public string? ctag { get; set; }
        public long actionTime { get; set; }
        public T? payload { get; set; }
    }

    [MessagePackObject(true)]
    public sealed class PokkeResContainer<T>
    {
        public string? ctag { get; set; }
        public int status { get; set; }
        public PokkeResError[]? errors { get; set; }
        public T? payload { get; set; }
    }

    [MessagePackObject(true)]
    public sealed class PokkeResError
    {
        public int code { get; set; }
        public string? message { get; set; }
    }

    [MessagePackObject(true)]
    public sealed class PokkeEmptyReq
    {
    }

    [MessagePackObject(true)]
    public sealed class CreateTokenRes
    {
        public string? token { get; set; }
    }

    [MessagePackObject(true)]
    public sealed class GetConfigRes
    {
        public ResourceConfigData? config { get; set; }
    }

    [MessagePackObject(true)]
    public sealed class ResourceConfigData
    {
        public bool useHttp2 { get; set; }
        public bool isIPv6Preferred { get; set; }
        public bool enableSaveShortPath { get; set; }
        public string? webResourcesUrl { get; set; }
        public string? webResourcesRootPath { get; set; }
        public string? masterDataApiUrl { get; set; }
        public string? masterDataApiPath { get; set; }
        public ResourceUpdateData? resourceUpdate { get; set; }
        public ResourceGcsStorageSignedUrlConfigData? gcpStorageSignedUrl { get; set; }
        public ResourceExpireTypeData[]? expireTypeList { get; set; }
    }

    [MessagePackObject(true)]
    public sealed class ResourceUpdateData
    {
        public bool enablePlatformManifest { get; set; }
    }

    [MessagePackObject(true)]
    public sealed class ResourceGcsStorageSignedUrlConfigData
    {
        public int maxRequestNumAtOnce { get; set; }
    }

    [MessagePackObject(true)]
    public sealed class ResourceExpireTypeData
    {
        public int type { get; set; }
        public int addDay { get; set; }
    }

    [MessagePackObject(true)]
    public class ResourceMstBaseReq
    {
        public string? id { get; set; }
        public string? language { get; set; }
        public string? revision { get; set; }
    }

    [MessagePackObject(true)]
    public sealed class ResourcePlatformMstReq : ResourceMstBaseReq
    {
        public string? platform { get; set; }
    }

    [MessagePackObject(true)]
    public sealed class ResourceAssetBundleMstListRes
    {
        public ResourceAssetBundleMstRecord[]? mstList { get; set; }
        public ResourcePathMappingMstRecord[]? pathMappingMstList { get; set; }
    }

    [MessagePackObject(true)]
    public sealed class ResourceFileMstListRes
    {
        public ResourceFileMstRecord[]? mstList { get; set; }
        public ResourcePathMappingMstRecord[]? pathMappingMstList { get; set; }
    }

    [MessagePackObject(true)]
    public sealed class ResourceMasterDataMstListRes
    {
        public ResourceMasterDataMstRecord[]? mstList { get; set; }
    }

    [MessagePackObject(true)]
    public sealed class ResourceFileMstRecord
    {
        public string? id { get; set; }
        public string? name { get; set; }
        public long size { get; set; }
        public string? revision { get; set; }
        public int pathId { get; set; }
        public string? language { get; set; }
        public int expireType { get; set; }
        public string? label { get; set; }
        public bool isEncrypted { get; set; }
        public bool isRenamedName { get; set; }
        public string? cryptoKey { get; set; }
    }

    [MessagePackObject(true)]
    public sealed class ResourceAssetBundleMstRecord
    {
        public string? id { get; set; }
        public string? name { get; set; }
        public long size { get; set; }
        public string? revision { get; set; }
        public int pathId { get; set; }
        public string? language { get; set; }
        public int expireType { get; set; }
        public string? label { get; set; }
        public string? cryptoKey { get; set; }
    }

    [MessagePackObject(true)]
    public sealed class ResourceMasterDataMstRecord
    {
        public string? name { get; set; }
        public long size { get; set; }
        public string? revision { get; set; }
    }

    [MessagePackObject(true)]
    public sealed class ResourcePathMappingMstRecord
    {
        public int pathId { get; set; }
        public string? path { get; set; }
    }

    internal sealed class ResourceRevisionSet
    {
        public string File { get; set; } = string.Empty;
        public string AssetBundle { get; set; } = string.Empty;
        public string MasterData { get; set; } = string.Empty;
    }
}
