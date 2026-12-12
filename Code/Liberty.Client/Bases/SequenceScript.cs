namespace Liberty.Client.Bases;

public class SequenceScript
{
    public void Stop()
    {
        if (Script != null)
        {
            Script.Stop();
        }
    }

    public ThornScript? Script;

    public global::Liberty.Engine.Thorn.ThornPlayer? Engine;

    public string? Name;

    public Csys SceneFrame = new();

    public int Type;

    public SequenceScript()
    {
        Script = null;
        Engine = null;
        Name = null;
        SceneFrame.SetIdentity();
        Type = SequenceScriptType.Next;
    }

    protected virtual void Destruct()
    {
        if (Script != null)
        {
            Script.Stop();
        }
        HeapStrings.Free(ref Name);
        ThornScripts.Destroy(ref Engine);
        Script?.Delete();
    }

    public void Delete() => Destruct();

    public void Load(RoomObject? room, ScriptSequence? sequence)
    {
        if (Script != null)
        {
            ThornScripts.Destroy(ref Engine);
            Script.Delete();
            Script = null;
            Engine = ThornScripts.Load(Name);
        }
        Script = new ThornScript();
        Script.SetOwner(room, sequence);
        Script.SceneFrame.CopyFrom(SceneFrame);
    }
}
