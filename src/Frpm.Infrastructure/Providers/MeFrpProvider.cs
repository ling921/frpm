using System.Collections.Concurrent;
using System.Diagnostics;
using System.Text.Json;
using Frpm.Abstractions.Models;
using Frpm.Domain.Enums;
using Frpm.Infrastructure.Options;
using Microsoft.Extensions.Options;

namespace Frpm.Infrastructure.Providers.MeFrp;

[SingletonService(typeof(IFrpProvider), ServiceKey = nameof(ProviderType.MeFrp))]
public sealed class MeFrpProvider(
    IHttpClientFactory httpClientFactory,
    IOptions<FrpmMeFrpOptions>? options = null) : HttpProviderBase(httpClientFactory), IFrpProvider
{
    private const string DockerEmbeddedDns = "127.0.0.11";
    private readonly ConcurrentDictionary<string, bool> _dnsFlagSupportCache = new(StringComparer.Ordinal);
    private readonly FrpmMeFrpOptions _options = options?.Value ?? new FrpmMeFrpOptions();
    public ProviderType Type => ProviderType.MeFrp;
    public ProviderCapabilitiesModel Capabilities => BuiltInProviderCatalog.Get(Type).Capabilities;

    public async Task ValidateAccountAsync(string apiBaseUrl, ProviderCredentials credentials, CancellationToken cancellationToken)
    {
        using var document = await SendAsync(apiBaseUrl, credentials, HttpMethod.Get, "auth/user/info", null, cancellationToken);
        EnsureSuccess(document.RootElement);
    }

    public async Task<ProviderAccountMetrics?> GetAccountMetricsAsync(
        string apiBaseUrl,
        ProviderCredentials credentials,
        CancellationToken cancellationToken)
    {
        try
        {
            using var doc = await SendAsync(apiBaseUrl, credentials, HttpMethod.Get, "auth/user/info", null, cancellationToken);
            EnsureSuccess(doc.RootElement);
            var data = Data(doc.RootElement);
            var trafficMb = Long(data, "traffic");
            var trafficBytes = trafficMb is > 0 ? trafficMb * 1024 * 1024 : null;
            var outBound = Long(data, "outBound");
            var bwBytes = outBound is > 0 ? outBound * 1024 : null;
            var group = String(data, "friendlyGroup") ?? String(data, "group");
            return new ProviderAccountMetrics(trafficBytes, null, bwBytes, group);
        }
        catch
        {
            return null;
        }
    }

    public async Task<IReadOnlyList<ProviderNodeModel>> GetNodesAsync(
        string apiBaseUrl,
        ProviderCredentials credentials,
        CancellationToken cancellationToken)
    {
        var loadMap = new Dictionary<string, int?>(StringComparer.OrdinalIgnoreCase);
        try
        {
            using var statusDoc = await SendAsync(apiBaseUrl, credentials, HttpMethod.Get, "auth/node/status", null, cancellationToken);
            EnsureSuccess(statusDoc.RootElement);
            var statusData = Data(statusDoc.RootElement);
            if (statusData.ValueKind == JsonValueKind.Array)
            {
                foreach (var sn in statusData.EnumerateArray())
                {
                    var id = String(sn, "nodeId");
                    if (!string.IsNullOrWhiteSpace(id))
                    {
                        loadMap[id] = Integer(sn, "loadPercent");
                    }
                }
            }
        }
        catch
        {
            // Ignore status failure
        }

        using var document = await SendAsync(apiBaseUrl, credentials, HttpMethod.Get, "auth/node/list", null, cancellationToken);
        EnsureSuccess(document.RootElement);
        var data = Data(document.RootElement);
        if (data.ValueKind != JsonValueKind.Array)
        {
            return [];
        }

        var nodes = data.EnumerateArray().Select(node =>
        {
            var id = String(node, "nodeId") ?? "";
            var name = String(node, "name") ?? "未命名节点";
            var isOnline = Boolean(node, "isOnline") == true && Boolean(node, "isDisabled") != true;
            var region = String(node, "region");
            loadMap.TryGetValue(id, out var load);
            var regionGroup = NodeRegionClassifier.Classify(region, null, name);

            return new ProviderNodeModel(
                id,
                name,
                String(node, "hostname"),
                isOnline,
                region,
                String(node, "bandwidth"),
                String(node, "allowType"),
                String(node, "allowPort"),
                String(node, "description"),
                LoadPercent: load,
                IsOnline: isOnline,
                NeedKyc: Boolean(node, "needRealname") == true,
                NeedBeian: false,
                IsVip: false,
                TrafficRatio: null,
                RegionGroup: regionGroup);
        }).ToList();

        var addresses = await GetNodeAddressesAsync(apiBaseUrl, credentials, cancellationToken);
        return nodes.Select(node => string.IsNullOrWhiteSpace(node.Address)
            && addresses.TryGetValue(node.Id, out var address)
                ? node with { Address = address }
                : node).ToList();
    }

    public async Task<ProviderTunnelPage> GetTunnelsAsync(
        string apiBaseUrl,
        ProviderCredentials credentials,
        int page,
        CancellationToken cancellationToken)
    {
        if (page > 1)
        {
            return new([], page, 1);
        }

        using var document = await SendAsync(apiBaseUrl, credentials, HttpMethod.Get, "auth/proxy/list", null, cancellationToken);
        EnsureSuccess(document.RootElement);
        var data = Data(document.RootElement);
        var nodes = ReadNodeLookup(data);
        var proxies = data.ValueKind == JsonValueKind.Object && data.TryGetProperty("proxies", out var list) ? list : default;
        var items = proxies.ValueKind == JsonValueKind.Array
            ? proxies.EnumerateArray().Select(proxy => MapTunnel(proxy, nodes)).Where(tunnel => tunnel is not null).Cast<ProviderTunnel>().ToList()
            : [];
        return new(items, 1, 1);
    }

    public async Task<ProviderTunnel> CreateTunnelAsync(
        string apiBaseUrl,
        ProviderCredentials credentials,
        SaveTunnelRequest request,
        CancellationToken cancellationToken)
    {
        using (var document = await SendAsync(
                   apiBaseUrl,
                   credentials,
                   HttpMethod.Post,
                   "auth/proxy/create",
                   CreateBody(request, request.Name, null),
                   cancellationToken))
        {
            EnsureSuccess(document.RootElement);
        }

        var page = await GetTunnelsAsync(apiBaseUrl, credentials, 1, cancellationToken);
        return page.Items.FirstOrDefault(tunnel => string.Equals(tunnel.Name, request.Name, StringComparison.Ordinal))
            ?? throw new InvalidOperationException("ME Frp 已接受创建请求，但未能在隧道列表中找到新隧道。");
    }

    public async Task<ProviderTunnel> UpdateTunnelAsync(
        string apiBaseUrl,
        ProviderCredentials credentials,
        ProviderTunnel current,
        SaveTunnelRequest request,
        CancellationToken cancellationToken)
    {
        var proxyId = ParseProxyId(current.RemoteId);
        using var document = await SendAsync(
            apiBaseUrl,
            credentials,
            HttpMethod.Post,
            "auth/proxy/update",
            CreateUpdateBody(request, proxyId, request.Name, current.NodeId),
            cancellationToken);
        EnsureSuccess(document.RootElement);
        return FromRequest(request, current.RemoteId, request.Name, current.PayloadJson) with
        {
            NodeId = current.NodeId,
            NodeName = current.NodeName,
            ProviderStatus = current.ProviderStatus
        };
    }

    public async Task KickTunnelAsync(
        string apiBaseUrl,
        ProviderCredentials credentials,
        string remoteId,
        CancellationToken cancellationToken)
    {
        var proxyId = ParseProxyId(remoteId);
        using var document = await SendAsync(
            apiBaseUrl,
            credentials,
            HttpMethod.Post,
            "auth/proxy/kick",
            new { proxyId },
            cancellationToken);
        EnsureSuccess(document.RootElement);
    }

    public async Task SetTunnelDisabledAsync(
        string apiBaseUrl,
        ProviderCredentials credentials,
        string remoteId,
        bool isDisabled,
        CancellationToken cancellationToken)
    {
        var proxyId = ParseProxyId(remoteId);
        using var document = await SendAsync(
            apiBaseUrl,
            credentials,
            HttpMethod.Post,
            "auth/proxy/toggle",
            new { proxyId, isDisabled },
            cancellationToken);
        EnsureSuccess(document.RootElement);
    }

    public async Task DeleteTunnelAsync(
        string apiBaseUrl,
        ProviderCredentials credentials,
        ProviderTunnel tunnel,
        CancellationToken cancellationToken)
    {
        var proxyId = ParseProxyId(tunnel.RemoteId);
        if (proxyId <= 0) return;
        try
        {
            using var document = await SendAsync(
                apiBaseUrl,
                credentials,
                HttpMethod.Post,
                "auth/proxy/delete",
                new { proxyId },
                cancellationToken);
            EnsureSuccess(document.RootElement);
        }
        catch (InvalidOperationException ex) when (ex.Message.Contains("404") || ex.Message.Contains("不存在") || ex.Message.Contains("not found"))
        {
            // 远端隧道已不存在，视为已删除（幂等）
        }
    }

    public async Task<LaunchSpecification> PrepareLaunchAsync(
        string apiBaseUrl,
        ProviderCredentials credentials,
        ProviderTunnel tunnel,
        string executablePath,
        string workingDirectory,
        CancellationToken cancellationToken)
    {
        var proxyId = ParseProxyId(tunnel.RemoteId);

        // 确保远端隧道不处于禁用状态（如用户在官网或通过 kick 导致 isDisabled=true 时自动解禁）
        try
        {
            await SetTunnelDisabledAsync(apiBaseUrl, credentials, tunnel.RemoteId, false, cancellationToken);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // 解禁尝试失败不阻断后续启动流程
        }

        var isMeFrpc = Path.GetFileNameWithoutExtension(executablePath).Contains("mefrp", StringComparison.OrdinalIgnoreCase);
        if (isMeFrpc)
        {
            var frpToken = await GetFrpTokenAsync(apiBaseUrl, credentials, cancellationToken);
            if (!string.IsNullOrWhiteSpace(frpToken))
            {
                var sensitive = new HashSet<string>(StringComparer.Ordinal) { credentials.AccessToken ?? "", frpToken };
                sensitive.Remove("");
                var args = new List<string> { "-t", frpToken, "-p", proxyId.ToString(), "-n" };
                var dnsServer = ResolveDnsServer(_options.DnsServer);
                if (!string.IsNullOrWhiteSpace(dnsServer) && await SupportsDnsServerFlagAsync(executablePath, cancellationToken))
                {
                    args.Add("--dns-server");
                    args.Add(dnsServer);
                }
                return new(
                    executablePath,
                    workingDirectory,
                    args,
                    new Dictionary<string, string?>(),
                    sensitive.ToList());
            }
        }

        using var document = await SendAsync(
            apiBaseUrl,
            credentials,
            HttpMethod.Post,
            "auth/proxy/config",
            new { proxyId, format = "toml" },
            cancellationToken);
        EnsureSuccess(document.RootElement);
        var config = String(Data(document.RootElement), "config")
            ?? throw new InvalidOperationException("ME Frp 未返回 frpc 配置。");
        config = FixTomlConfig(config);
        Directory.CreateDirectory(workingDirectory);
        var configPath = Path.Combine(workingDirectory, "frpc.toml");
        await File.WriteAllTextAsync(configPath, config, cancellationToken);
        return new(executablePath, workingDirectory, ["-c", configPath], new Dictionary<string, string?>(), [credentials.AccessToken ?? ""]);
    }

    internal static string? ResolveDnsServer(string? configuredValue, bool? isLinuxOverride = null, string? resolvConfContentOverride = null)
    {
        var value = configuredValue?.Trim();
        if (string.IsNullOrWhiteSpace(value))
        {
            return null;
        }

        if (value.Equals("off", StringComparison.OrdinalIgnoreCase)
            || value.Equals("none", StringComparison.OrdinalIgnoreCase)
            || value.Equals("disabled", StringComparison.OrdinalIgnoreCase))
        {
            return null;
        }

        if (value.Equals("auto", StringComparison.OrdinalIgnoreCase))
        {
            var isLinux = isLinuxOverride ?? OperatingSystem.IsLinux();
            if (!isLinux)
            {
                return null;
            }

            string? resolvConf = resolvConfContentOverride;
            if (resolvConf is null)
            {
                try
                {
                    if (!File.Exists("/etc/resolv.conf")) return null;
                    resolvConf = File.ReadAllText("/etc/resolv.conf");
                }
                catch
                {
                    return null;
                }
            }

            foreach (var rawLine in resolvConf.Split(["\r\n", "\n", "\r"], StringSplitOptions.RemoveEmptyEntries))
            {
                var line = rawLine.Trim();
                if (line.StartsWith('#')) continue;
                if (!line.StartsWith("nameserver", StringComparison.OrdinalIgnoreCase)) continue;
                var parts = line.Split([' ', '\t'], StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2 && string.Equals(parts[1], DockerEmbeddedDns, StringComparison.Ordinal))
                {
                    return DockerEmbeddedDns;
                }
            }

            return null;
        }

        return value;
    }

    private async Task<bool> SupportsDnsServerFlagAsync(string executablePath, CancellationToken cancellationToken)
    {
        if (_dnsFlagSupportCache.TryGetValue(executablePath, out var cached))
        {
            return cached;
        }

        var supported = false;
        try
        {
            if (File.Exists(executablePath))
            {
                using var process = new Process
                {
                    StartInfo = new ProcessStartInfo
                    {
                        FileName = executablePath,
                        RedirectStandardOutput = true,
                        RedirectStandardError = true,
                        UseShellExecute = false,
                        CreateNoWindow = true
                    }
                };
                process.StartInfo.ArgumentList.Add("--help");
                if (process.Start())
                {
                    using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
                    timeoutCts.CancelAfter(TimeSpan.FromSeconds(3));
                    var stdoutTask = process.StandardOutput.ReadToEndAsync(timeoutCts.Token);
                    var stderrTask = process.StandardError.ReadToEndAsync(timeoutCts.Token);
                    await process.WaitForExitAsync(timeoutCts.Token);
                    var helpText = (await stdoutTask) + "\n" + (await stderrTask);
                    supported = helpText.Contains("--dns-server", StringComparison.Ordinal);
                }
            }
        }
        catch
        {
            supported = false;
        }

        _dnsFlagSupportCache[executablePath] = supported;
        return supported;
    }

    internal static string FixTomlConfig(string config)
    {
        if (string.IsNullOrWhiteSpace(config))
        {
            return config;
        }

        var lines = config.Split(["\r\n", "\r", "\n"], StringSplitOptions.None);
        var inMetadatas = false;
        for (var i = 0; i < lines.Length; i++)
        {
            var trimmed = lines[i].Trim();
            if (trimmed.StartsWith('[') && trimmed.EndsWith(']'))
            {
                inMetadatas = trimmed.Contains("metadatas", StringComparison.OrdinalIgnoreCase);
                continue;
            }

            if (inMetadatas)
            {
                lines[i] = System.Text.RegularExpressions.Regex.Replace(
                    lines[i],
                    @"(=[ \t]*)(true|false|\d+)([ \t]*(?:#.*)?)$",
                    "$1\"$2\"$3",
                    System.Text.RegularExpressions.RegexOptions.IgnoreCase);
            }
        }

        return string.Join(Environment.NewLine, lines);
    }

    private async Task<string> GetFrpTokenAsync(
        string apiBaseUrl,
        ProviderCredentials credentials,
        CancellationToken cancellationToken)
    {
        Exception? lastException = null;
        for (var attempt = 1; attempt <= 3; attempt++)
        {
            try
            {
                using var document = await SendAsync(apiBaseUrl, credentials, HttpMethod.Get, "auth/user/frpToken", null, cancellationToken);
                EnsureSuccess(document.RootElement);
                var token = String(Data(document.RootElement), "token");
                if (!string.IsNullOrWhiteSpace(token))
                {
                    return token;
                }
            }
            catch (Exception ex) when (ex is not OperationCanceledException)
            {
                lastException = ex;
                if (attempt < 3)
                {
                    await Task.Delay(500 * attempt, cancellationToken);
                }
            }
        }

        throw new InvalidOperationException($"获取 ME Frp 客户端启动密钥 (frpToken) 失败: {lastException?.Message ?? "未返回有效 Token"}");
    }

    private static object CreateBody(SaveTunnelRequest request, string name, string? fallbackNodeId) => new
    {
        nodeId = int.TryParse(request.NodeId ?? fallbackNodeId, out var nodeId) ? nodeId : 0,
        proxyName = name,
        localIp = request.LocalAddress,
        localPort = request.LocalPort,
        remotePort = request.RemotePort,
        domain = string.IsNullOrWhiteSpace(request.CustomDomain)
            ? ""
            : JsonSerializer.Serialize(TunnelInputRules.ParseDomains(request.CustomDomain)),
        proxyType = request.Type,
        accessKey = string.Empty,
        hostHeaderRewrite = Advanced(request, "hostHeaderRewrite") ?? "",
        headerXFromWhere = Advanced(request, "headerXFromWhere") ?? "",
        proxyProtocolVersion = Advanced(request, "proxyProtocolVersion") ?? "",
        useEncryption = AdvancedBoolean(request, "useEncryption"),
        useCompression = AdvancedBoolean(request, "useCompression")
    };

    private static object CreateUpdateBody(SaveTunnelRequest request, int proxyId, string name, string? fallbackNodeId) => new
    {
        proxyId = proxyId,
        nodeId = int.TryParse(request.NodeId ?? fallbackNodeId, out var nodeId) ? nodeId : 0,
        proxyName = name,
        localIp = request.LocalAddress,
        localPort = request.LocalPort,
        remotePort = request.RemotePort,
        domain = string.IsNullOrWhiteSpace(request.CustomDomain)
            ? ""
            : JsonSerializer.Serialize(TunnelInputRules.ParseDomains(request.CustomDomain)),
        proxyType = request.Type,
        hostHeaderRewrite = Advanced(request, "hostHeaderRewrite") ?? "",
        headerXFromWhere = Advanced(request, "headerXFromWhere") ?? "",
        proxyProtocolVersion = Advanced(request, "proxyProtocolVersion") ?? "",
        useEncryption = AdvancedBoolean(request, "useEncryption"),
        useCompression = AdvancedBoolean(request, "useCompression")
    };

    private static IReadOnlyDictionary<string, (string? Name, string? Hostname)> ReadNodeLookup(JsonElement data)
    {
        if (data.ValueKind != JsonValueKind.Object ||
            !data.TryGetProperty("nodes", out var list) ||
            list.ValueKind != JsonValueKind.Array)
        {
            return new Dictionary<string, (string? Name, string? Hostname)>(StringComparer.Ordinal);
        }

        var result = new Dictionary<string, (string? Name, string? Hostname)>(StringComparer.Ordinal);
        foreach (var node in list.EnumerateArray())
        {
            var id = String(node, "nodeId");
            if (!string.IsNullOrWhiteSpace(id))
            {
                result[id] = (String(node, "name"), String(node, "hostname"));
            }
        }

        return result;
    }

    private static ProviderTunnel? MapTunnel(JsonElement value, IReadOnlyDictionary<string, (string? Name, string? Hostname)> nodes)
    {
        var id = String(value, "proxyId");
        var name = String(value, "proxyName");
        if (string.IsNullOrWhiteSpace(id) || string.IsNullOrWhiteSpace(name))
        {
            return null;
        }

        var nodeId = String(value, "nodeId");
        string? nodeName = null;
        string? nodeHostname = null;
        if (!string.IsNullOrWhiteSpace(nodeId) && nodes.TryGetValue(nodeId, out var nodeInfo))
        {
            nodeName = nodeInfo.Name;
            nodeHostname = nodeInfo.Hostname;
        }

        var online = Boolean(value, "isOnline");
        var payload = ProviderPayloadHelper.WithNodeAddress(value.GetRawText(), nodeHostname);
        return new(
            id,
            name,
            null,
            String(value, "proxyType") ?? "tcp",
            nodeId,
            nodeName,
            String(value, "localIp"),
            Integer(value, "localPort"),
            ReadRemoteAddress(value),
            online is null ? null : online.Value ? "active" : "inactive",
            payload);
    }

    private static ProviderTunnel FromRequest(SaveTunnelRequest request, string id, string name, string payload) =>
        new(
            id,
            name,
            null,
            request.Type,
            request.NodeId,
            null,
            request.LocalAddress,
            request.LocalPort,
            TunnelInputRules.NormalizeDomains(request.CustomDomain) ?? request.RemotePort?.ToString(),
            "inactive",
            payload);

    private async Task<IReadOnlyDictionary<string, string>> GetNodeAddressesAsync(
        string apiBaseUrl,
        ProviderCredentials credentials,
        CancellationToken cancellationToken)
    {
        try
        {
            using var document = await SendAsync(apiBaseUrl, credentials, HttpMethod.Get, "auth/node/nameList", null, cancellationToken);
            EnsureSuccess(document.RootElement);
            var data = Data(document.RootElement);
            if (data.ValueKind != JsonValueKind.Array)
            {
                return new Dictionary<string, string>();
            }

            return data.EnumerateArray()
                .Select(node => (Id: String(node, "nodeId"), Address: String(node, "hostname")))
                .Where(node => !string.IsNullOrWhiteSpace(node.Id) && !string.IsNullOrWhiteSpace(node.Address))
                .ToDictionary(node => node.Id!, node => node.Address!.Trim(), StringComparer.Ordinal);
        }
        catch (Exception ex) when (ex is not OperationCanceledException)
        {
            // This endpoint only exposes addresses for nodes that already have tunnels. A failure must not hide nodes.
            return new Dictionary<string, string>();
        }
    }

    private static string? ReadRemoteAddress(JsonElement value)
    {
        var domain = String(value, "domain");
        if (!string.IsNullOrWhiteSpace(domain))
        {
            try
            {
                using var document = JsonDocument.Parse(domain);
                if (document.RootElement.ValueKind == JsonValueKind.Array)
                {
                    var domains = document.RootElement.EnumerateArray()
                        .Where(item => item.ValueKind == JsonValueKind.String)
                        .Select(item => item.GetString())
                        .Where(item => !string.IsNullOrWhiteSpace(item));
                    var joined = string.Join(", ", domains!);
                    if (!string.IsNullOrWhiteSpace(joined))
                    {
                        return joined;
                    }
                }
            }
            catch (JsonException)
            {
                return domain;
            }
        }

        return String(value, "remotePort");
    }

    private static string? Advanced(SaveTunnelRequest request, string key) =>
        request.AdvancedOptions.FirstOrDefault(option => string.Equals(option.Key, key, StringComparison.OrdinalIgnoreCase)).Value;

    private static bool AdvancedBoolean(SaveTunnelRequest request, string key) =>
        bool.TryParse(Advanced(request, key), out var value) && value;

    private static int ParseProxyId(string value) =>
        int.TryParse(value, out var proxyId)
            ? proxyId
            : throw new InvalidOperationException("ME Frp 隧道 ID 格式无效。");

    private static void EnsureSuccess(JsonElement root)
    {
        var code = Integer(root, "code");
        if (code is null or 200)
        {
            return;
        }

        throw new InvalidOperationException($"ME Frp API 返回 {code}: {Sanitize(String(root, "message") ?? "未知错误")}");
    }
}
