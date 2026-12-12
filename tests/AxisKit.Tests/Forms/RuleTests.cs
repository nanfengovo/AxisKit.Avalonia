using AxisKit.Core.Forms;

namespace AxisKit.Tests.Forms;

public sealed class RuleTests
{
    [Fact]
    public void RulesShortCircuitAndKeepOptionalEmptyValuesValid()
    {
        var validate = FieldRules.Combine<string?>(FieldRules.Required("needed"), FieldRules.MaxLength(4, "long"));
        Assert.Equal("needed", validate("     "));
        Assert.Equal("long", validate("hello"));
        Assert.Null(validate("ok"));
        var range = FieldRules.Range(0, 5, "range");
        Assert.Null(range(null));
        Assert.Null(range(0));
        Assert.Null(range(5));
        Assert.Equal("range", range(-1));
        Assert.Throws<ArgumentOutOfRangeException>(() => FieldRules.Range(5, 0, "invalid"));
    }

    [Fact]
    public void FiltersDistinctOptionsInInputOrderAndWrapsHighlight()
    {
        var search = new OptionSearch();
        search.SetOptions(["Beta", "Alpha", "Beta", "", "Delta", "北京"]);
        search.Filter("  tA ");
        Assert.Equal(["Beta", "Delta"], search.Matches.ToArray());
        search.Move(-1);
        Assert.Equal("Delta", search.Highlighted);
        search.Move(1);
        Assert.Equal("Beta", search.Highlighted);
        search.Filter(null, "Alpha");
        Assert.Equal(1, search.HighlightedIndex);
        search.Filter("京");
        Assert.Equal("北京", search.Highlighted);
        search.Filter("xyz");
        search.Move(-1);
        Assert.Null(search.Highlighted);
        Assert.Equal(-1, search.HighlightedIndex);
    }
}
