namespace Liberty.Game.Content;

public class CharacterInfo
{
    public uint Client;
    public uint Affiliation;
    public int IndividualName;
    public Costume Costume = new();
    public uint Voice;
    public uint Location;
    public int Placement;
    public string Fixture { get; set => field = NameLimits.Cut(value ?? "", NameLimits.ShortName); } = "";
    public string Posture { get; set => field = NameLimits.Cut(value ?? "", NameLimits.LongName); } = "";
    public IdString Nickname = new();

    public CharacterInfo()
    {
        Client = 0;
        Placement = -1;
    }
}
