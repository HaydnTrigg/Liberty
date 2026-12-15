namespace Liberty.Game.Content;

public class NpcShipEvent
{
    public required NpcShip Npc;

    public int ReportLine;

    public uint Timer;

    public ObjectId Object;

    public ShipAi.IContentCallback.LeadProgressType Lead;

    public ShipAi.IContentCallback.TetherStatusType Tether;

    public float Distance;

    public Vector Position;

    public NpcShipEventKind Kind;
}
