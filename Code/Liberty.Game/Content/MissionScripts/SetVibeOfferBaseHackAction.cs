using Liberty.Game.Content.Players;
using Liberty.Game.Server.Players;
using Liberty.Game.Server.Space;

namespace Liberty.Game.Content.MissionScripts;

public class SetVibeOfferBaseHackAction : TriggerAction
{
    public ObjectId Base;

    public SetVibeOfferBaseHackAction(MissionBase mission) : base(mission)
    {
        Base = ObjectId.None;
    }

    public override void Read(IniFileReader ini)
    {
        Base = ObjectId.FromNickname(ini.GetValueString(0));
    }

    public override void Execute()
    {
        if (Mission.OwnerPlayer != null && ContentPlayer.Find(Mission.OwnerClient) != null && Mission.RequiredOwnerPlayer.Ship != null)
        {
            int baseReputation = -1;
            int playerReputation = -1;
            if (SpaceObjects.GetSolarReputation(Base, ref baseReputation) && Player.GetReputation(Mission.OwnerClient, ref playerReputation))
            {
                Reputations.SetAttitude(baseReputation, playerReputation, ReputationScale.FriendlyMaximum);
            }
        }
    }
}
