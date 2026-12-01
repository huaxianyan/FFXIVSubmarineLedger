using System.Globalization;
using System.Net;
using FFXIVSubmarineLedger.Domain.Settings;

namespace FFXIVSubmarineLedger.Application.Updates;

/// <remarks>
/// Direct GitHub access often fails on mainland connections, so all three modes must work, and a
/// wrong setting has to say what is wrong instead of surfacing as "update check failed".
/// Fields are separate (protocol, host, port) so the user never types a URL scheme by hand.
/// </remarks>
public static class ProxySelector
{
    /// <summary>
    /// Default ports per protocol, filled in when the user leaves the port empty.
    /// </summary>
    public static int DefaultPort(ProxyProtocol protocol) => protocol switch
    {
        ProxyProtocol.Http => 8080,
        ProxyProtocol.Socks5 => 1080,
        ProxyProtocol.Socks4 => 1080,
        ProxyProtocol.Socks4a => 1080,
        _ => 8080,
    };

    /// <summary>Protocol in URI form; SocketsHttpHandler accepts exactly these four.</summary>
    public static string SchemeOf(ProxyProtocol protocol) => protocol switch
    {
        ProxyProtocol.Http => "http",
        ProxyProtocol.Socks5 => "socks5",
        ProxyProtocol.Socks4 => "socks4",
        ProxyProtocol.Socks4a => "socks4a",
        _ => "http",
    };

    /// <summary>Build the URI WebProxy accepts; internal only, never shown to the user.</summary>
    public static Uri BuildUri(ProxyProtocol protocol, string host, int port) =>
        new(string.Create(
            CultureInfo.InvariantCulture,
            $"{SchemeOf(protocol)}://{host.Trim()}:{(port > 0 ? port : DefaultPort(protocol))}"));

    /// <remarks>
    /// Returns a localization key (null when valid). Common mistakes get a specific message:
    /// pasting a whole <c>http://host:port</c> into the host field, or a port inside the host.
    /// </remarks>
    public static string? Validate(ProxyProtocol protocol, string? host, int port)
    {
        if (!Enum.IsDefined(protocol))
            return "settings.proxyBadProtocol";

        if (string.IsNullOrWhiteSpace(host))
            return "settings.proxyEmptyHost";

        string trimmed = host.Trim();

        if (trimmed.Contains("://", StringComparison.Ordinal))
            return "settings.proxyNoScheme";

        if (trimmed.Contains(':', StringComparison.Ordinal))
            return "settings.proxyPortInHost";

        if (trimmed.Contains('/') || trimmed.Contains('\\'))
            return "settings.proxyNoPath";

        if (port is < 1 or > 65535)
            return "settings.proxyBadPort";

        return null;
    }

    /// <summary>Build an <see cref="HttpClientHandler" /> per settings.</summary>
    public static HttpClientHandler CreateHandler(ProxyMode mode, ProxyProtocol protocol, string? host, int port)
    {
        if (mode != ProxyMode.Custom)
        {
            // System follows the OS proxy; Direct turns it off explicitly.
            return new HttpClientHandler { UseProxy = mode == ProxyMode.System };
        }

        var handler = new HttpClientHandler
        {
            UseProxy = true,
            Proxy = new WebProxy(BuildUri(protocol, host?.Trim() ?? string.Empty, port)),
        };

        return handler;
    }
}
