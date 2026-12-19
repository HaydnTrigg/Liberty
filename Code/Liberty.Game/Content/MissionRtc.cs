namespace Liberty.Game.Content;

public class MissionRtc
{
    public MissionRtc()
    {
        Scene = -1;
    }

    public string File { get; set => field = NameLimits.Cut(value ?? "", NameLimits.FileName); } = "";

    public int Scene;

    public SceneInfo? Info;

    public bool Played;

    public bool Repeatable;
}
