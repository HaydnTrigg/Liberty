namespace Liberty.Game.Content.MissionScripts;

public class NagOffAction : TriggerAction
{
    public IdString Nag = new();

    public NagOffAction(MissionBase? mission) : base(mission)
    {
    }

    public override void Read(IniFileReader ini)
    {
        Nag.Id = NicknameId.Create(ini.GetValueString(0));
    }

    public override void Execute()
    {
        if (Mission!.Nags.Objects.TryGetValue(Nag.Id, out MissionNag? found))
        {
            found?.Delete();
            Mission.Nags.Objects.Remove(Nag.Id);
        }
    }
}
