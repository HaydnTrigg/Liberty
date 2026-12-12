namespace Liberty.Game.Common.Ai;

public class TractorManager
{
    public TractorManager()
    {
        TractorId = SubObjectIds.None;
    }

    public PilotState? Pilot;
    public Watcher<SpaceObject> Loot = new();
    public ushort TractorId;

    protected virtual void Destruct()
    {
        Loot.Delete();
    }

    public void Delete() => Destruct();

    public void Initialize(PilotState? pilot)
    {
        if (pilot.Ship.Get() == null)
        {
            return;
        }
        Pilot = pilot;
        Pilot.Ship.Get().FindEquipment(new global::System.Span<ushort>(ref TractorId), 1, EquipType.Tractor);
    }

    public bool TractorIn(SpaceObject? loot)
    {
        if (loot == null || TractorId == SubObjectIds.None)
        {
            return false;
        }
        if (Loot.Get() != null && loot.GetId() == Loot.Get().GetId())
        {
            return false;
        }
        Loot.Set(loot);
        return Pilot.Ship.Get().TractorSingle(TractorId, Loot.Get(), -1) == 0;
    }

    public void Stop()
    {
        if (Loot.Get() == null || TractorId == SubObjectIds.None)
        {
            return;
        }
        Loot.Set(null);
        Pilot.Ship.Get().ToggleItem(TractorId, false, -1);
    }
}
