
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
    public StdList<string> paths = new();
    public StdMap<uint, CharacterScript> scripts = new(() => new CharacterScript());
    public StdList<CharacterScript?> requests = new();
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
        return placements.size();
    }

    public StdVector<CharacterPlacement> placements = new(() => new CharacterPlacement());
}
