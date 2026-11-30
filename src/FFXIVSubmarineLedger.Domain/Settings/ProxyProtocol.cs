namespace FFXIVSubmarineLedger.Domain.Settings;

/// <summary>
/// Proxy protocols. Only the schemes SocketsHttpHandler actually accepts:
/// http / socks4 / socks4a / socks5. A <c>https://</c> proxy throws
/// <see cref="NotSupportedException" /> at runtime, so the UI does not offer it.
/// </summary>
public enum ProxyProtocol
{
    Http = 0,
    Socks5 = 1,
    Socks4 = 2,
    Socks4a = 3,
}
