using System.Data.Common;
using Microsoft.EntityFrameworkCore.Diagnostics;
using Microsoft.Data.Sqlite;
using Microsoft.EntityFrameworkCore;
using Microsoft.Extensions.DependencyInjection;
using Moq;
using Ramsha.Common.Domain;
using Ramsha.EntityFrameworkCore;
using Ramsha.UnitOfWork.Abstractions;

namespace Ramsha.Tests;

public sealed class SpecificationTests
{
    [Fact]
    public void Ordering_chains_are_isolated_from_other_specs_include_and_cache_conditions()
    {
        var first = new Specification<Row>(); var second = new Specification<Row>();
        var order = first.Query.OrderBy(x => x.Name);
        second.Query.Include(x => x.Children, false);
        first.Query.EnableCache("not-enabled", false);
        order.ThenByDescending(x => x.Id);
        Assert.Equal(new[] { OrderTypeEnum.OrderBy, OrderTypeEnum.ThenByDescending }, first.OrderExpressions.Select(x => x.OrderType));

        var skipped = new Specification<Row>();
        var skippedOrder = skipped.Query.OrderBy(x => x.Name, false);
        second.Query.OrderBy(x => x.Id);
        skippedOrder.ThenBy(x => x.Id);
        Assert.Empty(skipped.OrderExpressions);
    }

    [Fact]
    public void Interleaved_roots_on_the_same_spec_preserve_their_own_conditions()
    {
        var spec = new Specification<Row>();
        var enabled = spec.Query.OrderBy(x => x.Id);
        var disabled = spec.Query.OrderByDescending(x => x.Name, false);
        enabled.ThenBy(x => x.Name);
        disabled.ThenByDescending(x => x.Active);
        Assert.Equal(new[] { OrderTypeEnum.OrderBy, OrderTypeEnum.ThenBy }, spec.OrderExpressions.Select(x => x.OrderType));

        var projected = new Specification<Row, string>();
        var skippedOrder = projected.Query.OrderBy(x => x.Id, false);
        projected.Query.EnableCache("enabled");
        skippedOrder.ThenBy(x => x.Name);
        Assert.Empty(projected.OrderExpressions);
        var skippedInclude = projected.Query.Include(x => x.Children, false);
        projected.Query.OrderBy(x => x.Name);
        skippedInclude.ThenInclude(x => x.Leaf);
        Assert.Empty(projected.IncludeExpressions);
    }

    [Fact]
    public async Task Conditional_chain_state_survives_thread_handoff_and_is_not_thread_static()
    {
        var first = new Specification<Row>();
        var skipped = first.Query.OrderBy(x => x.Id, false);
        await Task.Run(() => skipped.ThenBy(x => x.Name));
        Assert.Empty(first.OrderExpressions);
        var enabled = first.Query.OrderBy(x => x.Id);
        await Task.Run(() =>
        {
            new Specification<Row>().Query.Include(x => x.Children, false);
            enabled.ThenBy(x => x.Name);
        });
        Assert.Equal(2, first.OrderExpressions.Count());
    }

    [Fact]
    public void Conditional_include_chains_do_not_affect_another_chain_or_projection()
    {
        var first = new Specification<Row>(); var other = new Specification<Row>();
        var include = first.Query.Include(x => x.Children);
        other.Query.Include(x => x.Children, false);
        include.ThenInclude(x => x.Leaf);
        Assert.Equal(2, first.IncludeExpressions.Count());

        var skipped = new Specification<Row>();
        var disabled = skipped.Query.Include(x => x.Children, false);
        other.Query.OrderBy(x => x.Id);
        disabled.ThenInclude(x => x.Leaf);
        Assert.Empty(skipped.IncludeExpressions);

        var projected = new Specification<Row, string>();
        var projectedInclude = projected.Query.Include(x => x.Children);
        projected.Query.EnableCache("skipped", false);
        projectedInclude.ThenInclude(x => x.Leaf);
        projected.Query.OrderByDescending(x => x.Name).ThenBy(x => x.Id).Select(x => x.Name);
        Assert.Equal(2, projected.IncludeExpressions.Count());
        Assert.Equal(2, projected.OrderExpressions.Count());
    }

    [Fact]
    public void Skipped_then_chains_do_not_resume_but_new_roots_start_normally()
    {
        var spec = new Specification<Row>();
        spec.Query.OrderBy(x => x.Id).ThenBy(x => x.Name, false).ThenByDescending(x => x.Active);
        Assert.Single(spec.OrderExpressions);
        spec.Query.Include(x => x.Children).ThenInclude(x => x.Leaf, false).ThenInclude(x => x!.Name);
        Assert.Single(spec.IncludeExpressions);
        spec.Query.Include("Children.Leaf");
        Assert.Single(spec.IncludeStrings);
    }

    [Theory]
    [InlineData(0, 1)]
    [InlineData(-1, 1)]
    [InlineData(10, 0)]
    [InlineData(10, -1)]
    [InlineData(2, int.MaxValue)]
    public void Page_specs_reject_invalid_size_number_and_overflow(int size, int number)
    {
        Assert.Throws<ArgumentOutOfRangeException>(() => new PageSpecification<Row>(new(size, number)));
        Assert.Throws<ArgumentOutOfRangeException>(() => new PageSpecification<Row, string>(new(size, number)));
    }

    [Fact]
    public void Page_specs_validate_null_and_keep_init_metadata_and_offsets_in_sync()
    {
        Assert.Throws<ArgumentNullException>(() => new PageSpecification<Row>(null!));
        var spec = new PageSpecification<Row>(new(2, 1)) { PaginationParams = new(3, 2) };
        Assert.Equal(3, spec.Skip); Assert.Equal(3, spec.Take);
        var projected = new PageSpecification<Row, string>(new(2, 1)) { PaginationParams = new(3, 2) };
        Assert.Equal(3, projected.Skip); Assert.Equal(3, projected.Take);
        Assert.Equal(0, new PageSpecification<Row>(new(int.MaxValue, 1)).Skip);
    }

    [Fact]
    public void Explicit_skip_take_reject_negatives_but_support_zero_and_conditional_noops()
    {
        var spec = new Specification<Row>();
        Assert.Throws<ArgumentOutOfRangeException>(() => spec.Query.Skip(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => spec.Query.Take(-1));
        spec.Query.Skip(-10, false).Take(-10, false);
        Assert.Equal(-1, spec.Skip); Assert.Equal(-1, spec.Take);
        spec.Query.Skip(0).Take(0);
        Assert.Empty(spec.Evaluate([new Row()]));
        Assert.Throws<DuplicateTakeException>(() => spec.Query.Take(1));
        Assert.Throws<DuplicateSkipException>(() => spec.Query.Skip(1));
    }

    [Fact]
    public async Task Conventional_repository_paging_also_rejects_invalid_arguments_before_querying()
    {
        using var f = new DatabaseFixture(); f.Counter.Commands.Clear();
        var invalid = new PaginationParams(-1, 1);
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => f.Rows.GetPagedAsync(invalid));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => f.Rows.GetPagedAsync(invalid, x => x.Name));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => f.Rows.GetPagedAsync(invalid, criteria: x => x.Active));
        await Assert.ThrowsAsync<ArgumentOutOfRangeException>(() => f.Rows.GetPagedAsync(invalid, x => x.Name, x => x.Active));
        Assert.Empty(f.Counter.Commands);
    }

    [Fact]
    public async Task All_checks_all_visible_entities_in_one_statement_not_just_the_matching_subset()
    {
        using var f = new DatabaseFixture();
        var spec = new Specification<Row>();
        spec.Query.Where(x => x.Active).Take(0).Include("NotARealNavigation");
        f.Counter.Commands.Clear();
        Assert.False(await f.Rows.AllAsync(spec));
        Assert.Single(f.Counter.Commands);
        f.Db.Rows.Single(x => x.Id == 2).Active = true; await f.Db.SaveChangesAsync();
        Assert.True(await f.Rows.AllAsync(spec)); // Hidden inactive row is excluded by the global filter.
        var none = new Specification<Row>(); none.Query.Where(x => false);
        Assert.False(await f.Rows.AllAsync(none));
        foreach (var row in f.Db.Rows) row.Visible = false;
        await f.Db.SaveChangesAsync();
        Assert.True(await f.Rows.AllAsync(none)); // Empty universe is vacuously true.
    }

    [Fact]
    public async Task All_combines_where_and_grouped_search_without_running_post_processing()
    {
        using var f = new DatabaseFixture();
        var spec = new Specification<Row>();
        spec.Query.Where(x => x.Id > 0).Search(x => x.Name, "%");
        spec.Query.PostProcessingAction(_ => throw new InvalidOperationException("Aggregate must not execute this"));
        Assert.True(await f.Rows.AllAsync(spec));
        spec.Query.Search(x => x.Name, "A%", group: 2);
        Assert.False(await f.Rows.AllAsync(spec));
    }

    [Fact]
    public async Task Entity_and_readonly_lists_postprocess_once_after_paging_like_in_memory()
    {
        using var f = new DatabaseFixture(); var calls = 0;
        var spec = new Specification<Row>();
        spec.Query.OrderBy(x => x.Id).Skip(1).Take(2).PostProcessingAction(rows => { calls++; return rows.Reverse(); });
        var source = await f.Db.Rows.AsNoTracking().ToListAsync();
        var expected = spec.Evaluate(source).Select(x => x.Id).ToArray(); Assert.Equal(1, calls);
        Assert.Equal(expected, (await f.Rows.GetListAsync(spec)).Select(x => x.Id)); Assert.Equal(2, calls);
        f.Db.ChangeTracker.Clear();
        Assert.Equal(expected, (await f.Rows.ReadOnlyListAsync(spec)).Select(x => x.Id)); Assert.Equal(3, calls);
        Assert.Empty(f.Db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Projection_postprocesses_results_not_hidden_entity_action_and_matches_in_memory()
    {
        using var f = new DatabaseFixture(); var calls = 0;
        var spec = new Specification<Row, string>();
        ((ISpecificationBuilder<Row>)spec.Query).PostProcessingAction(_ => throw new InvalidOperationException("Hidden entity action"));
        spec.Query.OrderBy(x => x.Id).Select(x => x.Name);
        spec.Query.PostProcessingAction(names => { calls++; return names.Select(x => "result:" + x).Reverse(); });
        var source = await f.Db.Rows.AsNoTracking().ToListAsync();
        var expected = spec.Evaluate(source).ToArray();
        Assert.Equal(expected, await f.Rows.GetListAsync(spec));
        Assert.Equal(expected, await f.Rows.ReadOnlyListAsync(spec));
        Assert.Equal(3, calls);
    }

    [Fact]
    public async Task Page_postprocess_does_not_change_total_and_aggregates_or_single_reads_do_not_run_it()
    {
        using var f = new DatabaseFixture(); var calls = 0;
        var spec = new PageSpecification<Row, string>(new(2, 1));
        spec.Query.OrderBy(x => x.Id).Select(x => x.Name);
        spec.Query.PostProcessingAction(names => { calls++; return names.Take(1); });
        var result = await f.Rows.GetPagedAsync(spec);
        Assert.Equal(3, result.PagedInfo.Total); Assert.Equal(new[] { "A" }, result.Value); Assert.Equal(1, calls);
        Assert.Equal(3, await f.Rows.CountAsync(spec)); Assert.True(await f.Rows.AnyAsync(spec));
        Assert.True(await f.Rows.AllAsync(spec)); Assert.Equal(1, calls);
        var single = new Specification<Row>();
        single.Query.OrderBy(x => x.Id).PostProcessingAction(_ => throw new InvalidOperationException());
        Assert.Equal(1, (await f.Rows.FindAsync(single))!.Id);
        Assert.Equal(1, (await f.Rows.ReadOnlyAsync(single))!.Id);
    }

    [Fact]
    public async Task SelectMany_preserves_documented_parent_paging_and_total()
    {
        using var f = new DatabaseFixture();
        var spec = new PageSpecification<Row, string>(new(1, 1));
        spec.Query.OrderBy(x => x.Id).SelectMany(x => x.Children.Select(c => c.Name));
        var result = await f.Rows.GetPagedAsync(spec);
        Assert.Equal(3, result.PagedInfo.Total);
        Assert.Equal(new[] { "A1", "A2" }, result.Value.OrderBy(x => x)); // One parent, two children.
        var source = await f.Db.Rows.Include(x => x.Children).AsNoTracking().ToListAsync();
        Assert.Equal(spec.Evaluate(source).OrderBy(x => x), result.Value.OrderBy(x => x));
    }

    [Fact]
    public async Task EF_includes_collection_and_reference_chains_still_materialize_correctly()
    {
        using var f = new DatabaseFixture();
        var spec = new Specification<Row>();
        var include = spec.Query.Where(x => x.Id == 1).Include(x => x.Children);
        new Specification<Row>().Query.Include(x => x.Children, false);
        include.ThenInclude(x => x.Leaf);
        var row = Assert.Single(await f.Rows.ReadOnlyListAsync(spec));
        Assert.Equal(2, row.Children.Count);
        Assert.All(row.Children, x => Assert.NotNull(x.Leaf));
        var childSpec = new Specification<Child>();
        childSpec.Query.Where(x => x.Id == 11).Include(x => x.Root).ThenInclude(x => x.Children);
        var child = Assert.Single(await f.Children.ReadOnlyListAsync(childSpec));
        Assert.Equal(2, child.Root.Children.Count);
        Assert.Same(child, child.Root.Children.Single(x => x.Id == child.Id));
        Assert.Empty(f.Db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Readonly_specifications_override_default_no_tracking_for_circular_includes()
    {
        using var f = new DatabaseFixture(QueryTrackingBehavior.NoTracking);
        var spec = new Specification<Child>();
        spec.Query.Where(x => x.Id == 11).Include("Root.Children");
        var listed = Assert.Single(await f.Children.ReadOnlyListAsync(spec));
        var single = await f.Children.ReadOnlyAsync(spec);
        var projected = new Specification<Child, Child>();
        projected.Query.Where(x => x.Id == 11).Include(x => x.Root).ThenInclude(x => x.Children).Select(x => x);
        var projectedChild = Assert.Single(await f.Children.ReadOnlyListAsync(projected));
        foreach (var child in new[] { listed, single!, projectedChild })
        {
            Assert.Equal(2, child.Root.Children.Count);
            Assert.Same(child, child.Root.Children.Single(x => x.Id == child.Id));
        }
        Assert.Empty(f.Db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Conventional_readonly_queries_preserve_circular_includes_without_tracking()
    {
        using var f = new DatabaseFixture();
        var includes = new System.Linq.Expressions.Expression<Func<Child, object>>[] { x => x.Root.Children };
        var listed = Assert.Single(await f.Children.ReadOnlyListAsync(x => x.Id == 11, includes));
        var found = await f.Children.ReadOnlyAsync(x => x.Id == 11, includes);
        var byId = await f.Children.ReadOnlyAsync(11, includes);
        Assert.True(await f.Children.AnyAsync(11));
        Assert.False(await f.Children.AnyAsync(999));
        var paged = await f.Children.GetPagedAsync(new(10, 1), x => x.Id == 11, includes);
        var page = Assert.Single(paged.Value);
        var projected = Assert.Single((await f.Children.GetPagedAsync(new(10, 1), x => x, x => x.Id == 11, includes)).Value);
        var pageSpec = new PageSpecification<Child, Child>(new(10, 1));
        pageSpec.Query.Where(x => x.Id == 11).Include(x => x.Root).ThenInclude(x => x.Children).Select(x => x);
        var specPage = Assert.Single((await f.Children.GetPagedAsync(pageSpec)).Value);
        foreach (var child in new[] { listed, found!, byId!, page, projected, specPage })
        {
            Assert.Equal(2, child.Root.Children.Count);
            Assert.Same(child, child.Root.Children.Single(x => x.Id == child.Id));
        }
        Assert.Empty(f.Db.ChangeTracker.Entries());
    }

    [Fact]
    public async Task Any_by_id_uses_exists_without_tracking_entities_or_bypassing_filters()
    {
        using var f = new DatabaseFixture();
        f.Counter.Commands.Clear();

        Assert.True(await f.Children.AnyAsync(11));
        Assert.False(await f.Children.AnyAsync(999));
        Assert.False(await f.Rows.AnyAsync(3)); // Row 3 exists but is excluded by the global filter.

        Assert.Equal(3, f.Counter.Commands.Count);
        Assert.All(f.Counter.Commands, command => Assert.Contains("EXISTS", command, StringComparison.OrdinalIgnoreCase));
        Assert.Empty(f.Db.ChangeTracker.Entries());

        Assert.NotNull(await f.Db.Rows.IgnoreQueryFilters().SingleAsync(x => x.Id == 3));
        Assert.False(await f.Rows.AnyAsync(3)); // Even a tracked, filtered-out entity must not satisfy AnyAsync.
    }

    [Fact]
    public async Task Cancelled_specification_queries_do_not_fall_back_to_in_memory()
    {
        using var f = new DatabaseFixture();
        using var cancellation = new CancellationTokenSource(); cancellation.Cancel();
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => f.Rows.AllAsync(new Specification<Row>(), cancellation.Token));
        await Assert.ThrowsAnyAsync<OperationCanceledException>(() => f.Rows.GetListAsync(new Specification<Row>(), cancellation.Token));
    }

    private sealed class QueryCounter : DbCommandInterceptor
    {
        public List<string> Commands { get; } = [];
        public override InterceptionResult<DbDataReader> ReaderExecuting(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result)
        { Commands.Add(command.CommandText); return result; }
        public override ValueTask<InterceptionResult<DbDataReader>> ReaderExecutingAsync(DbCommand command, CommandEventData eventData,
            InterceptionResult<DbDataReader> result, CancellationToken cancellationToken = default)
        { Commands.Add(command.CommandText); return ValueTask.FromResult(result); }
    }

    private sealed class DatabaseFixture : IDisposable
    {
        private readonly SqliteConnection connection = new("Data Source=:memory:");
        private readonly ServiceProvider services;
        public SpecificationContext Db { get; }
        public QueryCounter Counter { get; } = new();
        public EFCoreRepository<SpecificationContext, Row, int> Rows { get; }
        public EFCoreRepository<SpecificationContext, Child, int> Children { get; }

        public DatabaseFixture(QueryTrackingBehavior tracking = QueryTrackingBehavior.TrackAll)
        {
            connection.Open();
            Db = new(new DbContextOptionsBuilder<SpecificationContext>().UseSqlite(connection)
                .UseQueryTrackingBehavior(tracking).AddInterceptors(Counter).Options);
            Db.Database.EnsureCreated();
            Db.Rows.AddRange(
                new Row { Id = 1, Name = "A", Active = true, Children = [MakeChild(11, "A1"), MakeChild(12, "A2")] },
                new Row { Id = 2, Name = "B", Active = false, Children = [MakeChild(21, "B1")] },
                new Row { Id = 3, Name = "Hidden", Active = false, Visible = false },
                new Row { Id = 4, Name = "D", Active = true });
            Db.SaveChanges(); Db.ChangeTracker.Clear();
            var provider = new Mock<IDbContextProvider<SpecificationContext>>(); provider.Setup(x => x.GetDbContextAsync()).ReturnsAsync(Db);
            var work = new Mock<IUnitOfWorkManager>(); work.SetupGet(x => x.Current).Returns(Mock.Of<IUnitOfWork>());
            services = new ServiceCollection().AddSingleton(provider.Object).AddSingleton(work.Object).BuildServiceProvider();
            Rows = new() { ServiceProvider = services }; Children = new() { ServiceProvider = services };
        }
        private static Child MakeChild(int id, string name) => new() { Id = id, Name = name, Leaf = new Leaf { Id = id, Name = "leaf:" + name } };
        public void Dispose() { services.Dispose(); Db.Dispose(); connection.Dispose(); }
    }

    public sealed class SpecificationContext(DbContextOptions<SpecificationContext> options) : DbContext(options), IEFDbContext
    {
        public DbSet<Row> Rows => Set<Row>();
        protected override void OnModelCreating(ModelBuilder builder)
        {
            builder.Entity<Row>().HasQueryFilter(x => x.Visible);
            builder.Entity<Row>().HasMany(x => x.Children).WithOne(x => x.Root).HasForeignKey(x => x.RootId);
        }
    }
    public sealed class Row : Entity<int>
    {
        public string Name { get; set; } = "";
        public bool Active { get; set; }
        public bool Visible { get; set; } = true;
        public ICollection<Child> Children { get; set; } = new List<Child>();
    }
    public sealed class Child : Entity<int>
    {
        public string Name { get; set; } = "";
        public int RootId { get; set; }
        public Row Root { get; set; } = null!;
        public int? LeafId { get; set; }
        public Leaf? Leaf { get; set; }
    }
    public sealed class Leaf : Entity<int>
    {
        public string Name { get; set; } = "";
    }
}
