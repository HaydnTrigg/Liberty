using Liberty.Client.Common;
using Liberty.Engine.Thorn;

namespace Liberty.Client.Bases;

public class ScriptSound
{
    public readonly ScriptEventSound EventSound = new();
    public required ThornSoundEvent Event;

    public Sound.Source? Instance;
    public bool Loaded;
}
