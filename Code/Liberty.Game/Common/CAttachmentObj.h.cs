
namespace Liberty.Game.Common;

public abstract partial class CAttachmentObj
{
    protected virtual void Destruct()
    {
    }

    public void Delete() => Destruct();

    public abstract int GetRootIndex();

    public abstract CObject? GetPhysicsOwner();

    public abstract void EnableCollisions(bool on);

    public abstract bool Connect(CAttachedEquip? equipment);

    public abstract CObject? Disconnect(CAttachedEquip? equipment, bool explode);

    public CAttachmentObj()
    {
    }
}
