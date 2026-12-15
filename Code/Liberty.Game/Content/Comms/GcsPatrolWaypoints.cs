using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsPatrolWaypoints : GcsLine
{
    public GcsPatrolWaypoints(SystemInfo system, ObjectId sender, ObjectId receiver) : base(system, sender, receiver)
    {
        NpcShip? npc = system.FindNpcShip(Sender);
        if (npc == null || npc.GetBehavior() == null || !GcsLineParts.UseSenderVoice(this, VoiceFlags.HailHailee))
        {
            System = null;
            return;
        }

        int waypointsLeft = NpcRoutes.GetWaypointsLeft(npc);
        if (waypointsLeft == 0)
        {
            GcsLineParts.BeginLine(this, 1);
            AddLine(GcsLineParts.GetLineVariant(GcsLineParts.NumberLine("gcs_patrol_finished", GcsSpeakers.InGroup(npc), ""), "-", Voice));
            return;
        }

        GcsLineParts.BeginLine(this, 3);
        if (GcsSpeakers.InGroup(npc))
        {
            Lines.Add(GameApi.GetNicknameId(waypointsLeft == 1 ? "gcs_patrol_wehaveonly+" : "gcs_patrol_wehave+"));
        }
        else
        {
            Lines.Add(GameApi.GetNicknameId(waypointsLeft == 1 ? "gcs_patrol_ihaveonly+" : "gcs_patrol_ihave+"));
        }
        AddLine(GcsLineParts.NumberText(waypointsLeft, ""));
        Lines.Add(GameApi.GetNicknameId(waypointsLeft == 1 ? "gcs_patrol_morewptogo-" : "gcs_patrol_morewpstogo-"));
    }
}
