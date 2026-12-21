namespace Ramsha.Tests;

public class CoreExtensionsAndDtosTests
{
    [Fact]
    public void MoveItem_moves_forward_backward_and_ignores_same_index()
    {
        var items = new List<string> { "a", "b", "c", "d" };

        items.MoveItem(x => x == "a", 2);
        Assert.Equal(["b", "c", "a", "d"], items);

        items.MoveItem(x => x == "d", 0);
        Assert.Equal(["d", "b", "c", "a"], items);

        items.MoveItem(x => x == "b", 1);
        Assert.Equal(["d", "b", "c", "a"], items);
    }

    [Theory]
    [InlineData(-1)]
    [InlineData(3)]
    public void MoveItem_throws_when_target_index_is_out_of_range(int targetIndex)
    {
        var items = new List<int> { 1, 2, 3 };
        Assert.Throws<IndexOutOfRangeException>(() => items.MoveItem(x => x == 1, targetIndex));
    }

    [Theory]
    [InlineData(0, 0, 10, true)]
    [InlineData(10, 0, 10, true)]
    [InlineData(5, 0, 10, true)]
    [InlineData(-1, 0, 10, false)]
    [InlineData(11, 0, 10, false)]
    public void IsBetween_checks_inclusive_bounds(int value, int min, int max, bool expected)
    {
        Assert.Equal(expected, value.IsBetween(min, max));
    }

    [Fact]
    public void PagedResultDto_preserves_paging_metadata_and_items()
    {
        var items = new[] { "x", "y" };
        var page = new PagedResultDto<string>(TotalCount: 25, PageNumber: 2, PageSize: 2, Items: items);

        Assert.Equal(25, page.TotalCount);
        Assert.Equal(2, page.PageNumber);
        Assert.Equal(2, page.PageSize);
        Assert.Equal(items, page.Items);
    }
}
