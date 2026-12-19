using Liberty.Game.Server.Bases;
using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class AddAmbientAction : TriggerAction
{
    public MissionAmbientScene Scene = new();

    public AddAmbientAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Scene.Script = NameLimits.Cut(ini.GetString(0), NameLimits.FileName);
        GameApi.GetBaseId(ref Scene.Base, ini.GetString(2));
        Scene.Room = Gameflow.FindLocation(Scene.Base, ini.GetString(1));
    }

    public override void Execute()
    {
        AmbientScriptDescription description = new();
        description.Room = Scene.Room;
        description.Name = Scene.Script;
        description.Client = Mission.OwnerClient;

        Scene.AmbientScript = Gameflow.AmbientScriptCreate(description);
        Mission.AmbientScenes.Add(Scene.Clone());
    }
}
