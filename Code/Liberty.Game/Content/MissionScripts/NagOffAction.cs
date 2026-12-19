using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class NagOffAction : TriggerAction
{
    public IdString Nag = new();

    public NagOffAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        Nag.Id = NicknameId.Create(ini.GetString(0));
    }

    public override void Execute()
    {
        if (Mission.Nags.Objects.TryGetValue(Nag.Id, out MissionNag? found))
        {
            found?.Delete();
            Mission.Nags.Objects.Remove(Nag.Id);
        }
    }
}
