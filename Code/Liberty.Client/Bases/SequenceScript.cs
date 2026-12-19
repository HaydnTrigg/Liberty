using System;
using Liberty.Engine.Thorn;

namespace Liberty.Client.Bases;

public class SequenceScript
{
    public void Stop() => Script?.Stop();

    public ThornScript? Script;

    public ThornPlayer? Engine;

    public string? Name;

    public readonly Csys SceneFrame = new();

    public SequenceScriptType Type;

    public ThornScript RequiredScript => Script ?? throw new InvalidOperationException("The script is not loaded.");

    public ThornPlayer RequiredEngine => Engine ?? throw new InvalidOperationException("The script file was not loaded.");

    public SequenceScript()
    {
        SceneFrame.SetIdentity();
        Type = SequenceScriptType.Next;
    }

    public virtual void Delete()
    {
        Script?.Stop();
        Name = null;
        Engine = null;
        Script?.Delete();
    }

    public void Load(RoomObject room, ScriptSequence sequence)
    {
        if (Script != null)
        {
            Engine = null;
            Script.Delete();
            Script = null;
            Engine = ThornScripts.Load(Name);
        }
        Script = new ThornScript(room, sequence);
        Script.SceneFrame.CopyFrom(SceneFrame);
    }
}
