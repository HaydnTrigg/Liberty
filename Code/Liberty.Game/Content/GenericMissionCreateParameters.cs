namespace Liberty.Game.Content;

public class GenericMissionCreateParameters : MissionCreateParameters
{
    public string File { get; set => field = NameLimits.Cut(value, NameLimits.LongName); } = "";
}
