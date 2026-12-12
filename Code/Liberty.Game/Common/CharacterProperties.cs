namespace Liberty.Game.Common;

public class CharacterProperties
{
    public uint GetKey()
    {
        return Id;
    }

    public uint Id = 0;
    public uint Client = 0;
    public uint Room = 0;
    public uint IndividualName = 0;
    public int Affiliation = -1;
    public string Name = "";
    public string Placement = "";
    public int Occupancy = 0;
    public int Posture = 0;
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
        Client = 0;
        Room = description.Location;
        IndividualName = (uint)description.IndividualName;
        Affiliation = (int)description.Affiliation;
        Name = "";
        Placement = description.PlacementName != null ? description.PlacementName : "";
        Occupancy = 0;
        Posture = 0;
        Costume = description.Costume;
        Script = description.Posture != null ? description.Posture : "";
        Behavior = description.Behavior;
        Voice = description.Voice;
    }
}
