using Liberty.Game.Server.Players;

namespace Liberty.Game.Content.MissionScripts;

public class SetOfferAction : TriggerAction
{
    public StringId Text;

    public SetOfferAction(MissionBase mission) : base(mission)
    {
        Text = StringId.None;
    }

    public override void Read(IniFileReader ini)
    {
        Text = (StringId)ini.GetValueInt(0);
    }

    public override void Execute()
    {
        FormattedText offer = Mission.MissionOffer;
        offer.Clear();
        offer.BeginMadLib(Text);
        if (offer.StringId != FormattedStringIds.IdsSpace && offer.StringId != StringId.None)
        {
            Player.DisplayMissionMessage(Mission.OwnerClient, offer, MissionMessageType.History, true);
        }
        Mission.UpdateObjectives();
    }
}
