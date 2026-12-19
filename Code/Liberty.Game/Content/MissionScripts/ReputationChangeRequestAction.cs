using Liberty.Files.Ini;

namespace Liberty.Game.Content.MissionScripts;

public class ReputationChangeRequestAction : TriggerAction
{
    public MissionReputationChangeRequest Request = new();

    public ReputationChangeRequestAction(MissionBase mission) : base(mission)
    {
    }

    public override void Read(IniReader ini)
    {
        GameApi.GetSystemId(ref Request.System, ini.GetString(0));

        for (uint valueIndex = 1; !ini.IsEmpty(valueIndex) && valueIndex < MissionBase.MaxLineValues; valueIndex++)
        {
            ReputationGroupId group = ReputationGroupId.None;
            Reputations.GetReputationGroup(ref group, ini.GetString(valueIndex));
            Request.Groups.AddUnique(group);
        }
        Request.Pending = true;
    }

    public override void Execute()
    {
        Mission.ReputationRequest.CopyFrom(Request);
    }
}
