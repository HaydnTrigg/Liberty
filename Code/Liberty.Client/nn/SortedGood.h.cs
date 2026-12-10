
namespace Liberty.Client;

public partial class SortedGood
{
    public LocationMarketGood? good;
    public int index;
}

public partial class GoodName
{
    public string text { get; set => field = Text.Fit(value, 63); } = "";
}
