namespace Liberty.Game.Content;

public class NpcShipEvent
{
    public NpcShip? Npc;

    public int ReportLine;

    public uint Timer;

    public uint Object;

    public ShipAi.IContentCallback.LeadProgressType Lead;

    public ShipAi.IContentCallback.TetherStatusType Tether;

    public float Distance;

    public Vector Position;

    public int Kind;
}
