namespace Liberty.Game.Common;

public class CharacterProperties
{
    public uint GetKey()
    {
        return Id;
    }

    public uint Id = 0;
    public ClientId Client;
    public RoomId Room;
    public StringId IndividualName = StringId.None;
    public ReputationGroupId Affiliation = ReputationGroupId.None;
    public string Name = "";
    public string Placement = "";
    public Occupancy Occupancy = Occupancy.Npc;
    public Posture Posture = Posture.Stand;
    public Costume Costume = new();
    public string Script = "";
    public int Behavior = -1;
    public uint Voice = 0;

    public CharacterProperties Clone()
    {
        CharacterProperties copy = new CharacterProperties();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(CharacterProperties other)
    {
        Id = other.Id;
        Client = other.Client;
        Room = other.Room;
        IndividualName = other.IndividualName;
        Affiliation = other.Affiliation;
        Name = other.Name;
        Placement = other.Placement;
        Occupancy = other.Occupancy;
        Posture = other.Posture;
        Costume = other.Costume;
        Script = other.Script;
        Behavior = other.Behavior;
        Voice = other.Voice;
    }

    public void Initialize(CharacterDescription description)
    {
        Id = 0;
        Client = ClientId.None;
        Room = description.Location;
        IndividualName = description.IndividualName;
        Affiliation = description.Affiliation;
        Name = "";
        Placement = description.PlacementName != null ? description.PlacementName : "";
        Occupancy = Occupancy.Npc;
        Posture = Posture.Stand;
        Costume = description.Costume;
        Script = description.Posture != null ? description.Posture : "";
        Behavior = description.Behavior;
        Voice = description.Voice;
    }
}
