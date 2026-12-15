namespace Liberty.Game.Content.Messages;

public sealed class RumorHeardMessage : ControllerMessage
{
    public ClientId Client;
    public string Fixture { get; set => field = NameLimits.Cut(value, NameLimits.ShortName); } = "";
}
