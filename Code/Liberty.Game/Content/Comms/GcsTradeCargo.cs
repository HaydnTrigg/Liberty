using Liberty.Game.Content.MetaBehaviors;
using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsTradeCargo : GcsLine
{
    public GcsTradeCargo(SystemInfo? system, uint sender, uint receiver) : base(system, sender, receiver)
    {
        NpcShip? npc = system.FindNpcShip(Sender);
        if (npc == null || npc.GetBehavior() == null || !GcsLineParts.UseSenderVoice(this, VoiceFlags.HailHailee))
        {
            System = null;
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 4);

        TradeBehavior trade = (TradeBehavior)npc.GetBehavior();
        uint good = trade.GetGood();
        if (good != 0)
        {
            AddLine(GcsLineParts.GetLineVariant(GcsLineParts.NumberLine("gcs_trade_carrying", GcsSpeakers.InGroup(npc), ""), "+", Voice));
            AddLine(GcsLineParts.GetGoodLine(good));
        }
        else
        {
            uint wantedGood = trade.GetWantedGood();
            if (wantedGood == 0)
            {
                System = null;
                return;
            }
            AddLine(GcsLineParts.GetLineVariant(GcsLineParts.NumberLine("gcs_trade_wanttoget", GcsSpeakers.InGroup(npc), ""), "+", Voice));
            AddLine(GcsLineParts.GetGoodLine(wantedGood));
        }
        Lines.Add(GameApi.GetNicknameId(good != 0 ? "gcs_misc_to" : "gcs_misc_from"));

        uint home = 0, destination = 0;
        NpcRoutes.GetRoute(npc, ref home, ref destination);
        AddLine(GcsLineParts.GetDestinationLine(destination));
    }
}
