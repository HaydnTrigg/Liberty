namespace Liberty.Game.Common;

public abstract class EquipmentAttachment
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public abstract int GetRootIndex();

    public abstract GameObject? GetPhysicsOwner();

    public abstract void EnableCollisions(bool enable);

    public abstract bool Connect(AttachedEquip? equipment);

    public abstract GameObject? Disconnect(AttachedEquip? equipment, bool explode);

    public EquipmentAttachment()
    {
    }
}
