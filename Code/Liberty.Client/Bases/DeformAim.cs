using Liberty.Engine.Thorn;
using Liberty.Rendering.Characters;

namespace Liberty.Client.Bases;

public class DeformAim
{
    public ScriptLink? Handle;

    public ThornIKEvent? Event;

    public readonly Csys Target = new();
    public bool Active;
    public bool Started;

    public DeformAim()
    {
        Target.SetIdentity();
        Active = false;
        Started = false;
    }
}
