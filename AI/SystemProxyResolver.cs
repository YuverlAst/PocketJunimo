using System.Net;
using Microsoft.Win32;

namespace PelicanPocket.AI;

/// <summary>
/// 可靠的代理地址解析器：
/// 优先级：用户手动配置 AiProxyUrl > 环境变量 HTTPS_PROXY/HTTP_PROXY > Windows 注册表系统代理。
/// 解决 .NET 6 在游戏进程中偶发未正确接管 Windows 系统代理（如 127.0.0.1:10808）导致海外模型超时的问题。
/// </summary>
public static class SystemProxyResolver
{
    public static string? ResolveProxyAddress(string? configuredProxyUrl)
    {
        if (!string.IsNullOrWhiteSpace(configuredProxyUrl))
            return NormalizeProxyUrl(configuredProxyUrl);

        string? envProxy = Environment.GetEnvironmentVariable("HTTPS_PROXY")
            ?? Environment.GetEnvironmentVariable("https_proxy")
            ?? Environment.GetEnvironmentVariable("HTTP_PROXY")
            ?? Environment.GetEnvironmentVariable("http_proxy");
        if (!string.IsNullOrWhiteSpace(envProxy))
            return NormalizeProxyUrl(envProxy);

        if (OperatingSystem.IsWindows())
        {
            string? winProxy = TryReadWindowsSystemProxy();
            if (!string.IsNullOrWhiteSpace(winProxy))
                return NormalizeProxyUrl(winProxy);
        }

        return null;
    }

    public static IWebProxy? BuildWebProxy(string? proxyAddress)
    {
        if (string.IsNullOrWhiteSpace(proxyAddress))
            return null;

        if (!Uri.TryCreate(proxyAddress, UriKind.Absolute, out Uri? uri))
            return null;

        return new WebProxy(uri)
        {
            BypassProxyOnLocal = true
        };
    }

    public static string? NormalizeProxyUrl(string raw)
    {
        string s = raw.Trim();
        if (s.Length == 0)
            return null;

        // Windows 注册表有时存成 "http=127.0.0.1:7890;https=127.0.0.1:7890"
        if (s.Contains('=', StringComparison.Ordinal))
        {
            var parts = s.Split(';', StringSplitOptions.RemoveEmptyEntries);
            string? httpsPart = parts.FirstOrDefault(p => p.StartsWith("https=", StringComparison.OrdinalIgnoreCase));
            string? httpPart = parts.FirstOrDefault(p => p.StartsWith("http=", StringComparison.OrdinalIgnoreCase));
            string? chosen = httpsPart ?? httpPart ?? parts.FirstOrDefault();
            if (!string.IsNullOrWhiteSpace(chosen))
            {
                int eq = chosen.IndexOf('=');
                s = eq >= 0 ? chosen.Substring(eq + 1).Trim() : chosen.Trim();
            }
        }

        if (!s.Contains("://", StringComparison.Ordinal))
            s = "http://" + s;

        return s;
    }

    private static string? TryReadWindowsSystemProxy()
    {
        if (!OperatingSystem.IsWindows())
            return null;

        try
        {
            using RegistryKey? key = Registry.CurrentUser.OpenSubKey(
                @"Software\Microsoft\Windows\CurrentVersion\Internet Settings");
            if (key is null)
                return null;

            object? enabledObj = key.GetValue("ProxyEnable");
            if (enabledObj is int enabled && enabled == 1)
            {
                string? server = key.GetValue("ProxyServer") as string;
                if (!string.IsNullOrWhiteSpace(server))
                    return server;
            }
        }
        catch
        {
            // 忽略注册表读取异常，安全回退直连
        }

        return null;
    }
}
