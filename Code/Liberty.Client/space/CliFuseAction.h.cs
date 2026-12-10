
namespace Liberty.Client;

public abstract partial class ClientFuseAction : FuseAction
{
    public ClientFuseAction()
    {
        owner = null;
    }

    public EquippedObj? owner;
}

public partial class StartExplosionAction : ClientFuseAction
{
    public StartExplosionAction()
    {
        posOffset = new Vector(0.0f, 0.0f, 0.0f);
        arch = null;
    }

    public override FuseAction? Clone()
    {
        StartExplosionAction action = new StartExplosionAction();
        action.CopyArchProperties(this);
        return action;
    }

    protected ID_String explosion = new();
    protected CacheString hardpoint = new();
    protected Vector posOffset;
    protected Archetype.Explosion? arch;
}

public partial class StartCameraParticlesAction : ClientFuseAction
{
    public StartCameraParticlesAction()
    {
        arch = null;
    }

    public override FuseAction? Clone()
    {
        StartCameraParticlesAction action = new StartCameraParticlesAction();
        action.CopyArchProperties(this);
        return action;
    }

    protected ID_String effect = new();
    protected EffectArch? arch;
}

public partial class StartEffectAction : ClientFuseAction
{
    public partial class Attachment : IClone<Attachment>
    {
        public CacheString hardpoint = new();
        public Transform offset = Transform.Identity;

        public Attachment Clone()
        {
            Attachment copy = new Attachment();
            copy.CopyFrom(this);
            return copy;
        }

        public void CopyFrom(Attachment other)
        {
            hardpoint = other.hardpoint;
            offset = other.offset;
        }
    }

    public StartEffectAction()
    {
        attached = false;
        arch = null;
    }

    public override FuseAction? Clone()
    {
        StartEffectAction action = new StartEffectAction();
        action.CopyArchProperties(this);
        return action;
    }

    protected ID_String effect = new();
    protected bool attached;
    protected StdVector<StartEffectAction.Attachment> attachments = new(() => new StartEffectAction.Attachment());
    protected EffectArch? arch;
    protected EffectInstance instance = new();
}

public partial class ClientImpulseAction : ClientFuseAction
{
    public ClientImpulseAction()
    {
        force = 0.0f;
        radius = 0.0f;
        posOffset = new Vector(0.0f, 0.0f, 0.0f);
    }

    public override FuseAction? Clone()
    {
        ClientImpulseAction action = new ClientImpulseAction();
        action.CopyArchProperties(this);
        return action;
    }

    protected CacheString hardpoint = new();
    protected float force;
    protected float radius;
    protected Vector posOffset;
}

public partial class ClientIgniteFuseAction : ClientFuseAction
{
    public ClientIgniteFuseAction()
    {
        loaded = false;
    }

    public override FuseAction? Clone()
    {
        ClientIgniteFuseAction action = new ClientIgniteFuseAction();
        action.CopyArchProperties(this);
        return action;
    }

    protected ID_String fuse = new();
    protected bool loaded;
}
