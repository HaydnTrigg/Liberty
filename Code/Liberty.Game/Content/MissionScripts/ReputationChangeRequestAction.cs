namespace Liberty.Game.Content.MissionScripts;

public class ReputationChangeRequestAction : TriggerAction
{
    public MissionReputationChangeRequest Request = new();

    public ReputationChangeRequestAction(MissionBase? mission) : base(mission)
    {
    }

    public override void Read(IniFileReader ini)
    {
        GameApi.GetSystemId(ref Request.System, ini.GetValueString(0));

        for (uint valueIndex = 1; !ini.IsValueEmpty(valueIndex) && valueIndex < 50; valueIndex++)
        {
            uint group = unchecked((uint)-1);
            Reputations.GetReputationGroup(ref group, ini.GetValueString(valueIndex));
            Request.Groups.AddUnique(group);
        }
        Request.Pending = true;
    }

    public override void Execute()
    {
        Mission.ReputationRequest.CopyFrom(Request);
    }
}
