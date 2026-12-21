namespace Ramsha.Common.Domain;

/// <summary>Fluent builder returned after enabling caching on a projected specification.</summary>
public interface ICacheSpecificationBuilder<T, TResult>
    : ISpecificationBuilder<T, TResult>, ICacheSpecificationBuilder<T>
{
}

/// <summary>Fluent builder returned after enabling caching on a specification.</summary>
public interface ICacheSpecificationBuilder<T>
    : ISpecificationBuilder<T>
{
}

/// <summary>Fluent builder returned after applying ordering on a projected specification.</summary>
public interface IOrderedSpecificationBuilder<T, TResult>
    : ISpecificationBuilder<T, TResult>, IOrderedSpecificationBuilder<T>
{
}

/// <summary>Fluent builder returned after applying ordering on a specification.</summary>
public interface IOrderedSpecificationBuilder<T>
    : ISpecificationBuilder<T>
{
}

/// <summary>Fluent builder for configuring a projected <see cref="Specification{T, TResult}"/>.</summary>
public interface ISpecificationBuilder<T, TResult>
    : ISpecificationBuilder<T>
{
    /// <summary>Gets the underlying projected specification instance.</summary>
    new Specification<T, TResult> Specification { get; }
}

/// <summary>Fluent builder for configuring a <see cref="Specification{T}"/>.</summary>
public interface ISpecificationBuilder<T>
{
    /// <summary>Gets the underlying specification instance.</summary>
    Specification<T> Specification { get; }
}

/// <summary>Fluent builder returned after including a navigation property on a projected specification.</summary>
public interface IIncludableSpecificationBuilder<T, TResult, out TProperty>
    : ISpecificationBuilder<T, TResult>, IIncludableSpecificationBuilder<T, TProperty> where T : class
{
}

/// <summary>Fluent builder returned after including a navigation property on a specification.</summary>
public interface IIncludableSpecificationBuilder<T, out TProperty>
    : ISpecificationBuilder<T> where T : class
{
}
