using Genisis.Api.Plans;

namespace Genisis.Api.Tests;

/// <summary>The list sizes of the Plan Maintenance lists: 500, 1000, 1500, 2000 or All (0); anything else is the default 500.</summary>
public class ListSizeTests
{
    [Theory]
    [InlineData(null, 500)]
    [InlineData(500, 500)]
    [InlineData(1000, 1000)]
    [InlineData(1500, 1500)]
    [InlineData(2000, 2000)]
    [InlineData(0, ListSize.AllCeiling)]
    [InlineData(750, 500)]
    [InlineData(-1, 500)]
    [InlineData(1_000_000, 500)]
    public void A_list_size_is_one_of_the_offered_ones(int? max, int limit) => Assert.Equal(limit, ListSize.Resolve(max));
}
