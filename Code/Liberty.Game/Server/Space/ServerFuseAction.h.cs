
namespace Liberty.Game.Server;

public abstract partial class ServerFuseAction : FuseAction
{

    public ServerFuseAction()
    {
        owner = null;
    }

    public EqObj? owner;
}

public partial class IgniteFuseAction : ServerFuseAction
{
    public IgniteFuseAction()
    {
        fuseT = 0.0f;
    }

    protected internal ID_String fuse = new();
    protected internal float fuseT;
}

public partial class DestroyRootAction : ServerFuseAction
{
}

public partial class DamageRootAction : ServerFuseAction
{
    public DamageRootAction()
    {
        hitpoints = 0;
        relative = true;
    }

    protected internal int hitpoints;
    protected internal bool relative;
}

public partial class DestroyGroupAction : ServerFuseAction
{
    public DestroyGroupAction()
    {
        fate = DamageEntry.SubObjFate.SOF_ALIVE;
    }

    protected internal CacheString groupName = new();
    protected internal DamageEntry.SubObjFate fate;
}

public partial class DamageGroupAction : ServerFuseAction
{
    public DamageGroupAction()
    {
        hitpoints = 0;
        relative = true;
    }

    protected internal CacheString groupName = new();
    protected internal int hitpoints;
    protected internal bool relative;
}

public partial class DestroyHardpointAttachmentAction : ServerFuseAction
{
    public DestroyHardpointAttachmentAction()
    {
        fate = DamageEntry.SubObjFate.SOF_ALIVE;
    }

    protected internal CacheString hardpoint = new();
    protected internal DamageEntry.SubObjFate fate;
}

public partial class DamageHardpointAttachmentAction : ServerFuseAction
{
    public DamageHardpointAttachmentAction()
    {
        hitpoints = 0;
        relative = true;
    }

    protected internal CacheString hardpoint = new();
    protected internal int hitpoints;
    protected internal bool relative;
}

public partial class ImpulseAction : ServerFuseAction
{
    public ImpulseAction()
    {
        force = 0.0f;
        radius = 0.0f;
        damage = 0.0f;
        posOffset = new Vector(0.0f, 0.0f, 0.0f);
    }

    protected internal CacheString hardpoint = new();
    protected internal float force;
    protected internal float radius;
    protected internal float damage;
    protected internal Vector posOffset;
}

public partial class TumbleAction : ServerFuseAction
{
    public TumbleAction()
    {
        angDragScale = 1.0f;
        turnThrottleLow = new Vector(0.0f, 0.0f, 0.0f);
        turnThrottleHigh = new Vector(1.0f, 1.0f, 1.0f);
        throttleLow = 0.0f;
        throttleHigh = 0.0f;
        engineKill = false;
    }

    protected internal float angDragScale;
    protected internal Vector turnThrottleLow;
    protected internal Vector turnThrottleHigh;
    protected internal float throttleLow;
    protected internal float throttleHigh;
    protected internal bool engineKill;
}

public partial class MakeInvincibleAction : ServerFuseAction
{
    public MakeInvincibleAction()
    {
        turnOn = true;
    }

    protected internal bool turnOn;
}

public partial class DumpCargoAction : ServerFuseAction
{
    protected internal CacheString originHardpoint = new();
}
