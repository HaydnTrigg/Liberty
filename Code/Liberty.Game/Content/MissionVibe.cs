namespace Liberty.Game.Content;

public class MissionVibe
{
    public MissionVibe()
    {
        FromReputation = -1;
        ToReputation = -1;
        Attitude = 0.0f;
    }

    public MissionVibe(string fromNickname, string toNickname, float attitude)
    {
        this.FromNickname = fromNickname;
        this.ToNickname = toNickname;
        FromReputation = -1;
        ToReputation = -1;
        this.Attitude = attitude;
    }

    public string FromNickname { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public string ToNickname { get; set => field = NameLimits.Cut(value ?? "", NameLimits.Nickname); } = "";

    public int FromReputation;

    public int ToReputation;

    public float Attitude;
}
