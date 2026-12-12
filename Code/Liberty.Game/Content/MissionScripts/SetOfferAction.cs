using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.MissionScripts;

public class SetOfferAction : TriggerAction
{
    public uint Text;

    public SetOfferAction(MissionBase? mission) : base(mission)
    {
        Text = 0;
    }

    public override void Read(IniFileReader ini)
    {
        Text = (uint)ini.GetValueInt(0);
    }

    public override void Execute()
    {
        FormattedText offer = Mission.MissionOffer;
        offer.Clear();
        offer.BeginMadLib(Text);
        if (offer.StringId != 1 && offer.StringId != 0)
        {
            Player.DisplayMissionMessage(Mission.OwnerClient, offer, MissionMessageType.History, true);
        }
        Mission.UpdateObjectives();
    }
}
