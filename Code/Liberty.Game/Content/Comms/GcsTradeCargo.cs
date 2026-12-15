using Liberty.Game.Content.MetaBehaviors;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsTradeCargo : GcsLine
{
    public GcsTradeCargo(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        NpcShip? npc = system.FindNpcShip(Sender);
        if (npc == null || npc.GetBehavior() == null || !GcsLineParts.UseSenderVoice(this, VoiceFlags.HailHailee))
        {
            System = null;
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 4);

        TradeBehavior trade = (TradeBehavior)npc.Behavior.Required;
        GoodId good = trade.GetGood();
        if (good != GoodId.None)
        {
            AddLine(GcsLineParts.GetLineVariant(GcsLineParts.NumberLine("gcs_trade_carrying", GcsSpeakers.InGroup(npc), ""), "+", Voice));
            AddLine(GcsLineParts.GetGoodLine(good));
        }
        else
        {
            GoodId wantedGood = trade.GetWantedGood();
            if (wantedGood == GoodId.None)
            {
                System = null;
                return;
            }
            AddLine(GcsLineParts.GetLineVariant(GcsLineParts.NumberLine("gcs_trade_wanttoget", GcsSpeakers.InGroup(npc), ""), "+", Voice));
            AddLine(GcsLineParts.GetGoodLine(wantedGood));
        }
        Lines.Add(GameApi.GetNicknameId(good != GoodId.None ? "gcs_misc_to" : "gcs_misc_from"));

        ObjectId home = ObjectId.None, destination = ObjectId.None;
        NpcRoutes.GetRoute(npc, ref home, ref destination);
        AddLine(GcsLineParts.GetDestinationLine(destination));
    }
}
