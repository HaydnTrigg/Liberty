using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsPatrolHome : GcsLine
{
    public GcsPatrolHome(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        NpcShip? npc = system.FindNpcShip(Sender);
        if (npc == null || npc.GetBehavior() == null || !GcsLineParts.UseSenderVoice(this, VoiceFlags.HailHailee))
        {
            System = null;
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 2);
        AddLine(GcsLineParts.GetLineVariant(GcsLineParts.NumberLine("gcs_patrol_idhome", GcsSpeakers.InGroup(npc), ""), "+", Voice));

        ObjectId home = ObjectId.None, destination = ObjectId.None;
        NpcRoutes.GetRoute(npc, ref home, ref destination);
        AddLine(GcsLineParts.GetDestinationLine(home));
    }
}
