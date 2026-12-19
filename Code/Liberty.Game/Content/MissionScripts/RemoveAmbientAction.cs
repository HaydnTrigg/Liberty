using System;
using Liberty.Game.Server.Bases;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class RemoveAmbientAction : TriggerAction
{
    public string Script { get; set => field = NameLimits.Cut(value, NameLimits.FileName); } = "";

    public RemoveAmbientAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Script = ini.GetString(0);
    }

    public override void Execute()
    {
        for (int index = 0; index < Mission.AmbientScenes.Count; ++index)
        {
            if (string.Equals(Mission.AmbientScenes[index].Script, Script, StringComparison.OrdinalIgnoreCase))
            {
                Gameflow.AmbientScriptDestroy(ref Mission.AmbientScenes[index].AmbientScript);
                Mission.AmbientScenes.RemoveAt(index);
                break;
            }
        }
    }
}
