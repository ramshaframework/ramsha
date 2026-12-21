namespace Ramsha.Common.Contracts;

/// <summary>
/// Base options type supporting DTO type replacement mappings across modules.
/// </summary>
public class ContractsOptionsBase : IContractsOptionsBaseBuilder
{
    /// <summary>Gets the map from base DTO types to replacement DTO types.</summary>
    public Dictionary<Type, Type?> ReplacedDtosTypes { get; } = [];

    /// <inheritdoc />
    public IContractsOptionsBaseBuilder ReplaceDto<TBaseDto, TTargetDto>()
    {
        ReplaceDto(typeof(TBaseDto), typeof(TTargetDto));
        return this;
    }

    /// <inheritdoc />
    public IContractsOptionsBaseBuilder ReplaceDto(Type baseDtoType, Type targetDtoType)
    {
        ReplacedDtosTypes[baseDtoType] = targetDtoType;
        return this;
    }

    /// <summary>Returns the configured replacement type for <typeparamref name="TBaseDto"/>, or itself.</summary>
    public Type GetReplacedDtoOrBase<TBaseDto>()
    {
        return GetReplacedDtoOrBase(typeof(TBaseDto));
    }

    /// <summary>Returns the configured replacement type for <paramref name="baseDto"/>, or itself.</summary>
    public Type GetReplacedDtoOrBase(Type baseDto)
    {
        return ReplacedDtosTypes.ContainsKey(baseDto) ? ReplacedDtosTypes[baseDto] ?? baseDto : baseDto;
    }
}
