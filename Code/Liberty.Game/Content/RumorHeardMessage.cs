namespace Liberty.Game.Content;

public class RumorHeardMessage
{
    public uint Client;
    public string Fixture { get; set => field = NameLimits.Cut(value, NameLimits.ShortName); } = "";
}
