namespace Liberty.Game.Content;

public class DialogLine
{
    public string Speaker { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";
    public string Listener { get; set => field = NameLimits.Cut(value, NameLimits.Nickname); } = "";
    public bool First;
    public ControlledObject.Comm Comm = new();
}
