
using System.Collections.Generic;
namespace Liberty.Client;

public partial class CharacterScript
{
    public string name = "";
    public uint id;
    public int refs;
    public string path;
}

public partial class CharacterInfoManager
{
    public List<string> paths = [];
    public Dictionary<uint, CharacterScript> scripts = [];
    public List<CharacterScript> requests = [];
    public Liberty.Engine.Scene.Animation.ScriptSet? handle;
}

public partial class CharacterPlacement
{
    public CharPlaceInfo? place;
    public CharacterObject? character;
}

public partial class CharacterPlacements
{
    public int count()
    {
        return placements.Count;
    }

    public List<CharacterPlacement> placements = [];
}
