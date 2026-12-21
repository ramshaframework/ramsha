namespace Ramsha.Common.Contracts;

/// <summary>
/// Builder contract for replacing module DTO types with custom derived implementations.
/// </summary>
public interface IContractsOptionsBaseBuilder
{
    /// <summary>Replaces <typeparamref name="TBaseDto"/> with <typeparamref name="TTargetDto"/>.</summary>
    IContractsOptionsBaseBuilder ReplaceDto<TBaseDto, TTargetDto>();

    /// <summary>Replaces <paramref name="baseDtoType"/> with <paramref name="targetDtoType"/>.</summary>
    IContractsOptionsBaseBuilder ReplaceDto(Type baseDtoType, Type targetDtoType);
}
