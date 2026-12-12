using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsCombatResumeTrade : GcsLine
{
    public GcsCombatResumeTrade(SystemInfo? system, uint sender, uint receiver) : base(system, sender, receiver)
    {
        NpcShip? npc = system.FindNpcShip(Sender);
        if (npc == null || npc.GetBehavior() == null || !GcsLineParts.UseSenderVoice(this, VoiceFlags.CombatLevel3))
        {
            System = null;
            return;
        }

        GcsLine.DrawSingleVariant();
        GcsLineParts.BeginLine(this, 3);
        AddLine(GcsLineParts.GetLineVariant("gcs_combat_resume_trade", "+", Voice));
        Lines.Add(GameApi.GetNicknameId("gcs_misc_to"));

        uint home = 0, destination = 0;
        NpcRoutes.GetRoute(npc, ref home, ref destination);
        AddLine(GcsLineParts.GetDestinationLine(home));
    }
}
