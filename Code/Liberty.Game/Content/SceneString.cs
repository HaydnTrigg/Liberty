namespace Liberty.Game.Content;

public class SceneString
{
    public SceneString()
    {
    }

    public SceneString(int id)
    {
        this.Id = id;
    }

    public int Id;
    public string Text { get; set => field = NameLimits.Cut(value, NameLimits.LongName); } = "";
}
