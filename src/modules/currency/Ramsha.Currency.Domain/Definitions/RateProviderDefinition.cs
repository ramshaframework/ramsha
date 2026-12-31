using Ramsha;
using Ramsha.Common.Domain;
using Ramsha.Currency.Shared;

namespace Ramsha.Currency.Domain;

public class RateProviderDefinition
{
    public string Code { get; private set; } = null!;
    public string DisplayName { get; internal set; } = null!;
    public RateProviderKind Kind { get; internal set; }
    public RateProviderMethod Method { get; internal set; }
    public TimeSpan FetchInterval { get; internal set; }

    internal RateProviderDefinition(string code, RateProviderKind kind = RateProviderKind.Other)
    {
        Code = code;
        DisplayName = code;
        Kind = kind;
        Method = RateProviderMethod.Manual;
    }

    public static RateProviderDefinition Create(string code, RateProviderKind kind = RateProviderKind.Other)
        => new RateProviderDefinition(code, kind);
}
