namespace Liberty.Game.Common;

public class CharacterDescription
{
    public CharacterDescription()
    {
        IndividualName = 0;
        Affiliation = 0xFFFFFFFF;
        Posture = null;
        Behavior = -1;
        PlacementName = null;
        Voice = 0;
        Client = 0;
    }

    public uint Location;
    public Costume Costume = new();
    public int IndividualName;
    public uint Affiliation;
    public string? Posture;
    public int Behavior;
    public string? PlacementName;
    public uint Voice;
    public uint Client;
}
