using System;

namespace Liberty.Game.Common.Ai;

public class TractorManager
{
    public TractorManager(PilotState pilot)
    {
        Pilot = pilot;
        TractorId = SubObjectIds.None;
    }

    public readonly PilotState Pilot;
    public Watcher<SpaceObject> Loot = new();
    public ushort TractorId;

    protected virtual void Destruct()
    {
        Loot.Delete();
    }

    public void Delete() => Destruct();

    public void Initialize()
    {
        Pilot.RequiredShip.FindEquipment(new Span<ushort>(ref TractorId), 1, EquipType.Tractor);
    }

    public bool TractorIn(SpaceObject? loot)
    {
        if (loot == null || TractorId == SubObjectIds.None)
        {
            return false;
        }
        if (Loot.Get() is SpaceObject current && loot.GetId() == current.GetId())
        {
            return false;
        }
        Loot.Set(loot);
        return Pilot.RequiredShip.TractorSingle(TractorId, Loot.Get(), ClientId.Local) == ObjectResult.Ok;
    }

    public bool IsPulling()
    {
        return Loot.Get() != null && Pilot.RequiredShip.RequireCommonObject<Ship>().EquipManager.FindById(TractorId) is TractorEquip { } tractor &&
            tractor.IsActive();
    }

    public void Stop()
    {
        if (Loot.Get() == null || TractorId == SubObjectIds.None)
        {
            return;
        }
        Loot.Set(null);
        Pilot.RequiredShip.ToggleItem(TractorId, false, ClientId.Local);
    }
}
