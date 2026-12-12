using Liberty.Game.Server.Bases;

namespace Liberty.Game.Content;

public class MissionAmbientScene
{
    public MissionAmbientScene()
    {
        AmbientScript = unchecked((uint)-1);
        Room = 0;
        Base = 0;
    }

    public void EndAmbientScript()
    {
        if (AmbientScript != unchecked((uint)-1))
        {
            Gameflow.AmbientScriptDestroy(ref AmbientScript);
            AmbientScript = unchecked((uint)-1);
        }
    }

    public string Script { get; set => field = NameLimits.Cut(value ?? "", NameLimits.FileName); } = "";

    public uint AmbientScript;

    public uint Room;

    public uint Base;

    public MissionAmbientScene Clone()
    {
        MissionAmbientScene copy = new();
        copy.CopyFrom(this);
        return copy;
    }

    public void CopyFrom(MissionAmbientScene other)
    {
        Script = other.Script;
        AmbientScript = other.AmbientScript;
        Room = other.Room;
        Base = other.Base;
    }
}
