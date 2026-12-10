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

    public bool IsDetached => (flags & FxNodeFlags.Detached) != 0;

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

    public virtual void UpdateTransform(in Transform parentTransform)
    {
        if ((flags & FxNodeFlags.WorldSet) != 0)
        {
            flags &= ~FxNodeFlags.WorldSet;
            return;
        }
        bool animated = !Properties.Transform.IsIdentity;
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

    public Transform GetRelativeTransform(FxNode reference) => reference.world.GeneralInverse() * world;

    public virtual void SetParameter(float value) => parameter = value;

    public virtual void SetIntensity(float value) => intensity = value;

    public virtual bool GetBoundingSphere(out FxSphere sphere)
    {
        sphere = default;
        return false;
    }
}
