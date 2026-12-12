using Liberty.Client.Common;

namespace Liberty.Client.Bases;

public class ScriptSound
{
    public ScriptEventSound EventSound = new();
    public int EventId;

    public Sound.Source? Instance;
    public bool Loaded;
}
