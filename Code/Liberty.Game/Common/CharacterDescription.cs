namespace Liberty.Game.Common;

public class CharacterDescription
{
    public CharacterDescription()
    {
        IndividualName = StringId.None;
        Affiliation = ReputationGroupId.None;
        Posture = null;
        Behavior = -1;
        PlacementName = null;
        Voice = 0;
        Client = ClientId.All;
    }

    public RoomId Location;
    public Costume Costume = new();
    public StringId IndividualName;
    public ReputationGroupId Affiliation;
    public string? Posture;
    public int Behavior;
    public string? PlacementName;
    public uint Voice;
    public ClientId Client;
}
