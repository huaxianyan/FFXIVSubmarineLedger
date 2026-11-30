namespace FFXIVSubmarineLedger.Domain.Settings;

/// <summary>Which network path update checks take. Direct GitHub access is unreliable
/// from CN networks, which is why a proxy is configurable at all.</summary>
public enum ProxyMode
{
    /// <summary>Follow the Windows system proxy settings.</summary>
    System = 0,

    /// <summary>No proxy.</summary>
    Direct = 1,

    /// <summary>Use the address filled in below, e.g. <c>http://127.0.0.1:7890</c>.</summary>
    Custom = 2,
}
