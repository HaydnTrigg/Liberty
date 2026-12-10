
namespace Liberty.Game.Common;

public partial class CharacterProperties : IClone<CharacterProperties>
{
    public uint get_key()
    {
        return id;
    }

    public uint id = 0;
    public uint client = 0;
    public uint room = 0;
    public uint individualName = 0;
    public int affiliation = -1;
    public string name = "";
    public string placement = "";
    public int occupancy = 0;
    public int posture = 0;
    public Costume costume = new();
    public string script = "";
    public int behavior = -1;
    public uint voice = 0;

    public CharacterProperties Clone()
    {
        CharacterProperties copy = new CharacterProperties();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(CharacterProperties other)
    {
        id = other.id;
        client = other.client;
        room = other.room;
        individualName = other.individualName;
        affiliation = other.affiliation;
        name = other.name;
        placement = other.placement;
        occupancy = other.occupancy;
        posture = other.posture;
        costume = other.costume;
        script = other.script;
        behavior = other.behavior;
        voice = other.voice;
    }
}
