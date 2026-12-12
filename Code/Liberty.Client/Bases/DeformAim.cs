namespace Liberty.Client.Bases;

public class DeformAim
{
    public global::Liberty.Rendering.Characters.ScriptLink? Handle;

    public uint IkId;

    public Csys Target = new();
    public bool Active;
    public bool Started;

    public DeformAim()
    {
        Handle = null;
        IkId = 0;
        Target.SetIdentity();
        Active = false;
        Started = false;
    }
}
