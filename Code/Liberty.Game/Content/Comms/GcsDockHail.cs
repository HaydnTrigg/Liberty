using Liberty.Game.Content.Systems;

namespace Liberty.Game.Content.Comms;

public class GcsDockHail : GcsLine
{
    public GcsDockHail(SystemInfo system, ObjectId sender, ObjectId receiver, float attitude) : base(system, sender, receiver)
    {
        NpcDirectives? npc = system.FindShip(Receiver);
        if (npc == null || !GcsLineParts.UseSenderVoice(this, VoiceFlags.HailDock))
        {
            System = null;
            return;
        }

        if (attitude > ReputationScale.Hostile)
        {
            switch (GameRandom.Index(2))
            {
                case 0:
                    GcsLineParts.BeginLine(this, 6);
                    Lines.Add(GameApi.GetNicknameId("gcs_misc_thisis+"));
                    AddLine(GcsLineParts.GetDestinationLine(Sender));
                    Lines.Add(GameApi.GetNicknameId("gcs_misc_to"));
                    AddLine(GcsLineParts.GetShipLine(npc));
                    AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Kind, npc, null));
                    AddLine(GcsLineParts.GetLineVariant("gcs_dockhail_dock_idreq", "-", Voice));
                    break;

                case 1:
                    GcsLineParts.BeginLine(this, 7);
                    Lines.Add(GameApi.GetNicknameId("gcs_dockhail_dock_incoming+"));
                    AddLine(GcsLineParts.GetShipLine(npc));
                    AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Kind, npc, null));
                    Lines.Add(GameApi.GetNicknameId("gcs_misc_thisis+"));
                    AddLine(GcsLineParts.GetDestinationLine(Sender));
                    AddLine(GcsLineParts.GetLineVariant("gcs_dockhail_dock_hailmethod", "-", Voice));
                    AddLine(GcsLineParts.GetLineVariant("gcs_dockhail_dock_idreq", "-", Voice));
                    break;
            }
        }
        else
        {
            GcsLineParts.BeginLine(this, 4);
            Lines.Add(GameApi.GetNicknameId("gcs_dockhail_dock_incoming+"));
            AddLine(GcsLineParts.GetShipLine(npc));
            AddLine(GcsLineParts.GetCallSignLine(CallSignPart.Kind, npc, null));
            AddLine(GcsLineParts.GetLineVariant("gcs_dhail_nopermission", "-", Voice));
        }
    }
}
