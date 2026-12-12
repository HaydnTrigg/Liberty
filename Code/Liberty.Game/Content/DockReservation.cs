namespace Liberty.Game.Content;

public class DockReservation
{
    public DockReservation(uint system, uint ship, uint target, int index, bool scripted)
    {
        CreationTime = GameSupport.GetGameTime();
        this.System = system;
        this.Ship = ship;
        this.DockPointIndex = index;
        this.Target = target;
        AtPoint = false;
        this.Scripted = scripted;
    }

    public DockReservation(NpcDirectives? npc, uint target, int index)
    {
        CreationTime = GameSupport.GetGameTime();
        Scripted = false;
        System = npc!.GetSystem()!.GetId();
        Ship = npc.Id;
        this.DockPointIndex = index;
        this.Target = target;
        AtPoint = false;
    }

    public uint System;
    public uint Ship;
    public uint Target;
    public int DockPointIndex;
    public bool AtPoint;
    public double CreationTime;
    public bool Scripted;

    public DockReservation Clone()
    {
        DockReservation copy = (DockReservation)MemberwiseClone();
        return copy;
    }

    public DockReservation()
    {
        System = 0;
        Ship = 0;
        Target = 0;
        DockPointIndex = -1;
        AtPoint = false;
        CreationTime = GameSupport.GetGameTime();
        Scripted = false;
    }
}
