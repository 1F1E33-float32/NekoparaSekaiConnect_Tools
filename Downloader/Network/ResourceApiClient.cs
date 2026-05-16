using System.Net.Http.Headers;
using MessagePack;
using MessagePack.Resolvers;
using Downloader.Crypto;
using Downloader.Crypto.Models;
using Downloader.Logging.Interfaces;
using Downloader.Network.Interfaces;
using Downloader.Network.Models;

namespace Downloader.Network
{
    internal sealed class ResourceApiClient : IDisposable
    {
        private const string AppServerUrl = "https://api.nekoconne-game.com";
        private const string ApiRootPath = "/api/resource";
        private const string AkamaiCreateTokenPath = "/api/akamai/create_token";
        private const int AkamaiPreExpireDurationSeconds = 120;
        private const string AssetBundleRevisionHeader = "x-resource-revision-asset-bundle";
        private const string FileRevisionHeader = "x-resource-revision-file";
        private const string MasterDataRevisionHeader = "x-resource-revision-master-data";

        private static readonly MessagePackSerializerOptions MessagePackOptions =
            MessagePackSerializerOptions.Standard.WithResolver(ContractlessStandardResolver.Instance);

        private readonly HttpClient httpClient;
        private readonly IResourceApiOptions options;
        private readonly ILogger logger;
        private string? resolvedMasterDataApiUrl;
        private string? resolvedMasterDataApiPath;
        private ResourceConfigData? resolvedConfig;
        private AkamaiToken? cachedToken;

        public ResourceRevisionSet ResourceRevisions { get; } = new();

        public ResourceApiClient(IResourceApiOptions options, ILogger logger)
        {
            this.options = options;
            this.logger = logger;
            httpClient = new HttpClient();
            httpClient.DefaultRequestHeaders.Accept.Add(new MediaTypeWithQualityHeaderValue("application/x-msgpack"));
        }

        public async Task<ResourceConfigData> GetConfigAsync(CancellationToken cancellationToken)
        {
            await EnsureMasterDataConfigAsync(cancellationToken);
            return resolvedConfig ?? new ResourceConfigData
            {
                masterDataApiUrl = resolvedMasterDataApiUrl,
                masterDataApiPath = resolvedMasterDataApiPath
            };
        }

        public async Task<string> GetAkamaiTokenAsync(CancellationToken cancellationToken)
        {
            return await GetTokenAsync(cancellationToken);
        }

        public async Task<ResourceFileMstListRes> GetResourceFileMstListAsync(string revision, CancellationToken cancellationToken)
        {
            await EnsureMasterDataConfigAsync(cancellationToken);
            var token = await GetTokenAsync(cancellationToken);
            var request = CreatePlatformRequest("GetResourceFileMstList", revision);
            var path = BuildResourcePath("get_resource_file_mst_list", request.id!, revision, token);
            var response = await PostAsync<ResourcePlatformMstReq, ResourceFileMstListRes>(
                CombineUrl(resolvedMasterDataApiUrl!, path),
                request,
                cancellationToken);
            return response.payload ?? new ResourceFileMstListRes();
        }

        public async Task<ResourceAssetBundleMstListRes> GetResourceAssetBundleMstListAsync(string revision, CancellationToken cancellationToken)
        {
            await EnsureMasterDataConfigAsync(cancellationToken);
            var token = await GetTokenAsync(cancellationToken);
            var request = CreatePlatformRequest("GetResourceAssetBundleMstList:" + options.Platform, revision);
            var path = BuildResourcePath("get_resource_asset_bundle_mst_list", request.id!, revision, token);
            var response = await PostAsync<ResourcePlatformMstReq, ResourceAssetBundleMstListRes>(
                CombineUrl(resolvedMasterDataApiUrl!, path),
                request,
                cancellationToken);
            return response.payload ?? new ResourceAssetBundleMstListRes();
        }

        public async Task<ResourceMasterDataMstListRes> GetResourceMasterDataMstListAsync(string revision, CancellationToken cancellationToken)
        {
            await EnsureMasterDataConfigAsync(cancellationToken);
            var token = await GetTokenAsync(cancellationToken);
            var request = CreateBaseRequest("GetResourceMasterDataMstList", revision);
            var path = BuildResourcePath("get_resource_master_data_mst_list", request.id!, revision, token);
            var response = await PostAsync<ResourceMstBaseReq, ResourceMasterDataMstListRes>(
                CombineUrl(resolvedMasterDataApiUrl!, path),
                request,
                cancellationToken);
            return response.payload ?? new ResourceMasterDataMstListRes();
        }

        public async Task<byte[]> GetMasterDataRawAsync(string tableName, string revision, CancellationToken cancellationToken)
        {
            await EnsureMasterDataConfigAsync(cancellationToken);
            var token = await GetTokenAsync(cancellationToken);
            var method = "GetMstList:" + tableName;
            var request = CreateBaseRequest(method, revision);
            request.revision = ResourceRevisions.AssetBundle;
            var path = BuildResourcePath(tableName, request.id!, revision, token);
            var response = await PostRawPayloadAsync(
                CombineUrl(resolvedMasterDataApiUrl!, path),
                request,
                cancellationToken);

            var payload = response.Payload
                ?? throw new InvalidOperationException($"MasterData '{tableName}' response did not contain raw payload.");
            return ResourceCryptoUtility.ExtractRawMapValue(payload, "mstList");
        }

        private async Task<string> GetTokenAsync(CancellationToken cancellationToken)
        {
            if (cachedToken is not null && !AkamaiTokenParser.IsExpired(cachedToken, AkamaiPreExpireDurationSeconds))
            {
                return AkamaiTokenParser.Format(cachedToken);
            }

            var container = await PostAsync<PokkeEmptyReq, CreateTokenRes>(
                CombineUrl(AppServerUrl, AkamaiCreateTokenPath),
                new PokkeEmptyReq(),
                cancellationToken);

            var token = container.payload?.token;
            if (string.IsNullOrWhiteSpace(token))
            {
                throw new InvalidOperationException("Akamai token response did not contain payload.token.");
            }

            cachedToken = AkamaiTokenParser.Parse(token);
            return AkamaiTokenParser.Format(cachedToken);
        }

        private ResourceMstBaseReq CreateBaseRequest(string id, string revision)
        {
            var request = new ResourceMstBaseReq();
            FillBaseRequest(request, id, revision);
            return request;
        }

        private ResourcePlatformMstReq CreatePlatformRequest(string id, string revision)
        {
            var request = new ResourcePlatformMstReq();
            FillBaseRequest(request, id, revision);
            request.platform = options.Platform;
            return request;
        }

        private void FillBaseRequest(ResourceMstBaseReq request, string id, string revision)
        {
            request.id = id;
            request.language = options.Language;
            request.revision = revision;
        }

        private async Task EnsureMasterDataConfigAsync(CancellationToken cancellationToken)
        {
            if (!string.IsNullOrWhiteSpace(resolvedMasterDataApiUrl))
            {
                return;
            }

            var response = await PostAsync<PokkeEmptyReq, GetConfigRes>(
                CombineUrl(AppServerUrl, CombinePath(ApiRootPath, "/get_config")),
                new PokkeEmptyReq(),
                cancellationToken);

            var config = response.payload?.config;
            resolvedConfig = config;
            resolvedMasterDataApiUrl = config?.masterDataApiUrl;
            resolvedMasterDataApiPath = config?.masterDataApiPath ?? string.Empty;
            if (string.IsNullOrWhiteSpace(resolvedMasterDataApiUrl))
            {
                throw new InvalidOperationException("get_config response did not contain config.masterDataApiUrl.");
            }

            logger.Info($"Resolved MasterDataApiUrl: {resolvedMasterDataApiUrl}");
            logger.Info($"Resolved MasterDataApiPath: {resolvedMasterDataApiPath}");
        }

        private string BuildResourcePath(string endpoint, string id, string revision, string token)
        {
            return CombinePath(
                resolvedMasterDataApiPath ?? string.Empty,
                "/" + endpoint + "?key=" +
                HashUtility.ConvertToHashDirName(id) +
                HashUtility.ConvertToHashDirName(options.Language) +
                revision +
                "&" +
                token);
        }

        private async Task<PokkeResContainer<TRes>> PostAsync<TReq, TRes>(string url, TReq request, CancellationToken cancellationToken)
        {
            var container = PokkeRequestFactory.Create(request, options);
            var contentBytes = ResourceCryptoUtility.EncodeApiPayload(container, MessagePackOptions);
            using var content = new ByteArrayContent(contentBytes);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/x-msgpack");

            using var response = await httpClient.PostAsync(url, content, cancellationToken);
            var responseBytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            UpdateResourceRevisions(response.Headers);
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException($"HTTP {(int)response.StatusCode} from {url}: {response.ReasonPhrase}");
            }

            var responseContainer = ResourceCryptoUtility.DecodeApiPayload<PokkeResContainer<TRes>>(responseBytes, MessagePackOptions);
            if (responseContainer.errors is { Length: > 0 })
            {
                var message = string.Join(", ", responseContainer.errors.Select(error => $"{error.code}:{error.message}"));
                throw new InvalidOperationException($"API logical error: {message}");
            }

            return responseContainer;
        }

        private async Task<PokkeRawPayload> PostRawPayloadAsync<TReq>(
            string url,
            TReq request,
            CancellationToken cancellationToken)
        {
            var container = PokkeRequestFactory.Create(request, options);
            var contentBytes = ResourceCryptoUtility.EncodeApiPayload(container, MessagePackOptions);
            using var content = new ByteArrayContent(contentBytes);
            content.Headers.ContentType = new MediaTypeHeaderValue("application/x-msgpack");

            using var response = await httpClient.PostAsync(url, content, cancellationToken);
            var responseBytes = await response.Content.ReadAsByteArrayAsync(cancellationToken);
            UpdateResourceRevisions(response.Headers);
            if (!response.IsSuccessStatusCode)
            {
                throw new HttpRequestException($"HTTP {(int)response.StatusCode} from {url}: {response.ReasonPhrase}");
            }

            var responseContainer = ResourceCryptoUtility.DecodeApiRawPayload(responseBytes, MessagePackOptions);
            if (responseContainer.Errors is { Length: > 0 })
            {
                var message = string.Join(", ", responseContainer.Errors.Select(error => $"{error.code}:{error.message}"));
                throw new InvalidOperationException($"API logical error: {message}");
            }

            return responseContainer;
        }

        private void UpdateResourceRevisions(HttpResponseHeaders headers)
        {
            UpdateRevision(headers, AssetBundleRevisionHeader, value => ResourceRevisions.AssetBundle = value);
            UpdateRevision(headers, FileRevisionHeader, value => ResourceRevisions.File = value);
            UpdateRevision(headers, MasterDataRevisionHeader, value => ResourceRevisions.MasterData = value);
        }

        private static void UpdateRevision(
            HttpResponseHeaders headers,
            string headerName,
            Action<string> setRevision)
        {
            if (!headers.TryGetValues(headerName, out var values))
            {
                return;
            }

            var revision = values.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(revision))
            {
                setRevision(revision);
            }
        }

        private static string CombineUrl(string baseUrl, string path)
        {
            return baseUrl.TrimEnd('/') + "/" + path.TrimStart('/');
        }

        private static string CombinePath(string left, string right)
        {
            if (string.IsNullOrEmpty(left))
            {
                return right;
            }

            return left.TrimEnd('/') + "/" + right.TrimStart('/');
        }

        public void Dispose()
        {
            httpClient.Dispose();
        }
    }
}
