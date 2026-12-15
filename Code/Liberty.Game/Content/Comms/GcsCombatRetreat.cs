using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatRetreat : GcsLine
{
    public GcsCombatRetreat(SystemInfo system, ObjectId sender, ObjectId receiver, ShipAi.IContentCallback.FleeReason reason) : base(system, sender, receiver)
    {
        NpcShip? npc = system.FindNpcShip(Sender);
        if (npc == null || npc.GetBehavior() == null || !GcsLineParts.UseSenderVoice(this, VoiceFlags.CombatLevel3))
        {
            System = null;
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 4);
        AddLine(GcsLineParts.GetLineVariant("gcs_misc_attentionallwingmen", "+", Voice));
        AddLine(GcsLineParts.GetLineVariant("gcs_combat_order_retreattowards", "+", Voice));

        ObjectId home = ObjectId.None, destination = ObjectId.None;
        NpcRoutes.GetRoute(npc, ref home, ref destination);
        AddLine(GcsLineParts.GetDestinationLine(home));
        AddLine(GcsLineParts.FleeReasonLine(reason, Voice));
    }
}
