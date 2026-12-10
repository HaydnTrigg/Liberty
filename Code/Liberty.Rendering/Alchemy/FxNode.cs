using Liberty.Engine.Mathematics;
using Liberty.Platform;

namespace Liberty.Rendering.Alchemy;

public class FxNode
{
    private int references = 1;
    private FxNodeProperties? properties;

    internal AlchemyRenderer renderer = null!;
    internal FxNodeFlags flags;
    internal FxNode? parent;
    internal FxNode? firstChild;
    internal FxNode? previousSibling;
    internal FxNode? nextSibling;
    internal Transform local = Transform.Identity;
    internal Transform world = Transform.Identity;
    internal float age;
    internal float lifeSpan = 100.0f;
    internal float parameter;
    internal float intensity = 1.0f;

    public virtual int ClassId => 400;

    public string? ClassName => Properties.ClassName;

    public string? Name => Properties.Name;

    public uint NameCrc => Properties.NameCrc;

    public FxNodeFlags Flags => flags;

    public bool IsDetached => (flags & FxNodeFlags.Detached) != 0;

    public FxNode? Parent => parent;

    public FxNode? FirstChild => firstChild;

    public FxNode? NextSibling => nextSibling;

    public float Age
    {
        get => age;
        set => age = value;
    }

    public float LifeSpan
    {
        get => lifeSpan;
        set => lifeSpan = value;
    }

    public float Parameter => parameter;

    public float Intensity => intensity;

    public ref readonly Transform World => ref world;

    public ref readonly Transform Local => ref local;

    internal FxNodeProperties Properties => properties!;

    internal virtual FxNodeProperties CreateProperties() => new();

    internal void Initialize(AlchemyRenderer owner, string? className)
    {
        renderer = owner;
        properties = CreateProperties();
        if (className == null)
        {
            Log.Warning("you should set DACOMDESC for create FxNode\n");
        }
        else
        {
            properties.ClassName = className;
        }
        lifeSpan = properties.LifeSpan;
    }

    internal virtual FxNode Clone() => CloneInto(new FxNode());

    internal TNode CloneInto<TNode>(TNode node) where TNode : FxNode
    {
        node.renderer = renderer;
        node.properties = properties;
        node.lifeSpan = Properties.LifeSpan;
        return node;
    }

    internal void AddReference() => references++;

    public void Release()
    {
        if (--references == 0)
        {
            Destroy();
        }
    }

    internal virtual void Destroy()
    {
    }

    internal void Advance(float seconds)
    {
        age += seconds;
        if (age > lifeSpan)
        {
            flags |= FxNodeFlags.Expired;
        }
    }

    public virtual void UpdateTransform(float seconds, in Transform parentTransform)
    {
        if ((flags & FxNodeFlags.WorldSet) != 0)
        {
            flags &= ~FxNodeFlags.WorldSet;
            return;
        }
        bool animated = (flags & FxNodeFlags.StaticTransform) == 0 && !Properties.Transform.IsIdentity;
        if ((flags & FxNodeFlags.LocalSet) != 0)
        {
            if (!animated)
            {
                world = parentTransform * local;
            }
            else
            {
                Transform animation = Properties.Transform.Sample(parameter, age);
                world = parentTransform * local;
                world = world * animation;
            }
        }
        else if (!animated)
        {
            local = Transform.Identity;
            world = parentTransform;
        }
        else
        {
            local = Properties.Transform.Sample(parameter, age);
            world = parentTransform * local;
        }
    }

    public virtual void Update(float seconds) => Advance(seconds);

    public virtual void Draw()
    {
    }

    public virtual void SetFlags(FxNodeFlags value) => flags = value;

    public void SetTransform(FxTransformSelector selector, in Transform transform)
    {
        if (selector == FxTransformSelector.World)
        {
            world = transform;
            flags |= FxNodeFlags.WorldSet;
        }
        else
        {
            local = transform;
            flags |= FxNodeFlags.LocalSet;
        }
    }

    public ref readonly Transform GetTransform(FxTransformSelector selector) => ref selector == FxTransformSelector.World ? ref world : ref local;

    public Transform GetRelativeTransform(FxNode reference) => reference.world.GeneralInverse(out _) * world;

    public virtual void SetParameter(float value) => parameter = value;

    public virtual void SetIntensity(float value) => intensity = value;

    public virtual bool GetBoundingSphere(out FxSphere sphere)
    {
        sphere = default;
        return false;
    }
}
