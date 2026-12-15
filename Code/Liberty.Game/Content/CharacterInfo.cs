namespace Liberty.Game.Content;

public class CharacterInfo
{
    public ClientId Client;
    public ReputationGroupId Affiliation;
    public StringId IndividualName;
    public Costume Costume = new();
    public uint Voice;
    public RoomId Location;
    public int Placement;
    public string Fixture { get; set => field = NameLimits.Cut(value ?? "", NameLimits.ShortName); } = "";
    public string Posture { get; set => field = NameLimits.Cut(value ?? "", NameLimits.LongName); } = "";
    public IdString Nickname = new();

    public CharacterInfo()
    {
        Client = ClientId.None;
        Placement = -1;
    }
}
