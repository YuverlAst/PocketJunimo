using System.Net.Http.Headers;
using System.Text;
using System.Text.Json;

namespace PocketJunimo.AI;

public sealed record AiResponseResult(bool Success, string Text, string EndpointSummary);

/// <summary>
/// 极简多模型异步 HTTP 客户端：支持 OpenAI 兼容 / Google Gemini / Anthropic Claude。
/// 原生尊重 Windows 系统代理，零第三方重依赖。
/// </summary>
public sealed class MultiModelAiClient : IDisposable
{
    private readonly HttpClient? _injectedClient;
    private readonly object _clientLock = new();
    private HttpClient? _managedClient;
    private string? _managedProxyKey;

    public MultiModelAiClient(HttpClient? customClient = null)
    {
        _injectedClient = customClient;
    }

    private HttpClient GetOrCreateClient(string? configuredProxyUrl)
    {
        if (_injectedClient is not null)
            return _injectedClient;

        string? resolvedProxy = SystemProxyResolver.ResolveProxyAddress(configuredProxyUrl);
        string proxyKey = resolvedProxy ?? "__DIRECT__";

        lock (_clientLock)
        {
            if (_managedClient is not null && string.Equals(_managedProxyKey, proxyKey, StringComparison.Ordinal))
                return _managedClient;

            var old = _managedClient;
            var handler = new HttpClientHandler
            {
                AutomaticDecompression = System.Net.DecompressionMethods.All,
                UseProxy = resolvedProxy is not null,
                Proxy = SystemProxyResolver.BuildWebProxy(resolvedProxy)
            };
            _managedClient = new HttpClient(handler)
            {
                Timeout = Timeout.InfiniteTimeSpan
            };
            _managedProxyKey = proxyKey;
            old?.Dispose();
            return _managedClient;
        }
    }

    public async Task<AiResponseResult> AskAsync(
        IAiSettings config,
        string systemPrompt,
        string userPrompt,
        CancellationToken cancellationToken = default)
    {
        var endpoint = AiProviderPresets.Resolve(config);
        string summary = $"{endpoint.ProviderName} / {endpoint.Model}";

        if (!config.AiEnabled)
            return new AiResponseResult(false, "AI 参谋已在设置中关闭（本地功能仍完全可用）。", summary);

        if (endpoint.RequiresApiKey && string.IsNullOrWhiteSpace(endpoint.ApiKey))
            return new AiResponseResult(false, $"尚未配置 {endpoint.ProviderName} 的 API Key。请在游戏内 GMCM 设置或 Mod 目录下的 config.json 中填写。", summary);

        try
        {
            var http = GetOrCreateClient(config.AiProxyUrl);
            using var req = BuildRequest(endpoint, systemPrompt, userPrompt, Math.Clamp(config.AiMaxTokens, 150, 1200));
            using var timeoutCts = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
            timeoutCts.CancelAfter(TimeSpan.FromSeconds(Math.Clamp(config.AiTimeoutSeconds, 10, 60)));

            using var resp = await http.SendAsync(req, timeoutCts.Token).ConfigureAwait(false);
            string body = await resp.Content.ReadAsStringAsync(timeoutCts.Token).ConfigureAwait(false);

            if (!resp.IsSuccessStatusCode)
            {
                string shortErr = body.Length > 140 ? body.Substring(0, 140) + "…" : body;
                return new AiResponseResult(false, $"请求失败（HTTP {(int)resp.StatusCode}）：{shortErr}", summary);
            }

            string parsed = ParseResponseContent(endpoint.Protocol, body);
            if (string.IsNullOrWhiteSpace(parsed))
            {
                if (IsThinkingTokenExhausted(endpoint.Protocol, body))
                    return new AiResponseResult(false, "模型将全部输出额度用在了内部思考，未生成正文。请在设置中调高单次最大回复 Token（如 1000+），或改用非思考模型（如 deepseek-chat）。", summary);

                return new AiResponseResult(false, "模型返回内容为空，请检查模型名称是否正确。", summary);
            }

            return new AiResponseResult(true, CleanResponseFormatting(parsed), summary);
        }
        catch (TaskCanceledException)
        {
            return new AiResponseResult(false, "请求超时，请检查网络连接或代理设置后重试。", summary);
        }
        catch (HttpRequestException ex)
        {
            return new AiResponseResult(false, $"网络连接失败：{ex.Message}", summary);
        }
        catch (Exception ex)
        {
            return new AiResponseResult(false, $"调用异常：{ex.Message}", summary);
        }
    }

    public static HttpRequestMessage BuildRequest(
        ResolvedAiEndpoint endpoint,
        string systemPrompt,
        string userPrompt,
        int maxTokens)
    {
        return endpoint.Protocol switch
        {
            AiProtocol.GeminiNative => BuildGeminiRequest(endpoint, systemPrompt, userPrompt, maxTokens),
            AiProtocol.ClaudeNative => BuildClaudeRequest(endpoint, systemPrompt, userPrompt, maxTokens),
            _ => BuildOpenAiCompatibleRequest(endpoint, systemPrompt, userPrompt, maxTokens)
        };
    }

    public static string ParseResponseContent(AiProtocol protocol, string responseJson)
    {
        using var doc = JsonDocument.Parse(responseJson);
        var root = doc.RootElement;

        return protocol switch
        {
            AiProtocol.GeminiNative => ParseGeminiText(root),
            AiProtocol.ClaudeNative => ParseClaudeText(root),
            _ => ParseOpenAiText(root)
        };
    }

    /// <summary>清洗模型偶发带出的 Markdown 星号与多余空行，适配紧凑窄卡片一屏阅读。</summary>
    public static string CleanResponseFormatting(string raw)
    {
        if (string.IsNullOrWhiteSpace(raw))
            return "";

        string normalized = raw.Replace("\r\n", "\n").Replace("**", "").Replace("##", "").Replace("###", "");
        var lines = normalized
            .Split('\n')
            .Select(l => l.Trim())
            .Where(l => l.Length > 0);
        return string.Join("\n", lines);
    }

    private static HttpRequestMessage BuildOpenAiCompatibleRequest(
        ResolvedAiEndpoint endpoint,
        string systemPrompt,
        string userPrompt,
        int maxTokens)
    {
        string url = endpoint.BaseUrl.EndsWith("/chat/completions", StringComparison.OrdinalIgnoreCase)
            ? endpoint.BaseUrl
            : $"{endpoint.BaseUrl}/chat/completions";

        var payload = new Dictionary<string, object>
        {
            ["model"] = endpoint.Model,
            ["max_tokens"] = maxTokens,
            ["temperature"] = 0.2,
            ["messages"] = new object[]
            {
                new { role = "system", content = systemPrompt },
                new { role = "user", content = userPrompt }
            }
        };

        // DeepSeek 的 deepseek-flash 默认开启隐式思考，低 max_tokens 下容易耗尽额度导致正文为空；显式关闭思考可提速并杜绝空回复
        if (endpoint.Model.Equals("deepseek-flash", StringComparison.OrdinalIgnoreCase))
            payload["thinking"] = new { type = "disabled" };

        var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };

        if (!string.IsNullOrWhiteSpace(endpoint.ApiKey))
            req.Headers.Authorization = new AuthenticationHeaderValue("Bearer", endpoint.ApiKey);

        return req;
    }

    private static HttpRequestMessage BuildGeminiRequest(
        ResolvedAiEndpoint endpoint,
        string systemPrompt,
        string userPrompt,
        int maxTokens)
    {
        string url = $"{endpoint.BaseUrl}/models/{Uri.EscapeDataString(endpoint.Model)}:generateContent?key={Uri.EscapeDataString(endpoint.ApiKey)}";

        var payload = new
        {
            systemInstruction = new
            {
                parts = new[] { new { text = systemPrompt } }
            },
            contents = new[]
            {
                new
                {
                    role = "user",
                    parts = new[] { new { text = userPrompt } }
                }
            },
            generationConfig = new
            {
                maxOutputTokens = maxTokens,
                temperature = 0.2
            }
        };

        return new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
    }

    private static HttpRequestMessage BuildClaudeRequest(
        ResolvedAiEndpoint endpoint,
        string systemPrompt,
        string userPrompt,
        int maxTokens)
    {
        string url = endpoint.BaseUrl.EndsWith("/messages", StringComparison.OrdinalIgnoreCase)
            ? endpoint.BaseUrl
            : $"{endpoint.BaseUrl}/messages";

        var payload = new
        {
            model = endpoint.Model,
            max_tokens = maxTokens,
            temperature = 0.2,
            system = systemPrompt,
            messages = new[]
            {
                new { role = "user", content = userPrompt }
            }
        };

        var req = new HttpRequestMessage(HttpMethod.Post, url)
        {
            Content = new StringContent(JsonSerializer.Serialize(payload), Encoding.UTF8, "application/json")
        };
        req.Headers.Add("x-api-key", endpoint.ApiKey);
        req.Headers.Add("anthropic-version", "2023-06-01");
        return req;
    }

    public static bool IsThinkingTokenExhausted(AiProtocol protocol, string responseJson)
    {
        if (protocol != AiProtocol.OpenAiCompatible || string.IsNullOrWhiteSpace(responseJson))
            return false;

        try
        {
            using var doc = JsonDocument.Parse(responseJson);
            var root = doc.RootElement;
            if (!root.TryGetProperty("choices", out var choices) || choices.GetArrayLength() == 0)
                return false;

            var first = choices[0];
            bool hitLength = first.TryGetProperty("finish_reason", out var fr) &&
                             string.Equals(fr.GetString(), "length", StringComparison.OrdinalIgnoreCase);
            bool hasReasoning = first.TryGetProperty("message", out var msg) &&
                                msg.TryGetProperty("reasoning_content", out var rc) &&
                                !string.IsNullOrWhiteSpace(rc.GetString());
            return hitLength && hasReasoning;
        }
        catch
        {
            return false;
        }
    }

    private static string ParseOpenAiText(JsonElement root)
    {
        if (root.TryGetProperty("choices", out var choices) && choices.GetArrayLength() > 0)
        {
            var first = choices[0];
            if (first.TryGetProperty("message", out var msg) && msg.TryGetProperty("content", out var content))
                return content.GetString() ?? "";
        }
        return "";
    }

    private static string ParseGeminiText(JsonElement root)
    {
        if (root.TryGetProperty("candidates", out var candidates) && candidates.GetArrayLength() > 0)
        {
            var first = candidates[0];
            if (first.TryGetProperty("content", out var content) &&
                content.TryGetProperty("parts", out var parts) &&
                parts.GetArrayLength() > 0)
            {
                var sb = new StringBuilder();
                foreach (var part in parts.EnumerateArray())
                {
                    if (part.TryGetProperty("text", out var txt))
                        sb.Append(txt.GetString());
                }
                return sb.ToString();
            }
        }
        return "";
    }

    private static string ParseClaudeText(JsonElement root)
    {
        if (root.TryGetProperty("content", out var content) && content.ValueKind == JsonValueKind.Array)
        {
            var sb = new StringBuilder();
            foreach (var block in content.EnumerateArray())
            {
                if (block.TryGetProperty("text", out var txt))
                    sb.Append(txt.GetString());
            }
            return sb.ToString();
        }
        return "";
    }

    public void Dispose()
    {
        lock (_clientLock)
        {
            _managedClient?.Dispose();
            _managedClient = null;
        }
    }
}
