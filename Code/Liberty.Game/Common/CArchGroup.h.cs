
namespace Liberty.Game.Common;

public partial class CArchGroup
{
    public ushort GetID()
    {
        return group!.id;
    }

    public bool IsDead()
    {
        return state == 2 || state == 3;
    }

    public bool IsDestroyed()
    {
        return state == 3;
    }

    public CEqObj? owner;
    public Archetype.CollisionGroup? group;
    public int rootIndex;
    public float hitPoints;
    public int unknown10;
    public int state;
    public DamageEntry.SubObjFate fate;
    public CObject? destroyedObj;
    public bool sphereCached;
    public float sphereRadius;
    public Vector sphereCenter;
}
