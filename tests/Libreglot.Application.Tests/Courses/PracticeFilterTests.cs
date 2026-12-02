using Libreglot.Application.Courses;
using Libreglot.Domain.Enums;

namespace Libreglot.Application.Tests.Courses;

public sealed class PracticeFilterTests
{
    [Fact]
    public void All_matches_everything()
    {
        Assert.True(PracticeFilter.All.Matches(CefrLevel.A1, 3));
        Assert.True(PracticeFilter.All.Matches(CefrLevel.B2, null));
    }

    [Fact]
    public void Level_filter_ignores_unit()
    {
        var filter = new PracticeFilter(CefrLevel.A1);
        Assert.True(filter.Matches(CefrLevel.A1, 12));
        Assert.True(filter.Matches(CefrLevel.A1, null));
        Assert.False(filter.Matches(CefrLevel.A2, 12));
    }

    [Fact]
    public void Unit_filter_matches_only_that_unit_of_that_level()
    {
        var filter = new PracticeFilter(CefrLevel.A2, 5);
        Assert.True(filter.Matches(CefrLevel.A2, 5));
        Assert.False(filter.Matches(CefrLevel.A2, 6));
        Assert.False(filter.Matches(CefrLevel.A1, 5));
        Assert.False(filter.Matches(CefrLevel.A2, null));
    }

    [Fact]
    public void IncludesUpTo_covers_earlier_levels_and_earlier_units()
    {
        var upTo = new PracticeFilter(CefrLevel.A2, 10);
        Assert.True(upTo.IncludesUpTo(CefrLevel.A1, 40));
        Assert.True(upTo.IncludesUpTo(CefrLevel.A2, 10));
        Assert.True(upTo.IncludesUpTo(CefrLevel.A2, null));
        Assert.False(upTo.IncludesUpTo(CefrLevel.A2, 11));
        Assert.False(upTo.IncludesUpTo(CefrLevel.B1, 1));
    }
}
