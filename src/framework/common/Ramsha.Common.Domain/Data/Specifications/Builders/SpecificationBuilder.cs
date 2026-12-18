namespace Ramsha.Common.Domain
{
    internal class SpecificationBuilder<T>
        : ICacheSpecificationBuilder<T>, IOrderedSpecificationBuilder<T>, ISpecificationBuilder<T>
    {
        public Specification<T> Specification { get; }

        // State belongs to the returned fluent chain, never to a thread/entity type.
        internal bool IsChainDiscarded { get; }
        internal static bool IsDiscarded(ISpecificationBuilder<T> builder)
            => builder is SpecificationBuilder<T> concrete && concrete.IsChainDiscarded;

        public SpecificationBuilder(Specification<T> specification, bool isChainDiscarded = false)
        {
            Specification = specification;
            IsChainDiscarded = isChainDiscarded;
        }
    }

    internal class SpecificationBuilder<T, TResult> : SpecificationBuilder<T>,
    ICacheSpecificationBuilder<T, TResult>, IOrderedSpecificationBuilder<T, TResult>, ISpecificationBuilder<T, TResult>
    {
        public new Specification<T, TResult> Specification { get; }

        public SpecificationBuilder(Specification<T, TResult> specification, bool isChainDiscarded = false)
            : base(specification, isChainDiscarded)
        {
            Specification = specification;
        }
    }

    internal class IncludableSpecificationBuilder<T, TResult, TProperty>
       : SpecificationBuilder<T, TResult>, IIncludableSpecificationBuilder<T, TResult, TProperty> where T : class
    {
        public IncludableSpecificationBuilder(Specification<T, TResult> specification, bool isChainDiscarded = false) : base(specification, isChainDiscarded)
        {
        }
    }

    internal class IncludableSpecificationBuilder<T, TProperty>
        : SpecificationBuilder<T>, IIncludableSpecificationBuilder<T, TProperty> where T : class
    {
        public IncludableSpecificationBuilder(Specification<T> specification, bool isChainDiscarded = false) : base(specification, isChainDiscarded)
        {
        }
    }
}