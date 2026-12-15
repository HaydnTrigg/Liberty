namespace Liberty.Game.Content;

public class SceneString
{
    public SceneStringId Id;
    public string Text { get; set => field = NameLimits.Cut(value, NameLimits.LongName); } = "";
}
