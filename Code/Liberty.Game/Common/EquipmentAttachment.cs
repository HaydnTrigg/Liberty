using System;
using Liberty.Engine.Scene;

namespace Liberty.Game.Common;

public abstract class EquipmentAttachment
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public abstract EngineInstance? GetRootInstance();

    public abstract GameObject? GetPhysicsOwner();

    public GameObject RequiredPhysicsOwner => GetPhysicsOwner() ?? throw new InvalidOperationException("The attachment has no physics owner.");

    public abstract void EnableCollisions(bool enable);

    public abstract bool Connect(AttachedEquip equipment);

    public abstract GameObject? Disconnect(AttachedEquip equipment, bool explode);

    public EquipmentAttachment()
    {
    }
}
