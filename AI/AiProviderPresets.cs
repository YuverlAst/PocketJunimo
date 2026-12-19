namespace PelicanPocket.AI;

public interface IAiSettings
{
    bool AiEnabled { get; }
    string AiProvider { get; }
    string AiApiKey { get; }
    string AiBaseUrl { get; }
    string AiProxyUrl { get; }
    string AiModel { get; }
    int AiMaxTokens { get; }
    int AiTimeoutSeconds { get; }
}

public sealed class SimpleAiSettings : IAiSettings
{
    public bool AiEnabled { get; set; } = true;
    public string AiProvider { get; set; } = "DeepSeek";
    public string AiApiKey { get; set; } = "";
    public string AiBaseUrl { get; set; } = "";
    public string AiProxyUrl { get; set; } = "";
    public string AiModel { get; set; } = "";
    public int AiMaxTokens { get; set; } = 450;
    public int AiTimeoutSeconds { get; set; } = 25;
}

public enum AiProtocol
{
    OpenAiCompatible,
    GeminiNative,
    ClaudeNative
}

public sealed record AiProviderSpec(
    string Name,
    AiProtocol Protocol,
    string DefaultBaseUrl,
    string DefaultModel,
    bool RequiresApiKey);

public sealed record ResolvedAiEndpoint(
    string ProviderName,
    AiProtocol Protocol,
    string BaseUrl,
    string Model,
    string ApiKey,
    bool RequiresApiKey);

public static class AiProviderPresets
{
    private static readonly Dictionary<string, AiProviderSpec> Specs = new(StringComparer.OrdinalIgnoreCase)
    {
        ["DeepSeek"] = new("DeepSeek", AiProtocol.OpenAiCompatible, "https://api.deepseek.com/v1", "deepseek-flash", true),
        ["OpenAI"] = new("OpenAI", AiProtocol.OpenAiCompatible, "https://api.openai.com/v1", "gpt-6-luna", true),
        ["Gemini"] = new("Gemini", AiProtocol.GeminiNative, "https://generativelanguage.googleapis.com/v1beta", "gemini-3.5-flash-lite", true),
        ["Claude"] = new("Claude", AiProtocol.ClaudeNative, "https://api.anthropic.com/v1", "claude-haiku-5-5", true),
        ["Qwen"] = new("Qwen", AiProtocol.OpenAiCompatible, "https://dashscope.aliyuncs.com/compatible-mode/v1", "qwen-plus", true),
        ["Kimi"] = new("Kimi", AiProtocol.OpenAiCompatible, "https://api.moonshot.cn/v1", "kimi-k3.1-pro-highspeed", true),
        ["Zhipu"] = new("Zhipu", AiProtocol.OpenAiCompatible, "https://open.bigmodel.cn/api/paas/v4", "glm-5.3-flash", true),
        ["OpenRouter"] = new("OpenRouter", AiProtocol.OpenAiCompatible, "https://openrouter.ai/api/v1", "deepseek/deepseek-flash", true),
        ["Ollama"] = new("Ollama", AiProtocol.OpenAiCompatible, "http://127.0.0.1:11434/v1", "qwen4:latest", false),
        ["CustomOpenAI"] = new("CustomOpenAI", AiProtocol.OpenAiCompatible, "https://api.openai.com/v1", "gpt-6-luna", true)
    };

    public static ResolvedAiEndpoint Resolve(IAiSettings config)
    {
        string key = string.IsNullOrWhiteSpace(config.AiProvider) ? "DeepSeek" : config.AiProvider.Trim();
        if (!Specs.TryGetValue(key, out var spec))
            spec = Specs["CustomOpenAI"];

        string baseUrl = string.IsNullOrWhiteSpace(config.AiBaseUrl)
            ? spec.DefaultBaseUrl
            : config.AiBaseUrl.Trim().TrimEnd('/');

        string model = string.IsNullOrWhiteSpace(config.AiModel)
            ? spec.DefaultModel
            : config.AiModel.Trim();

        return new ResolvedAiEndpoint(
            ProviderName: spec.Name,
            Protocol: spec.Protocol,
            BaseUrl: baseUrl,
            Model: model,
            ApiKey: config.AiApiKey?.Trim() ?? "",
            RequiresApiKey: spec.RequiresApiKey
        );
    }
}
