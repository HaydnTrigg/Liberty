using Liberty.Engine.Scene;

namespace Liberty.Client.Bases;

public class CharacterPart
{
    public virtual void Delete()
    {
        Instance = null;
        Used = false;
    }

    public string? Name;
    public EngineInstance? Instance;
    public bool Used;
}
