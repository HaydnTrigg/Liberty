namespace Liberty.Game.Common;

public class CharacterDescription
{
    public CharacterDescription()
    {
        Affiliation = ReputationGroupId.None;
        Behavior = -1;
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
