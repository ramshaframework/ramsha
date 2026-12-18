# Specification query semantics

## Conditional fluent chains

`OrderBy` / `OrderByDescending` and typed `Include` start independent chains.
A false condition discards that chain's subsequent `ThenBy` / `ThenInclude`
operations. A false condition on a continuation also discards its subsequent
continuations. Starting another root chain does not change an existing chain.
Cache configuration does not affect ordering or include conditions.

Discard state belongs to the returned builder, not to a static/thread-local
flag. Always continue with the returned builder. Specifications themselves are
mutable during construction; this does **not** make concurrent mutation of the
same specification safe, or allow reordering a sequence of `ThenInclude` calls
from separate active navigation paths on one specification.

## AllAsync(specification)

The universe is the repository's source query, including its global filters.
Every visible source entity must satisfy the specification's criteria (Where
and grouped Search). Empty sources return true. Ordering, includes, pagination,
projection and post-processing are ignored.

The EF implementation compares the source and matching cardinalities within
one database statement, rather than calling `All(_ => true)` on an already
filtered query or executing two separate count commands. It does not load
entities to perform this comparison. Custom criteria evaluators must preserve
the subset/cardinality contract of the built-in Where/Search evaluators.

## PostProcessingAction

Repository specification list reads (`GetListAsync`, `ReadOnlyListAsync`, and
`GetPagedAsync`) invoke the action once after database materialization,
pagination and projection. Projected specifications invoke only the TResult
action, not a hidden entity-level action. In-memory evaluation follows the same
projection/post-processing order.

The action executes in memory and may filter, reorder or expand the list.
It does not affect database totals, Count/Any/All, or single-result reads.
Read-only queries still use no-tracking database materialization; the action
itself is arbitrary user code and remains the caller's responsibility.

## Pagination

`PageSpecification` and repository pagination overloads require positive
PageSize and PageNumber. Null parameters, invalid values and source offsets
larger than Int32.MaxValue are rejected before querying. Replacing a page
specification's PaginationParams in an object initializer also updates its
Skip/Take values. Explicit builder Skip/Take accept zero but reject negative
values when their condition is true; existing duplicate-operation guards remain.

Paging and Total are over **source/parent entities**, before projection. With
SelectMany, one parent can produce multiple result rows, so a page can contain
more (or fewer) flattened results than PageSize. This preserves existing behavior;
use a repository/query whose source is the child entity when child-row paging
and child-row totals are required.

## Regression checks

`tests/Ramsha.Tests/SpecificationTests.cs` contains fluent-chain and validation
unit tests plus SQLite repository tests for All, post-processing, global filters,
includes, SelectMany parent paging, and cancellation. Run:

```sh
dotnet test tests/Ramsha.Tests/Ramsha.Tests.csproj --filter FullyQualifiedName~SpecificationTests
```

The editing environment did not have a .NET SDK, so these tests have not been
compiled or executed here. C# syntax parsing and `git diff --check` are not a
substitute for running the tests, including verification of EF SQL translation.
