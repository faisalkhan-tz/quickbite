using QuickBite.Api.Common;

namespace QuickBite.UnitTests;

public sealed class PagedResultTests
{
    [Theory]
    [InlineData(45, 20, 3)]
    [InlineData(40, 20, 2)]
    [InlineData(1, 20, 1)]
    [InlineData(0, 20, 0)]
    public void Create_computes_total_pages(int totalCount, int pageSize, int expectedPages)
    {
        var result = PagedResult<string>.Create([], page: 1, pageSize, totalCount);

        Assert.Equal(expectedPages, result.TotalPages);
        Assert.Equal(totalCount, result.TotalCount);
        Assert.Equal(1, result.Page);
        Assert.Equal(pageSize, result.PageSize);
    }
}
